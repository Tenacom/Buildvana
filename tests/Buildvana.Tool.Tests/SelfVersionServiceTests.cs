// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using Buildvana.Core;
using Buildvana.Core.Configuration;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Json;
using Buildvana.Core.Testing;
using Buildvana.Runtime;
using Buildvana.Tool.Services.SelfUpdate;
using Louis.Processes;
using NuGet.Versioning;
using TUnit.Assertions.Enums;

internal sealed class SelfVersionServiceTests
{
    [Test]
    [Arguments("2.1.41-preview", "2.1.41-preview")]
    [Arguments("2.1.41-preview+g0123abc", "2.1.41-preview")]
    [Arguments("2.1.41-preview", "2.1.41-preview+g0123abc")]
    public async Task EnsureSdkVersionMatch_WithMatchingSdkVersion_Passes(string ownVersion, string sdkVersion)
    {
        using var home = new TempHome();
        WriteGlobalJson(home, sdkVersion);
        var service = CreateService(home, ownVersion);

        await Assert.That(service.EnsureSdkVersionMatch).ThrowsNothing();
    }

    [Test]
    [Arguments("2.1.40-preview")]
    [Arguments("2.1.42-preview")]
    [Arguments("2.1.41")]
    public async Task EnsureSdkVersionMatch_WithMismatchedSdkVersion_FailsNamingBothVersionsAndTheFix(string sdkVersion)
    {
        using var home = new TempHome();
        WriteGlobalJson(home, sdkVersion);
        var service = CreateService(home, "2.1.41-preview");

        var exception = Assert.Throws<BuildFailedException>(service.EnsureSdkVersionMatch);

        await Assert.That(exception.Message).Contains(sdkVersion);
        await Assert.That(exception.Message).Contains("2.1.41-preview");
        await Assert.That(exception.Message).Contains("dotnet bv self-update --repair");
    }

    [Test]
    public async Task EnsureSdkVersionMatch_WithoutGlobalJson_Fails()
    {
        using var home = new TempHome();
        var service = CreateService(home, "2.1.41-preview");

        var exception = Assert.Throws<BuildFailedException>(service.EnsureSdkVersionMatch);

        await Assert.That(exception.Message).Contains("global.json");
        await Assert.That(exception.Message).Contains("dotnet bv self-update --repair");
    }

    [Test]
    public async Task EnsureSdkVersionMatch_WithoutSdksSection_Fails()
    {
        using var home = new TempHome();
        home.WriteFile("global.json", """{ "sdk": { "version": "10.0.302" } }""");
        var service = CreateService(home, "2.1.41-preview");

        await Assert.That(service.EnsureSdkVersionMatch)
            .Throws<BuildFailedException>()
            .WithMessageContaining("msbuild-sdks", StringComparison.Ordinal);
    }

    [Test]
    public async Task EnsureSdkVersionMatch_WithoutBuildvanaSdkEntry_Fails()
    {
        using var home = new TempHome();
        home.WriteFile("global.json", """{ "msbuild-sdks": { "Microsoft.Build.NoTargets": "3.7.134" } }""");
        var service = CreateService(home, "2.1.41-preview");

        await Assert.That(service.EnsureSdkVersionMatch)
            .Throws<BuildFailedException>()
            .WithMessageContaining("Buildvana.Sdk", StringComparison.Ordinal);
    }

