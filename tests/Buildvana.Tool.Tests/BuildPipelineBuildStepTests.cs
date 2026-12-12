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
// records each `dotnet build` invocation, with the text of the project it builds.
internal sealed class BuildPipelineBuildStepTests
{
    private const string DumpDirectoryArgumentPrefix = "-property:BV_ProjectEvaluationDumpDirectory=";

    private const string Solution = """
                                    <Solution>
                                      <Project Path="src/Lib/Lib.csproj" />
                                      <Project Path="src/App/App.csproj" />
                                      <Project Path="src/Other/Other.csproj" />
                                      <Project Path="tests/Lib.Tests/Lib.Tests.csproj" />
                                    </Solution>
                                    """;

    private const string SolutionOfReachedProjects = """
                                                     <Solution>
                                                       <Project Path="src/Lib/Lib.csproj" />
                                                       <Project Path="src/App/App.csproj" />
                                                       <Project Path="tests/Lib.Tests/Lib.Tests.csproj" />
                                                     </Solution>
                                                     """;

    [Test]
    public async Task RunAsync_WithoutRequestedFrameworks_BuildsTheSolution()
    {
        var (builds, _) = await RunBuildStepAsync(requestedFrameworks: null).ConfigureAwait(false);

        var build = builds.Single();
        await Assert.That(build.Args[1]).EndsWith("Test.slnx");
        await Assert.That(build.Project).IsNull();
    }

    [Test]
    public async Task RunAsync_WithRequestedFrameworks_BuildsTheProjectsForThoseAlone()
    {
        var (builds, _) = await RunBuildStepAsync(requestedFrameworks: ["net48"]).ConfigureAwait(false);

        var project = await Assert.That(builds.Single().Project).IsNotNull();
        await Assert.That(project).Contains("""Lib.Tests.csproj" AdditionalProperties="TargetFramework=net48" />""");
        await Assert.That(project).DoesNotContain("TargetFramework=net10.0");
        await Assert.That(project).DoesNotContain("Lib.csproj");
        await Assert.That(project).DoesNotContain("App.csproj");
    }

    // A project reference asks a project that does not multi-target for its build with no TargetFramework property,
    // and the driver project must ask for the same build.
    [Test]
    public async Task RunAsync_WithRequestedFrameworks_BuildsAProjectThatDoesNotMultiTargetWithoutTheProperty()
    {
        var (builds, _) = await RunBuildStepAsync(requestedFrameworks: ["net10.0"]).ConfigureAwait(false);

        var project = await Assert.That(builds.Single().Project).IsNotNull();
        await Assert.That(project).Contains("""App.csproj" />""");
        await Assert.That(project).Contains("""Lib.csproj" AdditionalProperties="TargetFramework=net10.0" />""");
        await Assert.That(project).Contains("""Lib.Tests.csproj" AdditionalProperties="TargetFramework=net10.0" />""");
    }

    // `dotnet test` runs a test project that Buildvana SDK does not reach in every target framework.
    [Test]
    public async Task RunAsync_WithRequestedFrameworks_BuildsAProjectThatBuildvanaSdkDoesNotReachInFull()
    {
        var (builds, _) = await RunBuildStepAsync(requestedFrameworks: ["net48"]).ConfigureAwait(false);

        var project = await Assert.That(builds.Single().Project).IsNotNull();
        await Assert.That(project).Contains("""Other.csproj" />""");
    }

    [Test]
    public async Task RunAsync_WithRequestedFrameworks_BuildsWithoutRestoreAndWithTheSolutionProperties()
    {
        var (builds, _) = await RunBuildStepAsync(requestedFrameworks: ["net10.0"]).ConfigureAwait(false);

        var args = builds.Single().Args;
        await Assert.That(args).Contains("--no-restore");
        await Assert.That(args).Contains("-p:Configuration=Release");
        await Assert.That(args).Contains("-p:SolutionFileName=Test.slnx");
        await Assert.That(args).Contains($"-target:{SolutionDriverProject.TargetName}");
    }

