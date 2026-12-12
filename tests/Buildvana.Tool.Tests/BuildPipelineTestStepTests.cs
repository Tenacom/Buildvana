// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Process;
using Buildvana.Core.ProjectEvaluation;
using Buildvana.Core.Testing;
using Buildvana.Runtime;
using Buildvana.Tool.Build;
using Buildvana.Tool.Services;
using Buildvana.Tool.Services.Hooks;
using Buildvana.Tool.Services.Platforms;
using Buildvana.Tool.Services.Solution;
using Buildvana.Tool.Services.Versioning;

// The process runner is a fake. It writes what the project evaluation target of Buildvana SDK would write, and
// records the `dotnet test` invocation.
internal sealed class BuildPipelineTestStepTests
{
    private const string DumpDirectoryArgumentPrefix = "-property:BV_ProjectEvaluationDumpDirectory=";
    private const string FilterPrefix = "--property:BV_TestTargetFrameworks=";

    private const string Solution = """
                                    <Solution>
                                      <Project Path="src/Lib/Lib.csproj" />
                                      <Project Path="tests/Lib.Tests/Lib.Tests.csproj" />
                                    </Solution>
                                    """;

    [Test]
    public async Task RunAsync_WithoutTestApplications_SaysSoAndRunsNoTests()
    {
        var (runs, reporter) = await RunTestStepAsync(testFrameworks: []).ConfigureAwait(false);

        await Assert.That(runs).IsEmpty();
        await Assert.That(reporter.Messages).Contains((MessageLevel.Notice, "No test projects found, skipping tests."));
    }

    [Test]
    public async Task RunAsync_WhenEveryTestApplicationRuns_PassesNoFilter()
    {
        var (runs, _) = await RunTestStepAsync(testFrameworks: [Modern("net10.0"), Modern("net8.0")]).ConfigureAwait(false);

        var args = runs.Single();
        await Assert.That(args.Any(static arg => arg.StartsWith(FilterPrefix, StringComparison.Ordinal))).IsFalse();
    }

    [Test]
    public async Task RunAsync_WithATestApplicationThatNeedsWindows_RunsItOnWindowsAlone()
    {
        var (runs, reporter) = await RunTestStepAsync(testFrameworks: [NetFramework("net48"), Modern("net10.0")]).ConfigureAwait(false);

        var args = runs.Single();
        if (OperatingSystem.IsWindows())
        {
            await Assert.That(args.Any(static arg => arg.StartsWith(FilterPrefix, StringComparison.Ordinal))).IsFalse();
        }
        else
        {
            await Assert.That(args).Contains($"{FilterPrefix}net10.0");
            await Assert.That(reporter.Messages)
                .Contains((MessageLevel.Notice, "Skipping the net48 tests of Lib.Tests.csproj: they run on Windows alone."));
        }
    }

    [Test]
    public async Task RunAsync_WhenEveryTestApplicationNeedsWindows_RunsTestsOnWindowsAlone()
    {
        var (runs, reporter) = await RunTestStepAsync(testFrameworks: [NetFramework("net48")]).ConfigureAwait(false);

        if (OperatingSystem.IsWindows())
        {
            await Assert.That(runs.Count).IsEqualTo(1);
        }
        else
        {
            await Assert.That(runs).IsEmpty();
            await Assert.That(reporter.Messages)
                .Contains((MessageLevel.Notice, "Every test application was skipped, so no tests run."));
        }
    }

    [Test]
    public async Task RunAsync_WithRequestedFrameworks_RunsThoseAloneAndSaysWhatItSkips()
    {
        var (runs, reporter) = await RunTestStepAsync(
            testFrameworks: [Modern("net10.0"), Modern("net8.0")],
            requestedFrameworks: ["net8.0"]).ConfigureAwait(false);

        var args = runs.Single();
        await Assert.That(args).Contains($"{FilterPrefix}net8.0");
        await Assert.That(reporter.Messages)
            .Contains((MessageLevel.Info, "Skipping the net10.0 tests of Lib.Tests.csproj: --framework does not name net10.0."));
    }

