// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core;
using Buildvana.Core.Configuration;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Testing;
using Buildvana.Runtime;
using Buildvana.Tool.Services.SelfUpdate;
using NuGet.Versioning;

internal sealed class BuildvanaVersionUpdaterTests
{
    [Test]
    public async Task FindVersions_FindsBuildvanaVersionsAcrossFileKinds()
    {
        using var home = new TempHome();
        const string packagesProps = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Buildvana.Runtime" Version="2.1.40-preview" />
                <PackageVersion Include="Louis" Version="10.0.46" />
                <GlobalPackageReference Include="Buildvana.Sdk" Version="2.1.40-preview" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("Directory.Packages.props", packagesProps);
        const string project = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="buildvana.runtime" Version="2.1.39-preview" />
              </ItemGroup>
            </Project>
            """;
        _ = Directory.CreateDirectory(Path.Combine(home.RootPath, "src"));
        home.WriteFile(Path.Combine("src", "Foo.csproj"), project);
        const string hook = """
            #:sdk Buildvana.Sdk@2.1.40-preview
            #:package Buildvana.Runtime@2.1.40-preview
            #:package Louis@10.0.46
            #:package Buildvana.Runtime

            Console.WriteLine();
            """;
        WriteHook(home, "hook.cs", hook);
        var updater = CreateUpdater(home);

        var versions = updater.FindVersions();

        // The walk goes depth first, and sorts the entries of each directory by ordinal. The directive without a
        // version and the packages outside the Buildvana family give no Buildvana version.
        var rendered = versions.Select(static p => $"{p.RelativePath}|{p.Id}|{p.VersionText}|{p.Version?.ToNormalizedString()}");
        await Assert.That(rendered).IsEquivalentTo([
            ".buildvana/hooks/hook.cs|Buildvana.Sdk|2.1.40-preview|2.1.40-preview",
            ".buildvana/hooks/hook.cs|Buildvana.Runtime|2.1.40-preview|2.1.40-preview",
            "Directory.Packages.props|Buildvana.Runtime|2.1.40-preview|2.1.40-preview",
            "Directory.Packages.props|Buildvana.Sdk|2.1.40-preview|2.1.40-preview",
            "src/Foo.csproj|buildvana.runtime|2.1.39-preview|2.1.39-preview",
        ]);
    }

    [Test]
    public async Task FindVersions_SkipsExcludedAndGitignoredDirectories()
    {
        using var home = new TempHome();
        const string project = """
            <Project>
              <ItemGroup>
                <PackageReference Include="Buildvana.Runtime" Version="2.1.40-preview" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("Root.csproj", project);
        home.WriteFile(".gitignore", "/ignored/\n");
        foreach (var directory in new[] { "artifacts", ".buildvana-temp", "obj", "node_modules", "ignored", Path.Combine("src", "bin") })
        {
            _ = Directory.CreateDirectory(Path.Combine(home.RootPath, directory));
            home.WriteFile(Path.Combine(directory, "Debris.csproj"), project);
        }

        var updater = CreateUpdater(home);

        var versions = updater.FindVersions();

        await Assert.That(versions.Count).IsEqualTo(1);
        await Assert.That(versions[0].RelativePath).IsEqualTo("Root.csproj");
    }

