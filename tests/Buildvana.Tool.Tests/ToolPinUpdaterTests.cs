// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using Buildvana.Core;
using Buildvana.Core.Configuration;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Testing;
using Buildvana.Tool.Services.Dependencies;
using Louis.Processes;
using NuGet.Versioning;

internal sealed class ToolPinUpdaterTests
{
    // The command line names the tool manifest of each pin.
    // A pin read from a tool manifest in a subdirectory then goes back to that tool manifest.
    [Test]
    public async Task UpdateAsync_DelegatesEachToolToTheCli()
    {
        using var home = new TempHome();
        var runner = new FakeProcessRunner();
        var resolutions = new[] { Moving("ngbv", "0.5.1", "0.6.0"), Moving("docfx", "2.78.3", "2.79.0", "docs/dotnet-tools.json") };
        await UpdateAsync(home, runner, resolutions).ConfigureAwait(false);
        await Assert.That(runner.Runs.Count).IsEqualTo(2);
        await Assert.That(string.Join(" ", runner.Runs[0].Args))
            .IsEqualTo("tool update ngbv --local --version 0.6.0 --tool-manifest dotnet-tools.json");
        await Assert.That(string.Join(" ", runner.Runs[1].Args))
            .IsEqualTo("tool update docfx --local --version 2.79.0 --tool-manifest docs/dotnet-tools.json");
        await Assert.That(runner.Runs[0].WorkingDirectory).IsEqualTo(home.RootPath);
        await Assert.That(runner.Runs[0].OutputEncoding).IsNull();
    }

    // The CLI refuses to lower a tool's version unless told that lowering it is the point.
    [Test]
    public async Task UpdateAsync_OfADowngrade_TellsTheCliToAllowIt()
    {
        using var home = new TempHome();
        var runner = new FakeProcessRunner();
        await UpdateAsync(home, runner, Moving("ngbv", "0.6.0", "0.5.1")).ConfigureAwait(false);
        await Assert.That(string.Join(" ", runner.Runs.Single().Args))
            .IsEqualTo("tool update ngbv --local --version 0.5.1 --allow-downgrade --tool-manifest dotnet-tools.json");
    }

    [Test]
    public async Task UpdateAsync_LeavesAToolThatDoesNotMoveAlone()
    {
        using var home = new TempHome();
        var runner = new FakeProcessRunner();
        var declaration = VersionDeclaration.Create(DependencyScope.Tools, "ngbv", "0.5.1", "dotnet-tools.json");
        var resolution = new VersionResolution { Declaration = declaration, Policy = Policy(), State = VersionResolutionState.UpToDate };
        await UpdateAsync(home, runner, resolution).ConfigureAwait(false);
        await Assert.That(runner.Runs).IsEmpty();
    }

    // A tool the CLI refuses to update stops the run: the tools after it are not updated either.
    [Test]
    public async Task UpdateAsync_WhenAnUpdateFails_StopsThere()
    {
        using var home = new TempHome();
        var runner = new FakeProcessRunner {
            OnRun = static (executable, args)
                => new ProcessResult(CommandLineFormatter.Format(executable, args), 1, string.Empty, "boom", TimeSpan.Zero),
        };

        var resolutions = new[] { Moving("ngbv", "0.5.1", "0.6.0"), Moving("bv", "2.1.0", "2.2.0") };

        // ReSharper disable once AccessToDisposedClosure // the assertion invokes the delegate before returning
        var exception = await Assert.That(async () => await UpdateAsync(home, runner, resolutions).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");
        await Assert.That(exception.ExitCode).IsEqualTo(ExitCodes.ExternalProgramFailed);
        await Assert.That(runner.Runs.Count).IsEqualTo(1);
    }

    [Test]
    [MatrixDataSource]
    public async Task UpdateAsync_KeepsTheLineEndingsAndTheFinalNewline(
        [Matrix("\n", "\r\n")] string newLine,
        [Matrix(true, false)] bool hasFinalNewline,
        [Matrix("\n", "\r\n")] string platformNewLine,
        [Matrix("dotnet-tools.json", "docs/dotnet-tools.json")] string manifest)
    {
        using var home = new TempHome();
        home.WriteFile(manifest, ManifestText("ngbv", "0.5.1", newLine, hasFinalNewline));
        var runner = new FakeProcessRunner { OnRun = new DotNetToolSimulator(home, platformNewLine).Run };
        await UpdateAsync(home, runner, Moving("ngbv", "0.5.1", "0.6.0", manifest)).ConfigureAwait(false);
        await Assert.That(home.ReadFile(manifest)).IsEqualTo(ManifestText("ngbv", "0.6.0", newLine, hasFinalNewline));
    }

    // The failing command may have written its tool manifest already.
    [Test]
    [Arguments(false, "2.1.0")]
    [Arguments(true, "2.2.0")]
    public async Task UpdateAsync_WhenAnUpdateFails_LeavesEveryToolManifestInItsFormat(bool writesBeforeFailing, string versionAfter)
    {
        const string otherManifest = "docs/dotnet-tools.json";
        using var home = new TempHome();
        home.WriteFile("dotnet-tools.json", ManifestText("ngbv", "0.5.1", "\n", hasFinalNewline: true));
        home.WriteFile(otherManifest, ManifestText("bv", "2.1.0", "\n", hasFinalNewline: true));
        var simulator = new DotNetToolSimulator(home, "\r\n") { FailingId = "bv", WritesBeforeFailing = writesBeforeFailing };
        var runner = new FakeProcessRunner { OnRun = simulator.Run };
        var resolutions = new[] { Moving("ngbv", "0.5.1", "0.6.0"), Moving("bv", "2.1.0", "2.2.0", otherManifest) };

        // ReSharper disable once AccessToDisposedClosure // the assertion invokes the delegate before returning
        await Assert.That(async () => await UpdateAsync(home, runner, resolutions).ConfigureAwait(false)).Throws<BuildFailedException>();
        await Assert.That(home.ReadFile("dotnet-tools.json")).IsEqualTo(ManifestText("ngbv", "0.6.0", "\n", hasFinalNewline: true));
        await Assert.That(home.ReadFile(otherManifest)).IsEqualTo(ManifestText("bv", versionAfter, "\n", hasFinalNewline: true));
    }

    private static string ManifestText(string id, string version, string newLine, bool hasFinalNewline)
    {
        var text = $$"""
            {
              "version": 1,
              "isRoot": true,
              "tools": {
                "{{id}}": {
                  "version": "{{version}}"
                }
              }
            }
            """;
        return text.ReplaceLineEndings(newLine) + (hasFinalNewline ? newLine : string.Empty);
    }

    private static PackageUpdatePolicy Policy()
    {
        _ = PackageUpdatePolicy.TryParse("minor", out var policy);
        return policy;
    }

    private static VersionResolution Moving(string id, string from, string to, string declaringFile = "dotnet-tools.json")
        => new() {
            Declaration = VersionDeclaration.Create(DependencyScope.Tools, id, from, declaringFile),
            Policy = Policy(),
            State = VersionResolutionState.Updated,
            Target = NuGetVersion.Parse(to),
        };

    private static Task UpdateAsync(TempHome home, FakeProcessRunner runner, params VersionResolution[] resolutions)
        => new ToolPinUpdater(runner, home.Provider, NullReporter.Instance).UpdateAsync(resolutions);
}