    [Test]
    public async Task EnsureSdkVersionMatch_WithUnparseableSdkVersion_Fails()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "not-a-version");
        var service = CreateService(home, "2.1.41-preview");

        await Assert.That(service.EnsureSdkVersionMatch)
            .Throws<BuildFailedException>()
            .WithMessageContaining("not-a-version", StringComparison.Ordinal);
    }

    // No file changes, but the .NET CLI still runs. A local bv at the target version proves neither that the
    // version is obtainable nor that it is downloaded. The tool update step proves both.
    [Test]
    [Arguments("2.1.41-preview", "2.1.41-preview")]
    [Arguments("2.1.41-preview+g0123abc", "2.1.41-preview")]
    [Arguments("2.1.41-preview", "2.1.41-preview+g0123abc")]
    public async Task UpdateRepository_WhenEverythingCurrent_RunsToolUpdateButChangesNoFile(
        string ownVersion,
        string version)
    {
        using var home = new TempHome();
        WriteGlobalJson(home, version);
        WriteToolManifest(home, version);
        var before = home.ReadFile("global.json");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, ownVersion, runner);

        var report = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(home.ReadFile("global.json")).IsEqualTo(before);
        await Assert.That(runner.Runs.Count).IsEqualTo(1);
        await Assert.That(runner.Runs[0].Args).IsEquivalentTo(
            ["tool", "update", "bv", "--version", "2.1.41-preview", "--tool-manifest", "dotnet-tools.json"],
            CollectionOrdering.Matching);
        await Assert.That(report.ToolManifestLine).Contains("tool manifest, unchanged");
        await Assert.That(report.GlobalJsonLine).Contains("global.json, unchanged");
        await Assert.That(report.ConfigFileLine).IsNull();
    }

    // In a half-updated repository, the tool manifest may hold the --to version while other files do not. The
    // .NET CLI must still check that the version exists, before the update writes those files.
    [Test]
    public async Task UpdateRepository_WithToVersionMatchingTheManifest_StillRunsToolUpdate()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.43-preview");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.43-preview", runner);

        var report = await UpdateInPlaceAsync(service, To("2.1.43-preview")).ConfigureAwait(false);

        await Assert.That(runner.Runs.Count).IsEqualTo(1);
        await Assert.That(runner.Runs[0].Args).IsEquivalentTo(
            ["tool", "update", "bv", "--version", "2.1.43-preview", "--tool-manifest", "dotnet-tools.json"],
            CollectionOrdering.Matching);
        await Assert.That(report.ToolManifestLine).IsEqualTo("bv: 2.1.43-preview (tool manifest, unchanged)");
        await Assert.That(report.GlobalJsonLine).IsEqualTo("Buildvana.Sdk: 2.1.41-preview -> 2.1.43-preview (global.json)");
    }

    [Test]
    public async Task UpdateRepository_WithOlderManifestEntry_RunsDotnetToolUpdate()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.40-preview");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner);

        var report = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(runner.Runs.Count).IsEqualTo(1);
        var (executable, args, workingDirectory, outputEncoding) = runner.Runs[0];
        await Assert.That(executable).IsNotNull();
        await Assert.That(args).IsEquivalentTo(
            ["tool", "update", "bv", "--version", "2.1.41-preview", "--tool-manifest", "dotnet-tools.json"],
            CollectionOrdering.Matching);
        await Assert.That(workingDirectory).IsEqualTo(home.RootPath);
        await Assert.That(outputEncoding).IsNull();
        await Assert.That(report.ToolManifestLine).IsEqualTo("bv: 2.1.40-preview -> 2.1.41-preview (tool manifest)");
    }

    // Without a tool manifest, the update creates one in the home directory before the install.
    // `dotnet tool install` alone picks the directory by its own markers, and may pick a parent directory.
    [Test]
    public async Task UpdateRepository_WithoutManifest_CreatesItThenRunsDotnetToolInstall()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        var manifestPath = Path.Combine(home.RootPath, "dotnet-tools.json");
        var runner = new FakeProcessRunner {
            OnRun = (executable, args) => {
                if (args is ["new", "tool-manifest"])
                {
                    File.WriteAllText(manifestPath, """{ "version": 1, "isRoot": true, "tools": { } }""");
                }

                return new ProcessResult(CommandLineFormatter.Format(executable, args), 0, string.Empty, string.Empty, TimeSpan.Zero);
            },
        };
        var service = CreateService(home, "2.1.41-preview", runner);

        var report = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(runner.Runs.Count).IsEqualTo(2);
        await Assert.That(runner.Runs[0].Args).IsEquivalentTo(["new", "tool-manifest"], CollectionOrdering.Matching);
        await Assert.That(runner.Runs[0].WorkingDirectory).IsEqualTo(home.RootPath);
        await Assert.That(runner.Runs[1].Args).IsEquivalentTo(
            ["tool", "install", "bv", "--version", "2.1.41-preview", "--tool-manifest", "dotnet-tools.json"],
            CollectionOrdering.Matching);
        await Assert.That(report.ToolManifestLine).IsEqualTo("bv: 2.1.41-preview (tool manifest, added)");
    }

    [Test]
    [MatrixDataSource]
    public async Task UpdateRepository_KeepsTheLineEndingsAndTheFinalNewlineOfTheToolManifest(
        [Matrix("\n", "\r\n")] string newLine,
        [Matrix(true, false)] bool hasFinalNewline,
        [Matrix("\n", "\r\n")] string platformNewLine)
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteRawToolManifest(home, ManifestText("2.1.40-preview"));
        var runner = new FakeProcessRunner { OnRun = new DotNetToolSimulator(home, platformNewLine).Run };
        var service = CreateService(home, "2.1.41-preview", runner);

        _ = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(home.ReadFile("dotnet-tools.json")).IsEqualTo(ManifestText("2.1.41-preview"));

        string ManifestText(string version)
        {
            var text = $$"""
                {
                  "tools": { "bv": { "version": "{{version}}" } }
                }
                """;
            return text.ReplaceLineEndings(newLine) + (hasFinalNewline ? newLine : string.Empty);
        }
    }

    // The last case is an install that fails after the template has created the tool manifest.
    [Test]
    [Arguments("\n", false)]
    [Arguments("\r\n", false)]
    [Arguments("\r\n", true)]
    public async Task UpdateRepository_WithoutManifest_CreatesItWithLfAndAFinalNewline(string platformNewLine, bool installFails)
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        var simulator = new DotNetToolSimulator(home, platformNewLine) { FailingId = installFails ? "bv" : null };
        var service = CreateService(home, "2.1.41-preview", new FakeProcessRunner { OnRun = simulator.Run });

        if (installFails)
        {
            await Assert.That(UpdateAsync).Throws<BuildFailedException>();
        }
        else
        {
            await UpdateAsync().ConfigureAwait(false);
        }

        var text = home.ReadFile("dotnet-tools.json");
        await Assert.That(text).DoesNotContain("\r");
        await Assert.That(text).EndsWith("}\n");

        async Task UpdateAsync() => _ = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);
    }

    // A template may write the tool manifest elsewhere. The install would then fail on the --tool-manifest
    // path, and leave a file that bv rejects. The check after the template runs fails first, with one message.
    [Test]
    public async Task UpdateRepository_WhenTemplateCreatesNoManifest_FailsBeforeChangingAnything()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40-preview");
        var before = home.ReadFile("global.json");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner);

        await Assert
            .That(async () => _ = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false))
            .Throws<BuildFailedException>()
            .WithMessageContaining("'dotnet new tool-manifest' did not create dotnet-tools.json", StringComparison.Ordinal);
        await Assert.That(runner.Runs.Count).IsEqualTo(1);
        await Assert.That(home.ReadFile("global.json")).IsEqualTo(before);
    }

    [Test]
    public async Task UpdateRepository_WithManifestButNoEntry_RunsDotnetToolInstall()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteRawToolManifest(home, """{ "version": 1, "isRoot": true, "tools": { } }""");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner);

        var report = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(runner.Runs.Count).IsEqualTo(1);
        await Assert.That(runner.Runs[0].Args).IsEquivalentTo(
            ["tool", "install", "bv", "--version", "2.1.41-preview", "--tool-manifest", "dotnet-tools.json"],
            CollectionOrdering.Matching);
        await Assert.That(report.ToolManifestLine).IsEqualTo("bv: 2.1.41-preview (tool manifest, added)");
    }

    // The .NET CLI matches the keys of a tool manifest without regard to case. A bv entry in another case is
    // therefore an existing entry, and the update goes through `dotnet tool update`.
    [Test]
    public async Task UpdateRepository_WithDifferentlyCasedManifestKey_RunsDotnetToolUpdate()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        const string manifest
            = """{ "version": 1, "isRoot": true, "tools": { "BV": { "version": "2.1.40-preview", "commands": [ "bv" ] } } }""";
        WriteRawToolManifest(home, manifest);
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner);

        var report = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(runner.Runs.Count).IsEqualTo(1);
        await Assert.That(runner.Runs[0].Args).IsEquivalentTo(
            ["tool", "update", "bv", "--version", "2.1.41-preview", "--tool-manifest", "dotnet-tools.json"],
            CollectionOrdering.Matching);
        await Assert.That(report.ToolManifestLine).IsEqualTo("bv: 2.1.40-preview -> 2.1.41-preview (tool manifest)");
    }

    [Test]
    [Arguments("2.1.40-preview")]
    [Arguments("not-a-version")]
    public async Task UpdateRepository_WithOlderOrInvalidSdkVersion_RewritesItInPlace(string sdkVersion)
    {
        using var home = new TempHome();
        WriteGlobalJson(home, sdkVersion);
        WriteToolManifest(home, "2.1.41-preview");
        var service = CreateService(home, "2.1.41-preview");

        var report = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(home.ReadFile("global.json")).IsEqualTo(GlobalJsonText("2.1.41-preview"));
        await Assert.That(report.GlobalJsonLine).IsEqualTo($"Buildvana.Sdk: {sdkVersion} -> 2.1.41-preview (global.json)");
    }

    [Test]
    public async Task UpdateRepository_WithoutBuildvanaSdkEntry_AddsIt()
    {
        using var home = new TempHome();
        const string content = """
            {
              "msbuild-sdks": {
                "Microsoft.Build.NoTargets": "3.7.134"
              }
            }

            """;
        home.WriteFile("global.json", content);
        WriteToolManifest(home, "2.1.41-preview");
        var service = CreateService(home, "2.1.41-preview");

        var report = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(home.ReadFile("global.json")).IsEqualTo(
            """
            {
              "msbuild-sdks": {
                "Buildvana.Sdk": "2.1.41-preview",
                "Microsoft.Build.NoTargets": "3.7.134"
              }
            }

            """);
        await Assert.That(report.GlobalJsonLine).IsEqualTo("Buildvana.Sdk: 2.1.41-preview (global.json, added)");
    }

    [Test]
    public async Task UpdateRepository_WithoutSdksSection_AddsSection()
    {
        using var home = new TempHome();
        const string content = """
            {
              "sdk": {
                "version": "10.0.302"
              }
            }

            """;
        home.WriteFile("global.json", content);
        WriteToolManifest(home, "2.1.41-preview");
        var service = CreateService(home, "2.1.41-preview");

        _ = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(home.ReadFile("global.json")).IsEqualTo(
            """
            {
              "msbuild-sdks": {
                "Buildvana.Sdk": "2.1.41-preview"
              },
              "sdk": {
                "version": "10.0.302"
              }
            }

            """);
    }

    [Test]
    public async Task UpdateRepository_WithoutGlobalJson_CreatesIt()
    {
        using var home = new TempHome();
        WriteToolManifest(home, "2.1.41-preview");
        var service = CreateService(home, "2.1.41-preview");

        _ = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(home.ReadFile("global.json"))
            .IsEqualTo("{\n  \"msbuild-sdks\": {\n    \"Buildvana.Sdk\": \"2.1.41-preview\"\n  }\n}\n");
    }

    // File.Exists returns false for a directory named global.json, so the update creates a new file. A write
    // to a directory fails with UnauthorizedAccessException on every platform.
    [Test]
    public async Task UpdateRepository_WithDeniedGlobalJsonWrite_Fails()
    {
        using var home = new TempHome();
        _ = Directory.CreateDirectory(Path.Combine(home.RootPath, "global.json"));
        WriteToolManifest(home, "2.1.41-preview");
        var service = CreateService(home, "2.1.41-preview");

        var exception = await Assert
            .That(async () => _ = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");

        await Assert.That(exception.Message).Contains("Could not write to");
        await Assert.That(exception.InnerException).IsTypeOf<UnauthorizedAccessException>();
    }

    [Test]
    [Arguments("2.1.42-preview", "2.1.41-preview", "tool manifest")]
    [Arguments("2.1.41-preview", "2.1.42-preview", "global.json")]
    [Arguments("2.1.42-preview", "2.1.42-preview", "tool manifest")]
    public async Task UpdateRepository_WithNewerBuildvanaVersion_FailsWithoutForce(
        string bvVersion,
        string sdkVersion,
        string offender)
    {
        using var home = new TempHome();
        WriteGlobalJson(home, sdkVersion);
        WriteToolManifest(home, bvVersion);
        var before = home.ReadFile("global.json");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner);

        var exception = await Assert
            .That(async () => _ = await UpdateInPlaceAsync(service, To("2.1.41-preview")).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");

        await Assert.That(exception.Message).Contains("downgrade");
        await Assert.That(exception.Message).Contains("dotnet bv self-update --to <version>");
        await Assert.That(exception.Message).Contains("--force");
        await Assert.That(exception.Message).Contains(offender);
        await Assert.That(runner.Runs.Count).IsEqualTo(0);
        await Assert.That(home.ReadFile("global.json")).IsEqualTo(before);
    }

    // The default target is at or above the version of the local bv, so only another Buildvana version can be
    // newer than it. The message then opens with where the target came from.
    [Test]
    public async Task UpdateRepository_ByDefault_WithNewerSdkVersion_FailsWithoutForce()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.42-preview");
        WriteToolManifest(home, "2.1.41-preview");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner);

        var exception = await Assert
            .That(async () => _ = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");

        await Assert.That(exception.Message).StartsWith("The latest bv on the package sources is 2.1.41-preview, but ");
        await Assert.That(exception.Message).Contains("global.json has Buildvana.Sdk 2.1.42-preview");
        await Assert.That(runner.Runs.Count).IsEqualTo(0);
    }

    // Three or more newer Buildvana versions are listed with commas and a final "and", so the message stays
    // readable however many of them a repository states.
    [Test]
    public async Task UpdateRepository_WithThreeNewerBuildvanaVersions_ListsThemReadably()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.42-preview");
        WriteToolManifest(home, "2.1.42-preview");
        const string project = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Buildvana.Runtime" Version="2.1.42-preview" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("Directory.Packages.props", project);
        var service = CreateService(home, "2.1.41-preview");

        await Assert
            .That(async () => _ = await UpdateInPlaceAsync(service, To("2.1.41-preview")).ConfigureAwait(false))
            .Throws<BuildFailedException>()
            .WithMessageContaining(
                "the tool manifest has bv 2.1.42-preview, global.json has Buildvana.Sdk 2.1.42-preview, "
                + "and Directory.Packages.props has Buildvana.Runtime 2.1.42-preview",
                StringComparison.Ordinal);
    }

    [Test]
    public async Task UpdateRepository_WithNewerBuildvanaVersionInAGroupFileWithAnotherExtension_FailsWithoutForce()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.41-preview");
        const string versions = """
            <Project>
              <ItemGroup>
                <ToolVersion Include="Buildvana.Runtime" Version="2.1.42-preview" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("Versions.xml", versions);
        var json = new BuildvanaJsonConfig {
            Dependencies = new() {
                AdditionalPackages = [new() { Caption = "Tool versions", Files = "Versions.xml", Items = "ToolVersion" }],
            },
        };
        var service = CreateService(home, "2.1.41-preview", config: BuildvanaConfigFactory.Create(json, null));

        await Assert
            .That(async () => _ = await UpdateInPlaceAsync(service, To("2.1.41-preview")).ConfigureAwait(false))
            .Throws<BuildFailedException>()
            .WithMessageContaining("Versions.xml has Buildvana.Runtime 2.1.42-preview", StringComparison.Ordinal);
        await Assert.That(home.ReadFile("Versions.xml")).IsEqualTo(versions);
    }

    [Test]
    public async Task UpdateRepository_WithNewerBuildvanaVersions_AndForce_Downgrades()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.42-preview");
        WriteToolManifest(home, "2.1.42-preview");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner);

        var report = await UpdateInPlaceAsync(service, To("2.1.41-preview", force: true)).ConfigureAwait(false);

        await Assert.That(runner.Runs.Count).IsEqualTo(1);
        var args = runner.Runs[0].Args;
        await Assert.That(args).IsEquivalentTo(
            ["tool", "update", "bv", "--version", "2.1.41-preview", "--allow-downgrade", "--tool-manifest", "dotnet-tools.json"],
            CollectionOrdering.Matching);
        await Assert.That(home.ReadFile("global.json")).IsEqualTo(GlobalJsonText("2.1.41-preview"));
        await Assert.That(report.ToolManifestLine).IsEqualTo("bv: 2.1.42-preview -> 2.1.41-preview (tool manifest)");
    }

    // --allow-downgrade follows the direction of the move in the tool manifest, and not --force. A forced update
    // from an older local bv is an upgrade of the tool manifest, so the downgrade guard of the .NET CLI must
    // stay on.
    [Test]
    public async Task UpdateRepository_WithForce_AndOlderManifestEntry_UpdatesWithoutAllowDowngrade()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.42-preview");
        WriteToolManifest(home, "2.1.40-preview");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner);

        var report = await UpdateInPlaceAsync(service, new SelfUpdateRequest { Force = true }).ConfigureAwait(false);

        await Assert.That(runner.Runs.Count).IsEqualTo(1);
        await Assert.That(runner.Runs[0].Args).IsEquivalentTo(
            ["tool", "update", "bv", "--version", "2.1.41-preview", "--tool-manifest", "dotnet-tools.json"],
            CollectionOrdering.Matching);
        await Assert.That(report.ToolManifestLine).IsEqualTo("bv: 2.1.40-preview -> 2.1.41-preview (tool manifest)");
    }

    [Test]
    public async Task UpdateRepository_WithToVersion_WritesThatVersionEverywhere()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.41-preview");
        home.WriteFile("buildvana.jsonc", SchemaConfigText("2.1.41-preview"));
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.43-preview", runner);

        var report = await UpdateInPlaceAsync(service, To("2.1.43-preview")).ConfigureAwait(false);

        await Assert.That(runner.Runs.Count).IsEqualTo(1);
        await Assert.That(runner.Runs[0].Args).IsEquivalentTo(
            ["tool", "update", "bv", "--version", "2.1.43-preview", "--tool-manifest", "dotnet-tools.json"],
            CollectionOrdering.Matching);
        await Assert.That(home.ReadFile("global.json")).IsEqualTo(GlobalJsonText("2.1.43-preview"));
        await Assert.That(home.ReadFile("buildvana.jsonc")).IsEqualTo(SchemaConfigText("2.1.43-preview"));
        await Assert.That(report.ToolManifestLine).IsEqualTo("bv: 2.1.41-preview -> 2.1.43-preview (tool manifest)");
        await Assert.That(report.GlobalJsonLine).IsEqualTo("Buildvana.Sdk: 2.1.41-preview -> 2.1.43-preview (global.json)");
    }

    // The downgrade guard compares the Buildvana versions to the target version, not to the running bv. When
    // --to set the target, the message must say which version was asked for.
    [Test]
    public async Task UpdateRepository_WithOlderToVersion_FailsWithoutForce_NamingTheToVersion()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.41-preview");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner);

        var exception = await Assert
            .That(async () => _ = await UpdateInPlaceAsync(service, To("2.1.40-preview")).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");

        await Assert.That(exception.Message).Contains("--to");
        await Assert.That(exception.Message).Contains("2.1.40-preview");
        await Assert.That(exception.Message).Contains("downgrade");
        await Assert.That(runner.Runs.Count).IsEqualTo(0);
    }

    [Test]
    public async Task UpdateRepository_WithOlderToVersion_AndForce_Downgrades()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.41-preview");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.40-preview", runner);

        var report = await UpdateInPlaceAsync(service, To("2.1.40-preview", force: true)).ConfigureAwait(false);

        await Assert.That(runner.Runs.Count).IsEqualTo(1);
        await Assert.That(runner.Runs[0].Args).IsEquivalentTo(
            ["tool", "update", "bv", "--version", "2.1.40-preview", "--allow-downgrade", "--tool-manifest", "dotnet-tools.json"],
            CollectionOrdering.Matching);
        await Assert.That(home.ReadFile("global.json")).IsEqualTo(GlobalJsonText("2.1.40-preview"));
        await Assert.That(report.ToolManifestLine).IsEqualTo("bv: 2.1.41-preview -> 2.1.40-preview (tool manifest)");
    }

    // Without an option naming the target, the sources decide. The version of the local bv is the reference
    // version, and the version of the running bv plays no part. When the target is not the version of the
    // running bv, the run writes it to the tool manifest, and then hands off. The other files stay for the
    // target version to update.
    [Test]
    public async Task UpdateRepository_ByDefault_MovesTheManifestToTheLatestListedVersion_AndHandsOff()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40-preview");
        WriteToolManifest(home, "2.1.40-preview");
        var runner = new FakeProcessRunner();
        var versionSource = new FakePackageVersionSource().Knows("bv", ["2.1.40-preview", "2.1.41-preview", "2.1.45-preview"]);
        var service = CreateService(home, "2.1.41-preview", runner, versionSource: versionSource);

        var result = await service.UpdateRepositoryAsync(SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(versionSource.Asked).IsEquivalentTo(["bv"]);
        await Assert.That(runner.Runs.Count).IsEqualTo(1);
        await Assert.That(runner.Runs[0].Args).IsEquivalentTo(
            ["tool", "update", "bv", "--version", "2.1.45-preview", "--tool-manifest", "dotnet-tools.json"],
            CollectionOrdering.Matching);
        await Assert.That(runner.InheritedStdioRuns.Count).IsEqualTo(1);
        var handoff = runner.InheritedStdioRuns[0];
        await Assert.That(handoff.Args).IsEquivalentTo(
            ["tool", "run", "bv", "--", "--nologo", "self-update", "--to", "2.1.45-preview"],
            CollectionOrdering.Matching);
        await Assert.That(handoff.Environment).IsNotNull();
        await Assert.That(handoff.Environment?["BV_SELF_UPDATE_FROM"]).IsEqualTo("2.1.40-preview");
        await Assert.That(handoff.WorkingDirectory).IsEqualTo(home.RootPath);
        await Assert.That(home.ReadFile("global.json")).IsEqualTo(GlobalJsonText("2.1.40-preview"));
        await Assert.That(result.Report).IsNull();
        await Assert.That(result.ExitCode).IsEqualTo(0);
    }

    // The handed-off run gets this run's global options, --nologo once, and --force when this run had it.
    [Test]
    public async Task UpdateRepository_WhenHandingOff_ForwardsGlobalOptionsAndForce()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.46-preview");
        WriteToolManifest(home, "2.1.40-preview");
        var runner = new FakeProcessRunner();
        var versionSource = new FakePackageVersionSource().Knows("bv", ["2.1.45-preview"]);
        string[] globalOptions = ["--verbosity", "detailed", "--nologo"];
        var service = CreateService(home, "2.1.41-preview", runner, versionSource: versionSource, globalOptions: globalOptions);

        _ = await service.UpdateRepositoryAsync(new SelfUpdateRequest { Force = true }).ConfigureAwait(false);

        await Assert.That(runner.InheritedStdioRuns[0].Args).IsEquivalentTo(
            ["tool", "run", "bv", "--", "--verbosity", "detailed", "--nologo", "self-update", "--to", "2.1.45-preview", "--force"],
            CollectionOrdering.Matching);
    }

    [Test]
    public async Task UpdateRepository_WhenHandingOff_ReturnsTheExitCodeOfTheHandedOffRun()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40-preview");
        WriteToolManifest(home, "2.1.40-preview");
        var runner = new FakeProcessRunner { OnRunWithInheritedStdio = static (_, _) => 3 };
        var versionSource = new FakePackageVersionSource().Knows("bv", ["2.1.45-preview"]);
        var service = CreateService(home, "2.1.41-preview", runner, versionSource: versionSource);

        var result = await service.UpdateRepositoryAsync(SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(result.ExitCode).IsEqualTo(3);
        await Assert.That(result.Report).IsNull();
    }

    // Without a bv entry, the update installs bv in the tool manifest. The handed-off run learns that from an
    // empty BV_SELF_UPDATE_FROM.
    [Test]
    public async Task UpdateRepository_WhenHandingOff_WithoutManifestEntry_PassesAnEmptyFrom()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40-preview");
        WriteRawToolManifest(home, """{ "version": 1, "isRoot": true, "tools": { } }""");
        var runner = new FakeProcessRunner();
        var versionSource = new FakePackageVersionSource().Knows("bv", ["2.1.45-preview"]);
        var service = CreateService(home, "2.1.41-preview", runner, versionSource: versionSource);

        _ = await service.UpdateRepositoryAsync(SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(runner.Runs[0].Args).IsEquivalentTo(
            ["tool", "install", "bv", "--version", "2.1.45-preview", "--tool-manifest", "dotnet-tools.json"],
            CollectionOrdering.Matching);
        await Assert.That(runner.InheritedStdioRuns[0].Environment?["BV_SELF_UPDATE_FROM"]).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task UpdateRepository_WhenHandingOff_ReportsTheVersionThatTakesOver()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40-preview");
        WriteToolManifest(home, "2.1.40-preview");
        var reporter = new CaptureReporter();
        var versionSource = new FakePackageVersionSource().Knows("bv", ["2.1.45-preview"]);
        var service = CreateService(home, "2.1.41-preview", reporter: reporter, versionSource: versionSource);

        _ = await service.UpdateRepositoryAsync(SelfUpdateRequest.Default).ConfigureAwait(false);

        var notices = MessagesOf(reporter, MessageLevel.Notice);
        await Assert.That(notices.Count).IsEqualTo(1);
        await Assert.That(notices[0]).Contains("Handing off to bv 2.1.45-preview");
    }

    // The handed-off run finds the tool manifest at its own version already. Its line for the tool manifest
    // reports the move that the other bv made, from the version in BV_SELF_UPDATE_FROM.
    [Test]
    [Arguments("2.1.40-preview", "bv: 2.1.40-preview -> 2.1.41-preview (tool manifest)")]
    [Arguments("", "bv: 2.1.41-preview (tool manifest, added)")]
    [Arguments("2.1.41-preview", "bv: 2.1.41-preview (tool manifest, unchanged)")]
    [Arguments("not-a-version", "bv: 2.1.41-preview (tool manifest, unchanged)")]
    public async Task UpdateRepository_WhenHandedOff_ReportsTheManifestMoveOfTheHandingOffRun(
        string from,
        string expectedLine)
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40-preview");
        WriteToolManifest(home, "2.1.41-preview");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner, handedOffFrom: from);

        var report = await UpdateInPlaceAsync(service, To("2.1.41-preview")).ConfigureAwait(false);

        await Assert.That(report.ToolManifestLine).IsEqualTo(expectedLine);
        await Assert.That(runner.InheritedStdioRuns.Count).IsEqualTo(0);
    }

    // The sources list a newer version, and a default run would hand off to it. A repair stays on the version
    // of the local bv, which is the running bv, and moves the other Buildvana versions to it.
    [Test]
    public async Task UpdateRepository_WithRepair_MovesToTheBvVersionOfTheManifest_AndAsksNoSource()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40-preview");
        WriteToolManifest(home, "2.1.41-preview");
        var runner = new FakeProcessRunner();
        var versionSource = new FakePackageVersionSource().Knows("bv", ["2.1.45-preview"]);
        var service = CreateService(home, "2.1.41-preview", runner, versionSource: versionSource);

        var report = await UpdateInPlaceAsync(service, new SelfUpdateRequest { Repair = true }).ConfigureAwait(false);

        await Assert.That(versionSource.Asked.Count).IsEqualTo(0);
        await Assert.That(runner.Runs[0].Args).IsEquivalentTo(
            ["tool", "update", "bv", "--version", "2.1.41-preview", "--tool-manifest", "dotnet-tools.json"],
            CollectionOrdering.Matching);
        await Assert.That(runner.InheritedStdioRuns.Count).IsEqualTo(0);
        await Assert.That(report.ToolManifestLine).IsEqualTo("bv: 2.1.41-preview (tool manifest, unchanged)");
        await Assert.That(report.GlobalJsonLine).IsEqualTo("Buildvana.Sdk: 2.1.40-preview -> 2.1.41-preview (global.json)");
    }

    [Test]
    public async Task UpdateRepository_WithRepair_AndNoManifestEntry_FailsBeforeChangingAnything()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40-preview");
        WriteRawToolManifest(home, """{ "version": 1, "isRoot": true, "tools": { } }""");
        var before = home.ReadFile("global.json");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner);

        await Assert
            .That(async () => _ = await UpdateInPlaceAsync(service, new SelfUpdateRequest { Repair = true }).ConfigureAwait(false))
            .Throws<BuildFailedException>()
            .WithMessageContaining("--repair", StringComparison.Ordinal);
        await Assert.That(runner.Runs.Count).IsEqualTo(0);
        await Assert.That(home.ReadFile("global.json")).IsEqualTo(before);
    }

    // One line per Buildvana version that the run found, the one it left alone included. The report is how the
    // user checks that the run found every Buildvana version.
    [Test]
    public async Task UpdateRepository_UpdatesBuildvanaVersions()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40-preview");
        WriteToolManifest(home, "2.1.40-preview");
        const string project = """
            <Project>
              <ItemGroup>
                <PackageReference Include="Buildvana.Runtime" Version="2.1.40-preview" />
                <PackageVersion Include="Buildvana.Sdk" Version="$(BuildvanaVersion)" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("App.csproj", project);
        const string hook = """
            #:package Buildvana.Runtime@2.1.40-preview

            Console.WriteLine();
            """;
        var hookPath = Path.Combine(".buildvana", "hooks", "hook.cs");
        _ = Directory.CreateDirectory(Path.Combine(home.RootPath, ".buildvana", "hooks"));
        home.WriteFile(hookPath, hook);
        var service = CreateService(home, "2.1.41-preview");

        var report = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(home.ReadFile("App.csproj"))
            .IsEqualTo(project.Replace("2.1.40-preview", "2.1.41-preview", StringComparison.Ordinal));
        await Assert.That(home.ReadFile(hookPath))
            .IsEqualTo(hook.Replace("2.1.40-preview", "2.1.41-preview", StringComparison.Ordinal));
        await Assert.That(report.OtherFileLines).IsEquivalentTo([
            "Buildvana.Runtime: 2.1.40-preview -> 2.1.41-preview (.buildvana/hooks/hook.cs)",
            "Buildvana.Runtime: 2.1.40-preview -> 2.1.41-preview (App.csproj)",
            "Buildvana.Sdk: $(BuildvanaVersion) (App.csproj, left alone)",
        ]);
    }

    [Test]
    public async Task UpdateRepository_WithNewerBuildvanaVersion_FailsWithoutForce()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.41-preview");
        const string project = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Buildvana.Runtime" Version="2.1.42-preview" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("Directory.Packages.props", project);
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner);

        var exception = await Assert
            .That(async () => _ = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");

        await Assert.That(exception.Message).Contains("Directory.Packages.props has Buildvana.Runtime 2.1.42-preview");
        await Assert.That(exception.Message).Contains("downgrade");
        await Assert.That(runner.Runs.Count).IsEqualTo(0);
        await Assert.That(home.ReadFile("Directory.Packages.props")).IsEqualTo(project);
    }

    // No `dotnet tool` command can replace an entry whose version the .NET CLI cannot parse. The update fails
    // before it changes any file, with a message that names the file.
    [Test]
    [Arguments(
        """{ "version": 1, "isRoot": true, "tools": { "bv": { "version": "not-a-version", "commands": [ "bv" ] } } }""",
        "not-a-version")]
    [Arguments(
        """{ "version": 1, "isRoot": true, "tools": { "bv": { "commands": [ "bv" ] } } }""",
        "has no version")]
    public async Task UpdateRepository_WithUnusableManifestEntry_FailsBeforeChangingAnything(
        string manifestContent,
        string expectedDetail)
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40-preview");
        WriteRawToolManifest(home, manifestContent);
        var before = home.ReadFile("global.json");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner);

        var exception = await Assert
            .That(async () => _ = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");

        await Assert.That(exception.Message).Contains(expectedDetail);
        await Assert.That(exception.Message).Contains("dotnet-tools.json");
        await Assert.That(runner.Runs.Count).IsEqualTo(0);
        await Assert.That(home.ReadFile("global.json")).IsEqualTo(before);
    }

    // The .NET SDK before version 10 created the tool manifest under .config. The .NET CLI would still write
    // the bv entry there, so the update fails before the .NET CLI runs, and names the move.
    [Test]
    public async Task UpdateRepository_WithManifestUnderDotConfig_FailsBeforeChangingAnything()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.40-preview");
        home.WriteFile(".config/dotnet-tools.json", """{ "version": 1, "isRoot": true, "tools": { } }""");
        var before = home.ReadFile("global.json");
        var runner = new FakeProcessRunner();
        var service = CreateService(home, "2.1.41-preview", runner);

        await Assert
            .That(async () => _ = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false))
            .Throws<BuildFailedException>()
            .WithMessageContaining("git mv .config/dotnet-tools.json dotnet-tools.json", StringComparison.Ordinal);
        await Assert.That(runner.Runs.Count).IsEqualTo(0);
        await Assert.That(home.ReadFile("global.json")).IsEqualTo(before);
    }

    [Test]
    public async Task UpdateRepository_WhenToolUpdateFails_Propagates()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.40-preview");
        var runner = new FakeProcessRunner {
            OnRun = static (executable, args) => new ProcessResult(
                CommandLineFormatter.Format(executable, args),
                1,
                string.Empty,
                "simulated failure",
                TimeSpan.Zero),
        };
        var service = CreateService(home, "2.1.41-preview", runner);

        await Assert
            .That(async () => _ = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false))
            .Throws<BuildFailedException>();
    }

    [Test]
    public async Task UpdateRepository_WithRecognizedSchemaReference_RewritesVersionSegment()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.41-preview");
        home.WriteFile("buildvana.jsonc", SchemaConfigText("2.1.40-preview"));
        var service = CreateService(home, "2.1.41-preview");

        var report = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(home.ReadFile("buildvana.jsonc")).IsEqualTo(SchemaConfigText("2.1.41-preview"));
        await Assert.That(report.ConfigFileLine).IsEqualTo("buildvana.jsonc: schema reference updated");
    }

    // The rewrite keeps every byte outside the version segment. A parse and a save would lose the comments of
    // the file, so the file holds two.
    [Test]
    public async Task UpdateRepository_WithSchemaReference_PreservesCommentsAndFormatting()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.41-preview");
        const string content = """
            // This comment must survive the update.
            {
              /* so must this one */
              "$schema": "https://raw.githubusercontent.com/Tenacom/Buildvana/2.1.40-preview/schemas/buildvana.schema.json"
            }

            """;
        home.WriteFile("buildvana.jsonc", content);
        var service = CreateService(home, "2.1.41-preview");

        _ = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(home.ReadFile("buildvana.jsonc"))
            .IsEqualTo(content.Replace("2.1.40-preview", "2.1.41-preview", StringComparison.Ordinal));
    }

    [Test]
    public async Task UpdateRepository_WithCurrentSchemaReference_LeavesFileUntouched()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.41-preview");
        home.WriteFile("buildvana.jsonc", SchemaConfigText("2.1.41-preview"));
        var before = home.ReadFile("buildvana.jsonc");
        var service = CreateService(home, "2.1.41-preview");

        var report = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(home.ReadFile("buildvana.jsonc")).IsEqualTo(before);
        await Assert.That(report.ConfigFileLine).IsEqualTo("buildvana.jsonc: schema reference unchanged");
    }

    [Test]
    public async Task UpdateRepository_WithForeignSchemaReference_LeavesItAlone()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.41-preview");
        const string content = """
            {
              "$schema": "https://example.com/hand-rolled.schema.json"
            }

            """;
        home.WriteFile("buildvana.jsonc", content);
        var service = CreateService(home, "2.1.41-preview");

        var report = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(home.ReadFile("buildvana.jsonc")).IsEqualTo(content);
        await Assert.That(report.ConfigFileLine).IsEqualTo("buildvana.jsonc: schema reference not recognized, left unchanged");
    }

    [Test]
    public async Task UpdateRepository_WithoutSchemaReference_ReportsIt()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.41-preview");
        home.WriteFile("buildvana.jsonc", "{}\n");
        var service = CreateService(home, "2.1.41-preview");

        var report = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(report.ConfigFileLine).IsEqualTo("buildvana.jsonc: no schema reference found");
    }

    [Test]
    public async Task UpdateRepository_WithConfigInvalidUnderOwnModel_WarnsButSucceeds()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.41-preview");
        home.WriteFile("buildvana.jsonc", """{ "definitelyNotASetting": true }""" + "\n");
        var reporter = new CaptureReporter();
        var service = CreateService(home, "2.1.41-preview", reporter: reporter);

        var report = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(report.ConfigFileLine).IsEqualTo("buildvana.jsonc: no schema reference found");
        var warnings = WarningsOf(reporter);
        await Assert.That(warnings.Count).IsEqualTo(1);
        await Assert.That(warnings[0]).Contains("buildvana.jsonc");
    }

    [Test]
    public async Task UpdateRepository_WithValidConfig_DoesNotWarn()
    {
        using var home = new TempHome();
        WriteGlobalJson(home, "2.1.41-preview");
        WriteToolManifest(home, "2.1.41-preview");
        home.WriteFile("buildvana.jsonc", SchemaConfigText("2.1.41-preview"));
        var reporter = new CaptureReporter();
        var service = CreateService(home, "2.1.41-preview", reporter: reporter);

        _ = await UpdateInPlaceAsync(service, SelfUpdateRequest.Default).ConfigureAwait(false);

        await Assert.That(WarningsOf(reporter).Count).IsEqualTo(0);
    }

    // The sources list the version of the running bv and nothing else, unless a test scripts them. The default
    // target is then that version, for every local bv at or below it.
    private static SelfVersionService CreateService(
        TempHome home,
        string ownVersion,
        FakeProcessRunner? processRunner = null,
        IReporter? reporter = null,
        FakePackageVersionSource? versionSource = null,
        IReadOnlyList<string>? globalOptions = null,
        string? handedOffFrom = null,
        BuildvanaConfig? config = null)
    {
        var runner = processRunner ?? new FakeProcessRunner();
        var effectiveReporter = reporter ?? NullReporter.Instance;
        var effectiveConfig = config ?? new BuildvanaConfig();
        return new SelfVersionService(
            effectiveReporter,
            home.Provider,
            new BuildvanaJsonConfigProvider(home.Provider),
            new JsonHelper(),
            runner,
            new BuildvanaVersionUpdater(
                home.Provider,
                new Lazy<BuildvanaConfig>(() => effectiveConfig),
                effectiveReporter),
            new SelfUpdateTargetResolver(
                versionSource ?? new FakePackageVersionSource().Knows("bv", [ownVersion]),
                NuGetVersion.Parse(ownVersion)),
            new SelfUpdateHandoff(effectiveReporter, home.Provider, runner, globalOptions ?? []),
            NuGetVersion.Parse(ownVersion),
            handedOffFrom);
    }

    private static SelfUpdateRequest To(string version, bool force = false)
        => new() { To = NuGetVersion.Parse(version), Force = force };

    // Most tests exercise an update this bv performs itself, and read its report.
    private static async Task<SelfUpdateReport> UpdateInPlaceAsync(
        SelfVersionService service,
        SelfUpdateRequest request)
    {
        var result = await service.UpdateRepositoryAsync(request).ConfigureAwait(false);
        return await Assert.That(result.Report).IsNotNull();
    }

    private static List<string> WarningsOf(CaptureReporter reporter) => MessagesOf(reporter, MessageLevel.Warning);

    private static List<string> MessagesOf(CaptureReporter reporter, MessageLevel level)
        => [.. reporter.Messages.Where(m => m.Level == level).Select(static m => m.Message)];

    private static void WriteGlobalJson(TempHome home, string sdkVersion)
        => home.WriteFile("global.json", GlobalJsonText(sdkVersion));

    private static string SchemaConfigText(string version) => $$"""
        {
          "$schema": "https://raw.githubusercontent.com/Tenacom/Buildvana/{{version}}/schemas/buildvana.schema.json"
        }

        """;

    private static string GlobalJsonText(string sdkVersion) => $$"""
        {
          "sdk": {
            "version": "10.0.302"
          },
          "msbuild-sdks": {
            "Buildvana.Sdk": "{{sdkVersion}}",
            "Microsoft.Build.NoTargets": "3.7.134"
          }
        }

        """;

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
        WriteRawToolManifest(home, content);
    }

    private static void WriteRawToolManifest(TempHome home, string content)
        => home.WriteFile("dotnet-tools.json", content);
}