    [Test]
    [Arguments("$(BuildvanaVersion)")]
    [Arguments("[2.1.40-preview]")]
    [Arguments("2.1.*")]
    public async Task FindVersions_WithNonLiteralVersion_LeavesVersionNull(string versionText)
    {
        using var home = new TempHome();
        var project = $"""
            <Project>
              <ItemGroup>
                <PackageVersion Include="Buildvana.Runtime" Version="{versionText}" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("Directory.Packages.props", project);
        var updater = CreateUpdater(home);

        var versions = updater.FindVersions();

        await Assert.That(versions.Count).IsEqualTo(1);
        await Assert.That(versions[0].VersionText).IsEqualTo(versionText);
        await Assert.That(versions[0].Version).IsNull();
    }

    // The update replaces the text of the Buildvana version alone. The comments, the attribute order, the
    // quoting style, and the version of the other package survive byte for byte.
    [Test]
    public async Task UpdateVersions_RewritesLiteralVersions_PreservingEverythingElse()
    {
        using var home = new TempHome();
        const string before = """
            <Project>
              <!-- pinned for hooks -->
              <ItemGroup>
                <PackageReference Version="2.1.40-preview" Include="Buildvana.Runtime" />
                <PackageReference Include='Louis' Version='10.0.46' />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("App.csproj", before);
        var updater = CreateUpdater(home);
        var versions = updater.FindVersions();

        var lines = updater.UpdateVersions(versions, NuGetVersion.Parse("2.1.41-preview"));

        await Assert.That(home.ReadFile("App.csproj"))
            .IsEqualTo(before.Replace("2.1.40-preview", "2.1.41-preview", StringComparison.Ordinal));
        await Assert.That(lines).IsEquivalentTo(["Buildvana.Runtime: 2.1.40-preview -> 2.1.41-preview (App.csproj)"]);
    }

    // MSBuild does not trim a Version child element's text, so the raw value includes the surrounding
    // whitespace. The update replaces the version alone and keeps the whitespace.
    [Test]
    public async Task UpdateVersions_WithVersionChildElement_PreservesSurroundingWhitespace()
    {
        using var home = new TempHome();
        const string before = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Buildvana.Runtime">
                  <Version>
                    2.1.40-preview
                  </Version>
                </PackageVersion>
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("Directory.Packages.props", before);
        var updater = CreateUpdater(home);
        var versions = updater.FindVersions();

        var lines = updater.UpdateVersions(versions, NuGetVersion.Parse("2.1.41-preview"));

        await Assert.That(home.ReadFile("Directory.Packages.props"))
            .IsEqualTo(before.Replace("2.1.40-preview", "2.1.41-preview", StringComparison.Ordinal));
        await Assert.That(lines).IsEquivalentTo(["Buildvana.Runtime: 2.1.40-preview -> 2.1.41-preview (Directory.Packages.props)"]);
    }

    [Test]
    public async Task UpdateVersions_LeavesNonLiteralAndEqualVersionsAlone()
    {
        using var home = new TempHome();
        const string before = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Buildvana.Runtime" Version="$(BuildvanaVersion)" />
                <PackageVersion Include="Buildvana.Sdk" Version="2.1.41-preview+g0123abc" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("Directory.Packages.props", before);
        var updater = CreateUpdater(home);
        var versions = updater.FindVersions();

        var lines = updater.UpdateVersions(versions, NuGetVersion.Parse("2.1.41-preview"));

        await Assert.That(home.ReadFile("Directory.Packages.props")).IsEqualTo(before);
        await Assert.That(lines).IsEquivalentTo([
            "Buildvana.Runtime: $(BuildvanaVersion) (Directory.Packages.props, left alone)",
            "Buildvana.Sdk: 2.1.41-preview (Directory.Packages.props, unchanged)",
        ]);
    }

    // The code of the app holds a version literal. The update changes the versions of the directives alone.
    [Test]
    public async Task UpdateVersions_RewritesDirectiveVersionsOnly()
    {
        using var home = new TempHome();
        const string before = """
            #!/usr/bin/env dotnet
            #:sdk Buildvana.Sdk@2.1.40-preview
            #:package Buildvana.Runtime@2.1.40-preview
            #:package Louis@10.0.46

            Console.WriteLine("2.1.40-preview");
            """;
        WriteHook(home, "hook.cs", before);
        var updater = CreateUpdater(home);
        var versions = updater.FindVersions();

        var lines = updater.UpdateVersions(versions, NuGetVersion.Parse("2.1.41-preview"));

        const string after = """
            #!/usr/bin/env dotnet
            #:sdk Buildvana.Sdk@2.1.41-preview
            #:package Buildvana.Runtime@2.1.41-preview
            #:package Louis@10.0.46

            Console.WriteLine("2.1.40-preview");
            """;
        await Assert.That(home.ReadFile(Path.Combine(".buildvana", "hooks", "hook.cs"))).IsEqualTo(after);
        await Assert.That(lines).IsEquivalentTo([
            "Buildvana.Sdk: 2.1.40-preview -> 2.1.41-preview (.buildvana/hooks/hook.cs)",
            "Buildvana.Runtime: 2.1.40-preview -> 2.1.41-preview (.buildvana/hooks/hook.cs)",
        ]);
    }

