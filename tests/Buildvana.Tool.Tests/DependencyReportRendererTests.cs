// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Runtime;
using Buildvana.Tool.Services.Dependencies;
using Spectre.Console.Testing;

internal sealed class DependencyReportRendererTests
{
    private static readonly DependencyScope[] AllScopes =
        [DependencyScope.NetSdk, DependencyScope.Sdks, DependencyScope.Tools, DependencyScope.Packages];

    [Test]
    public async Task Write_StatesEveryPinWithItsPolicy()
    {
        var inventory = new DependencyInventory {
            NetSdk = NetSdkBaseline.Create("10.0.100", allowPrerelease: false),
            Tools = [VersionDeclaration.Create(DependencyScope.Tools, "ngbv", "0.5.1", "dotnet-tools.json")],
            Packages = [VersionDeclaration.Create(DependencyScope.Packages, "Serilog", "4.0.0", "Directory.Packages.props")],
        };

        var output = Render(inventory, AllScopes);
        await Assert.That(output).Contains(".NET SDK");
        await Assert.That(output).Contains("(the .NET SDK) 10.0.100 (major)"); // the netsdk scope's default policy
        await Assert.That(output).Contains("dotnet-tools.json");
        await Assert.That(output).Contains("ngbv");
        await Assert.That(output).Contains("Directory.Packages.props");
        await Assert.That(output).Contains("Serilog 4.0.0 (minor)"); // the packages scope's default policy
    }

    [Test]
    public async Task Write_IndentsTheFileThePinAndTheNote()
    {
        var declaration = VersionDeclaration.Create(DependencyScope.Packages, "Serilog", "5.0.0-preview.1", "Directory.Packages.props");
        var lines = Lines(Render(new DependencyInventory { Packages = [declaration] }, [DependencyScope.Packages]));
        var index = Array.IndexOf(lines, "    Directory.Packages.props");
        await Assert.That(index).IsGreaterThanOrEqualTo(0);
        await Assert.That(lines[index + 1]).IsEqualTo("      = Serilog 5.0.0-preview.1 (minor)");
        await Assert.That(lines[index + 2]).IsEqualTo($"          {VersionNotes.PrereleaseNotAllowed}");
    }

    [Test]
    public async Task Write_MarksANetSdkPin()
    {
        var inventory = new DependencyInventory { NetSdk = NetSdkBaseline.Create("10.0.100", allowPrerelease: false) };
        var lines = Lines(Render(inventory, [DependencyScope.NetSdk]));
        await Assert.That(lines).Contains("      = (the .NET SDK) 10.0.100 (major)");
    }

    [Test]
    public async Task Write_NamesTheScopeInTheHeadingOfEachSection()
    {
        var lines = Lines(Render(new DependencyInventory(), AllScopes));
        await Assert.That(lines).Contains("""=== .NET SDK (scope "netsdk") ===""");
        await Assert.That(lines).Contains("""=== MSBuild project SDKs (scope "sdks") ===""");
        await Assert.That(lines).Contains("""=== .NET local tools (scope "tools") ===""");
        await Assert.That(lines).Contains("""=== NuGet packages (scope "packages") ===""");
    }

    // A scope nobody selected is not a scope with nothing in it, and the report says neither about it.
    [Test]
    public async Task Write_SaysNothingAboutAnUnselectedScope()
    {
        var inventory = new DependencyInventory { NetSdk = NetSdkBaseline.Create("10.0.100", allowPrerelease: false) };
        var output = Render(inventory, [DependencyScope.NetSdk]);
        await Assert.That(output).Contains(".NET SDK");
        await Assert.That(output).DoesNotContain("local tools");
        await Assert.That(output).DoesNotContain("NuGet packages");
    }

    [Test]
    public async Task Write_OfASelectedScopeWithNoDeclaration_SaysSo()
    {
        var output = Render(new DependencyInventory(), [DependencyScope.Tools]);
        await Assert.That(output).Contains("no version stated");
    }