    // A CI workflow shared among projects passes one list of frameworks to each, so a framework that no test project
    // targets is no error.
    [Test]
    public async Task RunAsync_WithARequestedFrameworkNoTestProjectTargets_SaysSoAndRunsNoTests()
    {
        var (runs, reporter) = await RunTestStepAsync(
            testFrameworks: [Modern("net10.0")],
            requestedFrameworks: ["net48"]).ConfigureAwait(false);

        await Assert.That(runs).IsEmpty();
        await Assert.That(reporter.Messages).Contains((MessageLevel.Notice, "No test project targets net48."));
        await Assert.That(reporter.Messages).Contains((MessageLevel.Notice, "Every test application was skipped, so no tests run."));
    }

    private static async Task<(List<IReadOnlyList<string>> TestRuns, CaptureReporter Reporter)> RunTestStepAsync(
        ProjectEvaluationDumpTargetFramework[] testFrameworks,
        string[]? requestedFrameworks = null)
    {
        using var home = new TempHome();
        home.WriteFile("Test.slnx", Solution);
        var dumps = new[] {
            Dump(home, "src", "Lib", [Library("net10.0")]),
            Dump(home, "tests", "Lib.Tests", testFrameworks),
        };

        List<IReadOnlyList<string>> testRuns = [];
        var runner = new FakeProcessRunner {
            OnRun = (executable, args) => {
                if (args[0] == "test")
                {
                    testRuns.Add(args);
                }
                else
                {
                    WriteDumps(args, dumps);
                }

                return new ProcessResult(executable, 0, string.Empty, string.Empty, TimeSpan.Zero);
            },
        };

        var reporter = new CaptureReporter();
        var solutions = new HomeDirectorySolutionContextFactory(home.Provider);
        var config = new BuildvanaConfig();
        var pipeline = new BuildPipeline(
            solutions.Create(),
            new SolutionInfoReader(solutions, new SolutionTargetRunner(home.Provider, runner, reporter), reporter),
            new DotNetService(
                reporter,
                runner,
                new LocalPlatform(),
                new Lazy<VersionService>(static () => throw new InvalidOperationException("A test run reads no version.")),
                config),
            reporter,
            new HookRunner(reporter, home.Provider, new FakeFileBasedAppRunner()),
            config);

        await pipeline.RunAsync(BuildStep.Test, "Release", requestedFrameworks).ConfigureAwait(false);
        return (testRuns, reporter);
    }

    private static ProjectEvaluationDump Dump(
        TempHome home,
        string folder,
        string name,
        ProjectEvaluationDumpTargetFramework[] targetFrameworks)
        => new() {
            ProjectFullPath = Path.Combine(home.RootPath, folder, name, $"{name}.csproj"),
            IsMultiTargeting = targetFrameworks.Length > 1,
            TargetFrameworks = targetFrameworks,
        };

    private static void WriteDumps(IReadOnlyList<string> args, ProjectEvaluationDump[] dumps)
    {
        var argument = args.Single(static arg => arg.StartsWith(DumpDirectoryArgumentPrefix, StringComparison.Ordinal));
        var directory = argument[DumpDirectoryArgumentPrefix.Length..];
        _ = Directory.CreateDirectory(directory);
        foreach (var dump in dumps)
        {
            var json = JsonSerializer.Serialize(dump, ProjectEvaluationDumpJsonContext.Default.ProjectEvaluationDump);
            File.WriteAllText(Path.Combine(directory, $"{Path.GetFileNameWithoutExtension(dump.ProjectFullPath)}.json"), json);
        }
    }

    private static ProjectEvaluationDumpTargetFramework Library(string targetFramework)
        => new() { TargetFramework = targetFramework, TargetFrameworkIdentifier = ".NETCoreApp", TargetPath = "Lib.dll" };

    private static ProjectEvaluationDumpTargetFramework NetFramework(string targetFramework)
        => Application(targetFramework, ".NETFramework", "Windows");

    private static ProjectEvaluationDumpTargetFramework Modern(string targetFramework)
        => Application(targetFramework, ".NETCoreApp", platform: null);

    private static ProjectEvaluationDumpTargetFramework Application(
        string targetFramework,
        string identifier,
        string? platform)
        => new() {
            TargetFramework = targetFramework,
            TargetFrameworkIdentifier = identifier,
            TargetPlatformIdentifier = platform,
            TargetPath = "Lib.Tests.dll",
            OutputType = "Exe",
            IsTestProject = true,
            IsTestingPlatformApplication = true,
        };
}