    // The updater reads a .cs file only when the file is in the scope of the file-based apps. A file outside
    // the scope is no file-based app, whatever directives it holds.
    [Test]
    public async Task FindVersions_ReadsOnlyCSharpFilesWithinScope()
    {
        using var home = new TempHome();
        const string app = """
            #:package Buildvana.Runtime@2.1.40-preview

            Console.WriteLine();
            """;
        home.WriteFile("stray.cs", app);
        WriteHook(home, "hook.cs", app);
        var updater = CreateUpdater(home);

        var versions = updater.FindVersions();

        await Assert.That(versions.Count).IsEqualTo(1);
        await Assert.That(versions[0].RelativePath).IsEqualTo(".buildvana/hooks/hook.cs");
    }

    // A pattern of FileBasedApps adds the files it selects to the scope.
    [Test]
    public async Task FindVersions_WithConfiguredPatterns_ExtendsTheScope()
    {
        using var home = new TempHome();
        const string app = """
            #:package Buildvana.Runtime@2.1.40-preview

            Console.WriteLine();
            """;
        home.WriteFile("stray.cs", app);
        _ = Directory.CreateDirectory(Path.Combine(home.RootPath, "tools"));
        home.WriteFile(Path.Combine("tools", "tool.cs"), app);
        var updater = CreateUpdater(home, new BuildvanaConfig { FileBasedApps = ["/tools/"] });

        var versions = updater.FindVersions();

        await Assert.That(versions.Count).IsEqualTo(1);
        await Assert.That(versions[0].RelativePath).IsEqualTo("tools/tool.cs");
    }

    // BuildvanaConfigFactory puts the built-in patterns after the patterns of buildvana.jsonc. In gitignore
    // syntax, the last matching pattern wins, so a negation of the hooks directory has no effect. The test
    // builds the configuration through the factory, so that it covers the order of the patterns.
    [Test]
    public async Task FindVersions_WithConfiguredNegationOfHooksScope_StillReadsHooks()
    {
        using var home = new TempHome();
        const string app = """
            #:package Buildvana.Runtime@2.1.40-preview

            Console.WriteLine();
            """;
        WriteHook(home, "hook.cs", app);
        var json = new BuildvanaJsonConfig { FileBasedApps = ["!.buildvana/hooks/"] };
        var updater = CreateUpdater(home, BuildvanaConfigFactory.Create(json, null));

        var versions = updater.FindVersions();

        await Assert.That(versions.Count).IsEqualTo(1);
        await Assert.That(versions[0].RelativePath).IsEqualTo(".buildvana/hooks/hook.cs");
    }

