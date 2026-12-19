// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Testing;
using Buildvana.Runtime;
using Buildvana.Tool.Build;
using Buildvana.Tool.Services;
using Buildvana.Tool.Services.Hooks;
using Buildvana.Tool.Services.Platforms;
using Buildvana.Tool.Services.Solution;
using Buildvana.Tool.Services.Versioning;

internal sealed class BuildPipelineCleanStepTests
{
    private const string Solution = """
                                    <Solution>
                                      <Project Path="src/Lib/Lib.csproj" />
                                      <Project Path="src/App/App.csproj" />
                                    </Solution>
                                    """;

    private const string HooksSkipped = $"Hook build cache cleaning skipped: no {WellKnownPaths.HooksDirectory} directory.";

    private static readonly string[] Directories = [
        "src/Lib/bin",
        "src/Lib/obj",
        "src/App/bin",
        "src/App/obj",
        "artifacts",
        ".buildvana-temp",
        "TestResults",
        ".vs",
        "_ReSharper.Caches",
        "temp",
    ];

    [Test]
    [Arguments(CleanAreas.Build, "src/Lib/bin,src/Lib/obj,src/App/bin,src/App/obj")]
    [Arguments(CleanAreas.Artifacts, "artifacts")]
    [Arguments(CleanAreas.Scratch, ".buildvana-temp")]
    [Arguments(CleanAreas.Test, "TestResults")]
    [Arguments(CleanAreas.VisualStudio, ".vs")]
    [Arguments(CleanAreas.ReSharper, "_ReSharper.Caches")]
    [Arguments(CleanAreas.Artifacts | CleanAreas.Test, "artifacts,TestResults")]
    [Arguments(
        CleanAreas.All,
        "src/Lib/bin,src/Lib/obj,src/App/bin,src/App/obj,artifacts,.buildvana-temp,TestResults,.vs,_ReSharper.Caches")]
    public async Task CleanAsync_WipesTheNamedAreasAlone(CleanAreas areas, string wiped)
    {
        using var home = CreateHome();
        var (pipeline, _) = CreatePipeline(home);

        await pipeline.CleanAsync(areas).ConfigureAwait(false);

        await Assert.That(Wiped(home)).IsEquivalentTo(wiped.Split(','));
    }

    [Test]
    public async Task CleanAsync_WithHooks_CleansTheBuildCachesOfTheHooks()
    {
        using var home = CreateHome();
        var (pipeline, reporter) = CreatePipeline(home);

        await pipeline.CleanAsync(CleanAreas.Hooks).ConfigureAwait(false);

        await Assert.That(reporter.Messages).Contains((MessageLevel.Detail, HooksSkipped));
    }

    [Test]
    public async Task CleanAsync_WithoutHooks_LeavesTheBuildCachesOfTheHooksAlone()
    {
        using var home = CreateHome();
        var (pipeline, reporter) = CreatePipeline(home);

        await pipeline.CleanAsync(CleanAreas.All & ~CleanAreas.Hooks).ConfigureAwait(false);

        await Assert.That(reporter.Messages).DoesNotContain((MessageLevel.Detail, HooksSkipped));
    }

    [Test]
    public async Task CleanAsync_RunsTheCleanStep()
    {
        using var home = CreateHome();
        var (pipeline, reporter) = CreatePipeline(home);

        await pipeline.CleanAsync(CleanAreas.Artifacts).ConfigureAwait(false);

        await Assert.That(reporter.ActivityTitles).IsEquivalentTo([nameof(BuildStep.Clean)]);
    }

    [Test]
    public async Task RunAsync_Clean_WipesTheDefaultAreas()
    {
        using var home = CreateHome();
        var (pipeline, reporter) = CreatePipeline(home);

        await pipeline.RunAsync(BuildStep.Clean).ConfigureAwait(false);

        string[] expected = ["src/Lib/bin", "src/Lib/obj", "src/App/bin", "src/App/obj", "artifacts", ".buildvana-temp", "TestResults"];
        await Assert.That(Wiped(home)).IsEquivalentTo(expected);
        await Assert.That(reporter.Messages).Contains((MessageLevel.Detail, HooksSkipped));
    }

    private static TempHome CreateHome()
    {
        var home = new TempHome();
        home.WriteFile("Test.slnx", Solution);
        foreach (var directory in Directories)
        {
            _ = Directory.CreateDirectory(FullPath(home, directory));
        }

        return home;
    }

    private static (BuildPipeline Pipeline, CaptureReporter Reporter) CreatePipeline(TempHome home)
    {
        var reporter = new CaptureReporter();
        var runner = new FakeProcessRunner {
            OnRun = static (_, _) => throw new InvalidOperationException("The clean step runs no process."),
        };

        var solutions = new HomeDirectorySolutionContextFactory(home.Provider);
        var config = new BuildvanaConfig();
        var pipeline = new BuildPipeline(
            solutions.Create(),
            new SolutionInfoReader(solutions, new SolutionTargetRunner(home.Provider, runner, reporter), reporter),
            new DotNetService(
                reporter,
                runner,
                new LocalPlatform(),
                new Lazy<VersionService>(static () => throw new InvalidOperationException("The clean step reads no version.")),
                config),
            reporter,
            new HookRunner(reporter, home.Provider, new FakeFileBasedAppRunner()),
            config);

        return (pipeline, reporter);
    }

    private static string[] Wiped(TempHome home)
        => [.. Directories.Where(directory => !Directory.Exists(FullPath(home, directory)))];

    private static string FullPath(TempHome home, string directory)
        => Path.Combine([home.RootPath, .. directory.Split('/')]);
}