    [Test]
    public async Task RunAsync_WithRequestedFrameworks_SaysWhatItSkipsAndWhatItBuildsInFull()
    {
        var (_, reporter) = await RunBuildStepAsync(requestedFrameworks: ["net48", "net9.0"]).ConfigureAwait(false);

        const string Unmatched = "Skipping the build of App.csproj: --framework names none of its target frameworks.";
        const string Unreached = "Building Other.csproj for every target framework: Buildvana SDK does not reach it, so its target frameworks are unknown.";
        await Assert.That(reporter.Messages).Contains((MessageLevel.Info, Unmatched));
        await Assert.That(reporter.Messages).Contains((MessageLevel.Notice, Unreached));
        await Assert.That(reporter.Messages).Contains((MessageLevel.Notice, "No project targets net9.0."));
    }

    // A CI workflow shared among projects passes one list of frameworks to each, so a framework that no project
    // targets is no error.
    [Test]
    public async Task RunAsync_WithARequestedFrameworkNoProjectTargets_SaysSoAndBuildsNothing()
    {
        var (builds, reporter) = await RunBuildStepAsync(requestedFrameworks: ["net9.0"], SolutionOfReachedProjects)
            .ConfigureAwait(false);

        await Assert.That(builds).IsEmpty();
        await Assert.That(reporter.Messages)
            .Contains((MessageLevel.Notice, "No project targets a framework that --framework names, so nothing is built."));
    }

    [Test]
    public async Task RunAsync_WithARequestedFrameworkNoProjectTargets_BuildsAProjectThatBuildvanaSdkDoesNotReach()
    {
        var (builds, _) = await RunBuildStepAsync(requestedFrameworks: ["net9.0"]).ConfigureAwait(false);

        var project = await Assert.That(builds.Single().Project).IsNotNull();
        await Assert.That(project).Contains("""Other.csproj" />""");
        await Assert.That(project).DoesNotContain("Lib.csproj");
        await Assert.That(project).DoesNotContain("App.csproj");
    }

    private static async Task<(List<BuildInvocation> Builds, CaptureReporter Reporter)> RunBuildStepAsync(
        string[]? requestedFrameworks,
        string solution = Solution)
    {
        using var home = new TempHome();
        home.WriteFile("Test.slnx", solution);
        var dumps = new[] {
            Dump(home, "src", "Lib", isMultiTargeting: true, ["netstandard2.0", "net10.0"]),
            Dump(home, "src", "App", isMultiTargeting: false, ["net10.0"]),
            Dump(home, "tests", "Lib.Tests", isMultiTargeting: true, ["net48", "net10.0"]),
        };

        List<BuildInvocation> builds = [];
        var runner = new FakeProcessRunner {
            OnRun = (executable, args) => {
                if (args[0] == "build")
                {
                    var path = args[1];
                    builds.Add(new(args, path.EndsWith(".proj", StringComparison.Ordinal) ? File.ReadAllText(path) : null));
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
                new Lazy<VersionService>(static () => throw new InvalidOperationException("A build reads no version.")),
                config),
            reporter,
            new HookRunner(reporter, home.Provider, new FakeFileBasedAppRunner()),
            config);

        await pipeline.RunAsync(BuildStep.Build, "Release", requestedFrameworks).ConfigureAwait(false);
        return (builds, reporter);
    }

    private static ProjectEvaluationDump Dump(
        TempHome home,
        string folder,
        string name,
        bool isMultiTargeting,
        string[] targetFrameworks)
        => new() {
            ProjectFullPath = Path.Combine(home.RootPath, folder, name, $"{name}.csproj"),
            IsMultiTargeting = isMultiTargeting,
            TargetFrameworks = [
                .. targetFrameworks.Select(targetFramework => new ProjectEvaluationDumpTargetFramework {
                    TargetFramework = targetFramework,
                    TargetFrameworkIdentifier = ".NETCoreApp",
                    TargetPath = $"{name}.dll",
                }),
            ],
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
}