    // The packages scope has group sections of its own, and says it too when it has neither a group nor a
    // pin outside one.
    [Test]
    public async Task Write_OfThePackagesScopeWithNoDeclaration_SaysSo()
    {
        var output = Render(new DependencyInventory(), [DependencyScope.Packages]);
        await Assert.That(output).Contains("no version stated");
    }

    [Test]
    public async Task Write_WithNoNetSdkBaseline_SaysSo()
    {
        var output = Render(new DependencyInventory(), [DependencyScope.NetSdk]);
        await Assert.That(output).Contains("states no .NET SDK version");
    }

    [Test]
    [Arguments("[13.0.4]", VersionManagement.BracketExactVersion, "exact version match")]
    [Arguments("[1.0,2.0)", VersionManagement.VersionRange, "version range")]
    [Arguments("1.*", VersionManagement.FloatingVersion, "floating version")]
    [Arguments("latest", VersionManagement.UnreadableVersion, "not a version")]
    [Arguments("13.0.4", VersionManagement.VersionOverride, "VersionOverride")]
    [Arguments("13.0.4", VersionManagement.IndirectVersion, "not a literal")]
    [Arguments("13.0.4", VersionManagement.UnknownOrigin, "unknown origin")]
    public async Task Write_OfAnUnmanagedVersion_StatesTheReasonInPlaceOfThePolicy(
        string versionText,
        VersionManagement management,
        string reason)
    {
        var declaration = VersionDeclaration.Create(DependencyScope.Packages, "Newtonsoft.Json", versionText, "Directory.Packages.props") with {
            Management = management,
        };

        var lines = Lines(Render(new DependencyInventory { Packages = [declaration] }, [DependencyScope.Packages]));
        var index = Array.IndexOf(lines, $"        Newtonsoft.Json {versionText} (unmanaged: {reason})");
        await Assert.That(index).IsGreaterThanOrEqualTo(0);
        await Assert.That(lines[index + 1]).IsEmpty();
    }

    [Test]
    public async Task Write_OfAnUnmanagedNetSdkBaseline_StatesTheReasonAlone()
    {
        // The setting disagrees with the default policy, and the report still says nothing of it.
        var inventory = new DependencyInventory { NetSdk = NetSdkBaseline.Create("[10.0.100]", allowPrerelease: true) };
        var lines = Lines(Render(inventory, [DependencyScope.NetSdk]));
        var index = Array.IndexOf(lines, "        (the .NET SDK) [10.0.100] (unmanaged: exact version match)");
        await Assert.That(index).IsGreaterThanOrEqualTo(0);
        await Assert.That(lines[index + 1]).IsEmpty();
    }

    // Nothing moves such a pin, and nothing moves it back either: the reader is the one who decides.
    [Test]
    public async Task Write_OfAPrereleaseUnderAStableOnlyPolicy_SaysSo()
    {
        var declaration = VersionDeclaration.Create(DependencyScope.Packages, "Serilog", "5.0.0-preview.1", "Directory.Packages.props");
        var output = Render(new DependencyInventory { Packages = [declaration] }, [DependencyScope.Packages]);
        await Assert.That(Lines(output)).Contains($"          {VersionNotes.PrereleaseNotAllowed}");
    }

    [Test]
    public async Task Write_WhenAllowPrereleaseDisagreesWithThePolicy_SaysSo()
    {
        var inventory = new DependencyInventory { NetSdk = NetSdkBaseline.Create("10.0.100", allowPrerelease: true) };
        var output = Render(inventory, [DependencyScope.NetSdk]);
        await Assert.That(Lines(output)).Contains($"          {VersionNotes.AllowPrereleaseMismatch}");
    }

    [Test]
    public async Task Write_StatesAGroupsDeclarationsUnderItsCaption()
    {
        var declaration = VersionDeclaration.Create(DependencyScope.Packages, "StyleCop.Analyzers", "1.2.0", "src/Sdk/PackageVersions.props") with {
            GroupCaption = "SDK package injections",
        };
        var output = Render(new DependencyInventory { Packages = [declaration] }, [DependencyScope.Packages]);
        await Assert.That(Lines(output)).Contains("""=== NuGet packages: SDK package injections (scope "packages") ===""");
        await Assert.That(output).Contains("StyleCop.Analyzers");

        // The scope has pins, so the heading above the group's section says nothing rather than the contrary.
        await Assert.That(output).DoesNotContain("no version stated");
    }