    // bv self-update repairs a half-updated repository, so it must run where this bv cannot read
    // buildvana.jsonc. The updater then warns, and searches the hooks directory alone.
    [Test]
    public async Task FindVersions_WhenConfigurationUnreadable_FallsBackToHooksScopeAndWarns()
    {
        using var home = new TempHome();
        const string app = """
            #:package Buildvana.Runtime@2.1.40-preview

            Console.WriteLine();
            """;
        home.WriteFile("stray.cs", app);
        WriteHook(home, "hook.cs", app);
        var reporter = new CaptureReporter();
        var updater = new BuildvanaVersionUpdater(
            home.Provider,
            new Lazy<BuildvanaConfig>(static () => BuildFailedException.ThrowNew<BuildvanaConfig>("unreadable")),
            reporter);

        var versions = updater.FindVersions();

        await Assert.That(versions.Count).IsEqualTo(1);
        await Assert.That(versions[0].RelativePath).IsEqualTo(".buildvana/hooks/hook.cs");
        var warnings = reporter.Messages.Where(static m => m.Level == MessageLevel.Warning).ToList();
        await Assert.That(warnings.Count).IsEqualTo(1);
        await Assert.That(warnings[0].Message).Contains(".buildvana/hooks");
    }

    // A repository that keeps package versions under an item name of its own declares the name in an additional
    // package group. FindVersions and UpdateVersions both reach a Buildvana version in such an item.
    [Test]
    public async Task FindAndUpdateVersions_ReachBuildvanaVersionsUnderAConfiguredItemName()
    {
        using var home = new TempHome();
        const string before = """
            <Project>
              <ItemGroup>
                <BV_PackageVersion Include="Buildvana.Runtime" Version="2.1.40-preview" />
                <BV_PackageVersion Include="Louis" Version="10.0.46" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("PackageVersions.props", before);
        var updater = CreateUpdater(home, ConfigWithGroupItemName("BV_PackageVersion"));

        var versions = updater.FindVersions();
        var lines = updater.UpdateVersions(versions, NuGetVersion.Parse("2.1.41-preview"));

        await Assert.That(home.ReadFile("PackageVersions.props"))
            .IsEqualTo(before.Replace("2.1.40-preview", "2.1.41-preview", StringComparison.Ordinal));
        await Assert.That(lines).IsEquivalentTo(
            ["Buildvana.Runtime: 2.1.40-preview -> 2.1.41-preview (PackageVersions.props)"]);
    }

    // Without the group, the updater does not read the items with that name.
    [Test]
    public async Task FindVersions_WithoutTheGroup_DoesNotSeeAConfiguredItemName()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <BV_PackageVersion Include="Buildvana.Runtime" Version="2.1.40-preview" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("PackageVersions.props", content);

        var versions = CreateUpdater(home).FindVersions();

        await Assert.That(versions.Count).IsEqualTo(0);
    }

    // MSBuild compares item names without regard to case. A group whose item name is a built-in type therefore
    // adds nothing, and the updater reads each item once.
    [Test]
    public async Task FindVersions_WithAGroupNamingABuiltInItemType_ReportsEachVersionOnce()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Buildvana.Runtime" Version="2.1.40-preview" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("Directory.Packages.props", content);
        var updater = CreateUpdater(home, ConfigWithGroupItemName("packageversion", files: "Directory.Packages.props"));

        var versions = updater.FindVersions();

        await Assert.That(versions.Count).IsEqualTo(1);
    }

    // A file of a group is read for the item name of the group whatever its extension, and for nothing else
    // when the extension is not an MSBuild one.
    [Test]
    public async Task FindAndUpdateVersions_InAGroupFileWithAnotherExtension_ReachTheItemNameOfTheGroupOnly()
    {
        using var home = new TempHome();
        const string before = """
            <Project>
              <ItemGroup>
                <ToolVersion Include="Buildvana.Runtime" Version="2.1.40-preview" />
                <PackageVersion Include="Buildvana.Sdk" Version="2.1.40-preview" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("Versions.xml", before);
        var updater = CreateUpdater(home, ConfigWithGroupItemName("ToolVersion", "Versions.xml"));

        var versions = updater.FindVersions();
        var lines = updater.UpdateVersions(versions, NuGetVersion.Parse("2.1.41-preview"));

        const string after = """
            <Project>
              <ItemGroup>
                <ToolVersion Include="Buildvana.Runtime" Version="2.1.41-preview" />
                <PackageVersion Include="Buildvana.Sdk" Version="2.1.40-preview" />
              </ItemGroup>
            </Project>
            """;
        await Assert.That(home.ReadFile("Versions.xml")).IsEqualTo(after);
        await Assert.That(lines).IsEquivalentTo(["Buildvana.Runtime: 2.1.40-preview -> 2.1.41-preview (Versions.xml)"]);
    }

