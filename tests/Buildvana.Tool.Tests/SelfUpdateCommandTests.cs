// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core;
using Buildvana.Core.Configuration;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Json;
using Buildvana.Core.Testing;
using Buildvana.Runtime;
using Buildvana.Tool.Commands;
using Buildvana.Tool.Services.SelfUpdate;
using NuGet.Versioning;
using Spectre.Console.Testing;

internal sealed class SelfUpdateCommandTests
{
    private const string OwnVersion = "2.1.41-preview";

    [Test]
    public async Task ExecuteAsync_PrintsTheReport_AndReturnsZero()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, OwnVersion);
        WriteToolManifest(home, OwnVersion);
        WriteConfigFile(home, OwnVersion);
        const string project = """
            <Project>
              <ItemGroup>
                <PackageReference Include="Buildvana.Runtime" Version="2.1.41-preview" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("App.csproj", project);
        var console = new TestConsole();
        var command = new SelfUpdateCommand(CreateService(home), new SelfUpdateSettings(), console);

        var exitCode = await command.ExecuteAsync(CancellationToken.None).ConfigureAwait(false);

        await Assert.That(exitCode).IsEqualTo(ExitCodes.Success);
        await Assert.That(console.Output).Contains("bv: 2.1.41-preview (tool manifest, unchanged)");
        await Assert.That(console.Output).Contains("Buildvana.Sdk: 2.1.41-preview (global.json, unchanged)");
        await Assert.That(console.Output).Contains("Buildvana.Runtime: 2.1.41-preview (App.csproj, unchanged)");
        await Assert.That(console.Output).Contains("buildvana.jsonc: schema reference unchanged");
    }

    [Test]
    public async Task ExecuteAsync_WithoutConfigFile_OmitsTheConfigLine()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, OwnVersion);
        WriteToolManifest(home, OwnVersion);
        var console = new TestConsole();
        var command = new SelfUpdateCommand(CreateService(home), new SelfUpdateSettings(), console);

        _ = await command.ExecuteAsync(CancellationToken.None).ConfigureAwait(false);

        await Assert.That(console.Lines.Count).IsEqualTo(2);
    }

    // With Buildvana versions newer than the --to version, the update succeeds only when --force reaches the
    // service. The downgrade that the update makes proves the wiring.
    [Test]
    public async Task ExecuteAsync_ForwardsForceToTheUpdate()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.42-preview");
        WriteToolManifest(home, "2.1.42-preview");
        var runner = new FakeProcessRunner();
        var settings = new SelfUpdateSettings { Force = true, To = OwnVersion };
        var command = new SelfUpdateCommand(CreateService(home, runner), settings, new TestConsole());

        var exitCode = await command.ExecuteAsync(CancellationToken.None).ConfigureAwait(false);

        await Assert.That(exitCode).IsEqualTo(ExitCodes.Success);
        await Assert.That(runner.Runs.Count).IsEqualTo(1);
    }

    // The local bv is at a stable version, and the running bv is the one prerelease above it. A default run
    // would stay on the stable version and hand off. Only --preview makes the running bv the target.
    [Test]
    public async Task ExecuteAsync_ForwardsPreviewToTheUpdate()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40");
        WriteToolManifest(home, "2.1.40");
        var console = new TestConsole();
        var versionSource = new FakePackageVersionSource().Knows("bv", ["2.1.40", OwnVersion]);
        var service = CreateService(home, new FakeProcessRunner(), versionSource);
        var command = new SelfUpdateCommand(service, new SelfUpdateSettings { Preview = true }, console);

        _ = await command.ExecuteAsync(CancellationToken.None).ConfigureAwait(false);

        await Assert.That(console.Output).Contains("bv: 2.1.40 -> 2.1.41-preview (tool manifest)");
    }

    // The sources list 2.1.43-preview, so a default run would hand off to it. A repair stays on the version of
    // the local bv, which is the running bv, and asks no source.
    [Test]
    public async Task ExecuteAsync_ForwardsRepairToTheUpdate()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40-preview");
        WriteToolManifest(home, OwnVersion);
        var console = new TestConsole();
        var versionSource = new FakePackageVersionSource().Knows("bv", ["2.1.43-preview"]);
        var service = CreateService(home, new FakeProcessRunner(), versionSource);
        var command = new SelfUpdateCommand(service, new SelfUpdateSettings { Repair = true }, console);

        _ = await command.ExecuteAsync(CancellationToken.None).ConfigureAwait(false);

        await Assert.That(versionSource.Asked.Count).IsEqualTo(0);
        await Assert.That(console.Output).Contains("Buildvana.Sdk: 2.1.40-preview -> 2.1.41-preview (global.json)");
    }

    // The sources list 2.1.43-preview, so a default run would hand off to it and print nothing here. The
    // report of an in-place update is the observable proof that --to reached the service.
    [Test]
    public async Task ExecuteAsync_ForwardsToVersionToTheUpdate()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40-preview");
        WriteToolManifest(home, "2.1.40-preview");
        var console = new TestConsole();
        var versionSource = new FakePackageVersionSource().Knows("bv", ["2.1.40-preview", "2.1.43-preview"]);
        var settings = new SelfUpdateSettings { To = OwnVersion };
        var command = new SelfUpdateCommand(CreateService(home, new FakeProcessRunner(), versionSource), settings, console);

        var exitCode = await command.ExecuteAsync(CancellationToken.None).ConfigureAwait(false);

        await Assert.That(exitCode).IsEqualTo(ExitCodes.Success);
        await Assert.That(console.Output).Contains("bv: 2.1.40-preview -> 2.1.41-preview (tool manifest)");
        await Assert.That(console.Output).Contains("Buildvana.Sdk: 2.1.40-preview -> 2.1.41-preview (global.json)");
    }

    [Test]
    public async Task ExecuteAsync_WithInvalidToVersion_FailsBeforeChangingAnything()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, OwnVersion);
        WriteToolManifest(home, OwnVersion);
        var runner = new FakeProcessRunner();
        var settings = new SelfUpdateSettings { To = "not-a-version" };
        var command = new SelfUpdateCommand(CreateService(home, runner), settings, new TestConsole());

        await Assert
            .That(async () => _ = await command.ExecuteAsync(CancellationToken.None).ConfigureAwait(false))
            .Throws<BuildFailedException>()
            .WithMessageContaining("--to", StringComparison.Ordinal);
        await Assert.That(runner.Runs.Count).IsEqualTo(0);
    }

    // The handed-off run prints its own report, so this run prints nothing. The command returns the exit code
    // of the handed-off run.
    [Test]
    public async Task ExecuteAsync_WhenHandedOff_PrintsNothing_AndReturnsTheChildExitCode()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, OwnVersion);
        WriteToolManifest(home, OwnVersion);
        var console = new TestConsole();
        var runner = new FakeProcessRunner { OnRunWithInheritedStdio = static (_, _) => 3 };
        var versionSource = new FakePackageVersionSource().Knows("bv", ["2.1.43-preview"]);
        var command = new SelfUpdateCommand(CreateService(home, runner, versionSource), new SelfUpdateSettings(), console);

        var exitCode = await command.ExecuteAsync(CancellationToken.None).ConfigureAwait(false);

        await Assert.That(exitCode).IsEqualTo(3);
        await Assert.That(runner.InheritedStdioRuns.Count).IsEqualTo(1);
        await Assert.That(console.Output).IsEmpty();
    }

    private static SelfVersionService CreateService(
        TempHome home,
        FakeProcessRunner? processRunner = null,
        FakePackageVersionSource? versionSource = null)
    {
        var runner = processRunner ?? new FakeProcessRunner();
        return new SelfVersionService(
            NullReporter.Instance,
            home.Provider,
            new BuildvanaJsonConfigProvider(home.Provider),
            new JsonHelper(),
            runner,
            new BuildvanaVersionUpdater(
                home.Provider,
                new Lazy<BuildvanaConfig>(static () => new BuildvanaConfig()),
                NullReporter.Instance),
            new SelfUpdateTargetResolver(
                versionSource ?? new FakePackageVersionSource().Knows("bv", [OwnVersion]),
                NuGetVersion.Parse(OwnVersion)),
            new SelfUpdateHandoff(NullReporter.Instance, home.Provider, runner, []),
            NuGetVersion.Parse(OwnVersion));
    }

    private static void WriteGlobalJson(TempHome home, string sdkVersion)
    {
        var content = $$"""
            {
              "msbuild-sdks": {
                "Buildvana.Sdk": "{{sdkVersion}}"
              }
            }

            """;
        home.WriteFile("global.json", content);
    }

    private static void WriteConfigFile(TempHome home, string version)
    {
        var content = $$"""
            {
              "$schema": "https://raw.githubusercontent.com/Tenacom/Buildvana/{{version}}/schemas/buildvana.schema.json"
            }

            """;
        home.WriteFile("buildvana.jsonc", content);
    }

    private static void WriteToolManifest(TempHome home, string version)
    {
        var content = $$"""
            {
              "version": 1,
              "isRoot": true,
              "tools": {
                "bv": {
                  "version": "{{version}}",
                  "commands": [
                    "bv"
                  ]
                }
              }
            }

            """;
        home.WriteFile("dotnet-tools.json", content);
    }
}