    [Test]
    public async Task WriteOverrides_StatesEachEntryUnderTheFileThatHoldsIt()
    {
        var output = RenderOverrides([
            new TransitiveOverrideEntry("Newtonsoft.Json", "13.0.3", "Directory.TransitiveOverrides.props"),
            new TransitiveOverrideEntry("Serilog", null, "src/Test/Test.TransitiveOverrides.props"),
        ]);

        var lines = Lines(output);
        await Assert.That(lines).Contains("=== Transitive overrides ===");
        await Assert.That(lines).Contains("    Directory.TransitiveOverrides.props");
        await Assert.That(lines).Contains("        Newtonsoft.Json 13.0.3");
        await Assert.That(lines).Contains("    src/Test/Test.TransitiveOverrides.props");
        await Assert.That(lines).Contains("        Serilog at the version stated elsewhere in the repository");
    }

    [Test]
    public async Task WriteOverrides_WithNone_SaysSo()
        => await Assert.That(RenderOverrides([])).Contains("none in effect");

    [Test]
    public async Task WritePrune_StatesEveryOrphanUnderItsFile()
    {
        var orphans = new[] {
            VersionDeclaration.Create(DependencyScope.Packages, "Serilog", "3.0.0", "Directory.Packages.props"),
            VersionDeclaration.Create(DependencyScope.Packages, "Newtonsoft.Json", "13.0.3", "Directory.Packages.props"),
        };

        var lines = Lines(RenderPrune(orphans, removed: true));
        await Assert.That(lines).Contains("=== Orphaned NuGet package versions ===");
        await Assert.That(lines).Contains("    Directory.Packages.props");
        await Assert.That(lines).Contains("      - Serilog 3.0.0 -> removed");
        await Assert.That(lines).Contains("      - Newtonsoft.Json 13.0.3 -> removed");
        await Assert.That(lines).Contains("    2 versions removed.");
    }

    // A check run states what it would do, and states it as something it has not done.
    [Test]
    public async Task WritePrune_OfACheckRun_SaysWhatWouldGo()
    {
        var orphan = VersionDeclaration.Create(DependencyScope.Packages, "Serilog", "3.0.0", "Directory.Packages.props");
        var output = RenderPrune([orphan], removed: false);
        await Assert.That(output).Contains("Serilog 3.0.0 -> to remove");
        await Assert.That(output).Contains("1 version would be removed.");
    }

    [Test]
    public async Task WritePrune_WithNoOrphan_SaysSo()
        => await Assert.That(RenderPrune([], removed: true)).Contains("something references every package");

    private static string[] Lines(string output) => output.ReplaceLineEndings("\n").Split('\n');

    private static string RenderPrune(IReadOnlyList<VersionDeclaration> orphans, bool removed)
    {
        using var console = new TestConsole();
        _ = console.Width(200);
        new DependencyReportRenderer(console, new EffectivePolicyResolver(new DependenciesConfig())).WritePrune(orphans, removed);
        return console.Output;
    }

    private static string RenderOverrides(IReadOnlyList<TransitiveOverrideEntry> overrides)
    {
        using var console = new TestConsole();
        _ = console.Width(200);
        new DependencyReportRenderer(console, new EffectivePolicyResolver(new DependenciesConfig())).WriteOverrides(overrides);
        return console.Output;
    }

    private static string Render(DependencyInventory inventory, IReadOnlyList<DependencyScope> scopes)
    {
        // Wide enough that no note wraps: what these tests are about is what the report says, not how a
        // narrow terminal breaks it.
        using var console = new TestConsole();
        _ = console.Width(200);
        var renderer = new DependencyReportRenderer(console, new EffectivePolicyResolver(new DependenciesConfig()));
        renderer.Write(inventory, new HashSet<DependencyScope>(scopes));
        return console.Output;
    }
}