    [Test]
    public async Task FindAndUpdateVersions_OutsideTheFilesOfAGroup_LeaveTheItemNameOfTheGroupAlone()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <ToolVersion Include="Buildvana.Runtime" Version="2.1.40-preview" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("Versions.xml", content);
        home.WriteFile("Other.props", content);
        var updater = CreateUpdater(home, ConfigWithGroupItemName("ToolVersion", "Versions.xml"));

        var versions = updater.FindVersions();
        var lines = updater.UpdateVersions(versions, NuGetVersion.Parse("2.1.41-preview"));

        await Assert.That(home.ReadFile("Other.props")).IsEqualTo(content);
        await Assert.That(lines).IsEquivalentTo(["Buildvana.Runtime: 2.1.40-preview -> 2.1.41-preview (Versions.xml)"]);
    }

    [Test]
    public async Task FindVersions_InAGroupFileWithAnMSBuildExtension_ReadsTheBuiltInItemTypesToo()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <BV_PackageVersion Include="Buildvana.Runtime" Version="2.1.40-preview" />
                <PackageVersion Include="Buildvana.Sdk" Version="2.1.40-preview" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("PackageVersions.props", content);
        var updater = CreateUpdater(home, ConfigWithGroupItemName("BV_PackageVersion"));

        var versions = updater.FindVersions();

        await Assert.That(versions.Select(static v => v.Id)).IsEquivalentTo(["Buildvana.Runtime", "Buildvana.Sdk"]);
    }

    // A file that two groups name belongs to the first of them, as it does for bv dependencies.
    [Test]
    public async Task FindVersions_InAFileOfTwoGroups_ReadsTheItemNameOfTheFirstGroupOnly()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <FirstVersion Include="Buildvana.Runtime" Version="2.1.40-preview" />
                <SecondVersion Include="Buildvana.Sdk" Version="2.1.40-preview" />
              </ItemGroup>
            </Project>
            """;
        home.WriteFile("Versions.xml", content);
        var updater = CreateUpdater(
            home,
            ConfigWithGroups(
                new() { Caption = "First", Files = "Versions.xml", Items = "FirstVersion" },
                new() { Caption = "Second", Files = "*.xml", Items = "SecondVersion" }));

        var versions = updater.FindVersions();

        await Assert.That(versions.Select(static v => v.Id)).IsEquivalentTo(["Buildvana.Runtime"]);
    }

    private static BuildvanaConfig ConfigWithGroupItemName(string itemName, string files = "PackageVersions.props")
        => ConfigWithGroups(new AdditionalPackagesJsonConfig { Caption = "SDK-injected packages", Files = files, Items = itemName });

    private static BuildvanaConfig ConfigWithGroups(params IReadOnlyList<AdditionalPackagesJsonConfig> groups)
    {
        var json = new BuildvanaJsonConfig { Dependencies = new() { AdditionalPackages = groups } };
        return BuildvanaConfigFactory.Create(json, null);
    }

    private static BuildvanaVersionUpdater CreateUpdater(TempHome home, BuildvanaConfig? config = null)
        => new(
            home.Provider,
            new Lazy<BuildvanaConfig>(() => config ?? new BuildvanaConfig()),
            NullReporter.Instance);

    private static void WriteHook(TempHome home, string fileName, string content)
    {
        _ = Directory.CreateDirectory(Path.Combine(home.RootPath, ".buildvana", "hooks"));
        home.WriteFile(Path.Combine(".buildvana", "hooks", fileName), content);
    }
}
