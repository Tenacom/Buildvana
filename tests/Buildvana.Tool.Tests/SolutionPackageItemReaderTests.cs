// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text.Json;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Dependencies;
using Buildvana.Core.Process;
using Buildvana.Core.Testing;
using Buildvana.Tool.Services.Dependencies;
using Buildvana.Tool.Services.Solution;

// The reader runs MSBuild.
// A fake process runner writes the package item dumps into the directory named on the command line.
internal sealed class SolutionPackageItemReaderTests
{
    private const string DumpDirectoryArgumentPrefix = "-property:BV_PackageItemDumpDirectory=";

    private const string Solution = """
                                    <Solution>
                                      <Project Path="src/A/A.csproj" />
                                    </Solution>
                                    """;

    [Test]
    public async Task ReadAsync_RunsTheDumpTargetThroughADriverProject()
    {
        using var home = new TempHome();
        var runner = new FakeProcessRunner { OnRun = WriteDumps("A", "net10.0") };
        _ = await CreateReader(home, runner).ReadAsync(CreateSolution(home)).ConfigureAwait(false);
        var args = string.Join(" ", runner.Runs.Single().Args);
        await Assert.That(args).Contains("msbuild");
        await Assert.That(args).Contains("driver.proj");
        await Assert.That(args).Contains("-target:" + SolutionDriverProject.TargetName);
        await Assert.That(args).Contains(DumpDirectoryArgumentPrefix);
        await Assert.That(args).Contains("-property:BV_SuppressTransitiveOverrides=true");
    }

    [Test]
    public async Task ReadAsync_ReturnsOneDumpPerFileTheTargetWrote()
    {
        using var home = new TempHome();
        var runner = new FakeProcessRunner { OnRun = WriteDumps("A", "net9.0", "net10.0") };
        var dumps = await CreateReader(home, runner).ReadAsync(CreateSolution(home)).ConfigureAwait(false);
        await Assert.That(dumps.Count).IsEqualTo(2);
        await Assert.That(dumps.Select(static dump => dump.TargetFramework)).Contains("net10.0");
    }

    // The directory holds the files of the last run, and a project dropped from the solution must not go on
    // being read from it.
    [Test]
    public async Task ReadAsync_ForgetsWhatAnEarlierRunWrote()
    {
        using var home = new TempHome();
        WriteStaleDump(home);
        var runner = new FakeProcessRunner { OnRun = WriteDumps("A", "net10.0") };
        var dumps = await CreateReader(home, runner).ReadAsync(CreateSolution(home)).ConfigureAwait(false);
        await Assert.That(dumps.Single().ProjectFullPath).Contains("A.csproj");
    }

    // A project without Buildvana SDK writes no package item dump.
    // A solution of such projects would then read as a repository with no package versions.
    [Test]
    public async Task ReadAsync_WhenNoProjectAnswers_SaysSo()
    {
        using var home = new TempHome();
        var reporter = new CaptureReporter();
        var reader = new SolutionPackageItemReader(new SolutionTargetRunner(home.Provider, new FakeProcessRunner(), reporter), reporter);
        var dumps = await reader.ReadAsync(CreateSolution(home)).ConfigureAwait(false);
        await Assert.That(dumps).IsEmpty();
        await Assert.That(reporter.Messages.Any(static message => message.Level == MessageLevel.Warning)).IsTrue();
    }

    [Test]
    public async Task ReadAsync_WithNoProject_RunsNothing()
    {
        using var home = new TempHome();
        var runner = new FakeProcessRunner();
        var dumps = await CreateReader(home, runner).ReadAsync(CreateSolution(home, "<Solution />")).ConfigureAwait(false);
        await Assert.That(dumps).IsEmpty();
        await Assert.That(runner.Runs).IsEmpty();
    }

    [Test]
    public async Task ReadAsync_WhenEvaluationFails_ReportsAFailedStep()
    {
        using var home = new TempHome();
        var runner = new FakeProcessRunner {
            OnRun = static (executable, _)
                => new ProcessResult(executable, 1, "A.csproj(1,2): error MSB4025: no.", string.Empty, TimeSpan.Zero),
        };

        var reader = CreateReader(home, runner);
        var solution = CreateSolution(home);
        var exception = await Assert.That(async () => await reader.ReadAsync(solution).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");
        await Assert.That(exception.ExitCode).IsEqualTo(ExitCodes.ExternalProgramFailed);
    }

    [Test]
    public async Task ReadAsync_WithAnUnusableDump_StatesThatBuildvanaSdkFailed()
    {
        using var home = new TempHome();
        var runner = new FakeProcessRunner { OnRun = WriteText("broken.json", "{ not json") };
        var reader = CreateReader(home, runner);
        var solution = CreateSolution(home);
        var exception = await Assert.That(async () => await reader.ReadAsync(solution).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");
        await Assert.That(exception.ExitCode).IsEqualTo(ExitCodes.BuildvanaSdkFailed);
    }

    private static SolutionPackageItemReader CreateReader(TempHome home, IProcessRunner runner)
        => new(new SolutionTargetRunner(home.Provider, runner, NullReporter.Instance), NullReporter.Instance);

    private static SolutionContext CreateSolution(TempHome home, string content = Solution)
    {
        home.WriteFile("Test.slnx", content);
        return new HomeDirectorySolutionContextFactory(home.Provider).Create();
    }

    private static Func<string, IReadOnlyList<string>, ProcessResult> WriteDumps(
        string projectName,
        params string[] targetFrameworks)
        => (executable, args) => {
            var directory = DumpDirectoryOf(args);
            foreach (var targetFramework in targetFrameworks)
            {
                var dump = new PackageItemDump {
                    ProjectFullPath = $@"C:\repo\src\{projectName}\{projectName}.csproj",
                    TargetFramework = targetFramework,
                };

                Write(directory, $"{projectName}-{targetFramework}.json", Serialize(dump));
            }

            return new ProcessResult(executable, 0, string.Empty, string.Empty, TimeSpan.Zero);
        };

    private static Func<string, IReadOnlyList<string>, ProcessResult> WriteText(string fileName, string content)
        => (executable, args) => {
            Write(DumpDirectoryOf(args), fileName, content);
            return new ProcessResult(executable, 0, string.Empty, string.Empty, TimeSpan.Zero);
        };

    private static void WriteStaleDump(TempHome home)
    {
        var dump = new PackageItemDump { ProjectFullPath = @"C:\repo\src\Gone\Gone.csproj" };
        Write(home.GetFullPath(".buildvana-temp/package-item-dump"), "gone.json", Serialize(dump));
    }

    private static string Serialize(PackageItemDump dump)
        => JsonSerializer.Serialize(dump, PackageItemDumpJsonContext.Default.PackageItemDump);

    private static void Write(string directory, string fileName, string content)
    {
        _ = Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, fileName), content);
    }

    private static string DumpDirectoryOf(IReadOnlyList<string> args)
    {
        var argument = args.Single(static arg => arg.StartsWith(DumpDirectoryArgumentPrefix, StringComparison.Ordinal));
        return argument[DumpDirectoryArgumentPrefix.Length..];
    }
}
