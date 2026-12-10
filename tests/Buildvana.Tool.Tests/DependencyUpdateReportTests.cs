// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.Configuration;
using Buildvana.Runtime;
using Buildvana.Tool.Services.Dependencies;
using NuGet.Versioning;
using Spectre.Console.Testing;

// The update report of `bv dependencies update`, which says what a run made of every pin. The pins here are
// resolutions built by hand: what the resolver decides is its own tests' business.
internal sealed class DependencyUpdateReportTests
{
    private static readonly DependencyScope[] AllScopes =
        [DependencyScope.NetSdk, DependencyScope.Sdks, DependencyScope.Tools, DependencyScope.Packages];

    [Test]
    public async Task WriteUpdate_StatesTheTargetAndWhatLiesBeyondIt()
    {
        var resolution = Packages(Moving("Serilog", "3.0.0", "3.1.0", latestStable: "4.0.0"));
        var output = Render(resolution, [DependencyScope.Packages]);
        await Assert.That(output).Contains("Serilog 3.0.0 (minor) -> 3.1.0 (latest: 4.0.0)");
        await Assert.That(output).Contains("1 pin would change.");
    }

    // The report at the width of a CI log. A name and a version stay whole, whatever it costs the alignment:
    // a line breaks between words, where a column layout used to break inside them.
    [Test]
    public async Task WriteUpdate_AtEightyColumns_BreaksNoNameAndNoVersion()
    {
        var declaration = VersionDeclaration.Create(DependencyScope.Packages, "Microsoft.Build.NoTargets", "3.7.134", "Directory.Packages.props");
        var resolution = Packages(new VersionResolution {
            Declaration = declaration,
            Policy = Policy("minor"),
            State = VersionResolutionState.UpToDate,
            LatestStable = NuGetVersion.Parse("3.7.134"),
            LatestPreview = NuGetVersion.Parse("11.0.100-preview.7.26381.103"),
        });

        var output = Render(resolution, [DependencyScope.Packages], listUpToDate: true, width: 80);
        await Assert.That(output).Contains("Microsoft.Build.NoTargets 3.7.134 (minor) -> up to date");
        await Assert.That(output).Contains("11.0.100-preview.7.26381.103");
    }

    [Test]
    public async Task WriteUpdate_OfAnAppliedRun_SaysWhatChanged()
    {
        var resolution = Packages(Moving("Serilog", "3.0.0", "3.1.0"));
        var output = Render(resolution, [DependencyScope.Packages], applied: true);
        await Assert.That(output).Contains("1 pin changed.");
        await Assert.That(output).DoesNotContain("would change");
    }

    [Test]
    public async Task WriteUpdate_LeavesOutAPinThatIsUpToDate()
    {
        var resolution = Packages(UpToDate("Serilog", "4.0.0"));
        var output = Render(resolution, [DependencyScope.Packages]);
        await Assert.That(output).DoesNotContain("Serilog");
        await Assert.That(output).Contains("No pin would change.");
        await Assert.That(output).Contains("1 pin up to date, not listed.");
    }

    [Test]
    public async Task WriteUpdate_AskedForEveryPin_ListsTheUpToDateOnes()
    {
        var resolution = Packages(UpToDate("Serilog", "4.0.0"));
        var output = Render(resolution, [DependencyScope.Packages], listUpToDate: true);
        await Assert.That(output).Contains("Serilog 4.0.0 (minor) -> up to date (latest: 4.0.0)");
        await Assert.That(output).DoesNotContain("not listed");
    }

    [Test]
    [Arguments("[3.0.0]", VersionManagement.BracketExactVersion, "exact version match")]
    [Arguments("[3.0,4.0)", VersionManagement.VersionRange, "version range")]
    [Arguments("3.*", VersionManagement.FloatingVersion, "floating version")]
    [Arguments("latest", VersionManagement.UnreadableVersion, "not a version")]
    [Arguments("3.0.0", VersionManagement.VersionOverride, "VersionOverride")]
    [Arguments("3.0.0", VersionManagement.IndirectVersion, "not a literal")]
    [Arguments("3.0.0", VersionManagement.UnknownOrigin, "unknown origin")]
    public async Task WriteUpdate_OfAnUnmanagedVersion_StatesTheReasonInPlaceOfThePolicyAndTheArrow(
        string versionText,
        VersionManagement management,
        string reason)
    {
        var declaration = VersionDeclaration.Create(DependencyScope.Packages, "Serilog", versionText, "Directory.Packages.props") with {
            Management = management,
        };

        var resolution = Packages(new VersionResolution {
            Declaration = declaration,
            Policy = Policy("minor"),
            State = VersionResolutionState.Unmanaged,
        });

        var lines = Lines(Render(resolution, [DependencyScope.Packages]));
        var index = Array.IndexOf(lines, $"        Serilog {versionText} (unmanaged: {reason})");
        await Assert.That(index).IsGreaterThanOrEqualTo(0);
        await Assert.That(lines[index + 1]).IsEqualTo("    No pin would change.");
    }

    // An unmanaged version that no argument names has the same line as one that an argument names.
    [Test]
    public async Task WriteUpdate_OfAnUnmanagedVersionNotSelected_StatesTheReason()
    {
        var resolution = Packages(new VersionResolution {
            Declaration = VersionDeclaration.Create(DependencyScope.Packages, "Serilog", "[3.0,4.0)", "Directory.Packages.props"),
            Policy = Policy("minor"),
            State = VersionResolutionState.Skipped,
        });

        var output = Render(resolution, [DependencyScope.Packages], listUpToDate: true);
        await Assert.That(output).Contains("Serilog [3.0,4.0) (unmanaged: version range)");
        await Assert.That(output).DoesNotContain("->");
    }

    [Test]
    public async Task WriteUpdate_OfAnUnmanagedNetSdkBaseline_StatesTheReasonInPlaceOfThePolicyAndTheArrow()
    {
        var resolution = new DependencyResolution {
            NetSdk = new NetSdkResolution {
                Baseline = NetSdkBaseline.Create("[10.0.100]", allowPrerelease: false),
                Policy = NetSdkPolicy("major"),
                State = VersionResolutionState.Unmanaged,
                WritesAllowPrerelease = false,
            },
        };

        var lines = Lines(Render(resolution, [DependencyScope.NetSdk]));
        var index = Array.IndexOf(lines, "        (the .NET SDK) [10.0.100] (unmanaged: exact version match)");
        await Assert.That(index).IsGreaterThanOrEqualTo(0);
        await Assert.That(lines[index + 1]).IsEqualTo("    No pin would change.");
    }

    // The baseline has news of its own: a setting an apply run writes, whether or not the version moves.
    [Test]
    public async Task WriteUpdate_ListsTheNetSdkWhenOnlyAllowPrereleaseWouldChange()
    {
        var lines = Lines(Render(AllowPrereleaseOnly(), [DependencyScope.NetSdk]));
        await Assert.That(lines).Contains("      * (the .NET SDK) 10.0.100 (major) -> up to date");
        await Assert.That(lines).Contains("          allowPrerelease would be set to false to match update policy.");
        await Assert.That(lines).Contains("    1 pin would change.");
    }

    [Test]
    public async Task WriteUpdate_OfAnAppliedRun_SaysAllowPrereleaseWasSet()
    {
        var lines = Lines(Render(AllowPrereleaseOnly(), [DependencyScope.NetSdk], applied: true));
        await Assert.That(lines).Contains("          allowPrerelease set to false to match update policy.");
        await Assert.That(lines).Contains("    1 pin changed.");
    }

    [Test]
    public async Task WriteUpdate_WhenNoRunWritesAllowPrerelease_StatesTheNoteOfTheResolution()
    {
        var resolution = new DependencyResolution {
            NetSdk = new NetSdkResolution {
                Baseline = NetSdkBaseline.Create("10.0.100", allowPrerelease: null),
                Policy = NetSdkPolicy("disable"),
                State = VersionResolutionState.Disabled,
                WritesAllowPrerelease = false,
                Note = VersionNotes.AllowPrereleaseMismatch,
            },
        };

        var lines = Lines(Render(resolution, [DependencyScope.NetSdk]));
        await Assert.That(lines).Contains("      = (the .NET SDK) 10.0.100 (disable) -> disabled");
        await Assert.That(lines).Contains($"          {VersionNotes.AllowPrereleaseMismatch}");
    }

    [Test]
    public async Task WriteUpdate_MarksTheNetSdkAsChangingWhenItsVersionAndAllowPrereleaseWouldChange()
    {
        var resolution = new DependencyResolution {
            NetSdk = new NetSdkResolution {
                Baseline = NetSdkBaseline.Create("10.0.100", allowPrerelease: null),
                Policy = NetSdkPolicy("major"),
                State = VersionResolutionState.Updated,
                WritesAllowPrerelease = true,
                Target = NuGetVersion.Parse("10.0.201"),
            },
        };

        var lines = Lines(Render(resolution, [DependencyScope.NetSdk]));
        await Assert.That(lines).Contains("      > (the .NET SDK) 10.0.100 (major) -> 10.0.201");
    }

    [Test]
    public async Task WriteUpdate_IndentsTheFileThePinAndTheCounts()
    {
        var resolution = Packages(Moving("Serilog", "3.0.0", "3.1.0", latestStable: "4.0.0"), UpToDate("Polly", "8.0.0"));
        var lines = Lines(Render(resolution, [DependencyScope.Packages]));
        var index = Array.IndexOf(lines, "    Directory.Packages.props");
        await Assert.That(index).IsGreaterThanOrEqualTo(0);
        await Assert.That(lines[index + 1]).IsEqualTo("      > Serilog 3.0.0 (minor) -> 3.1.0 (latest: 4.0.0)");
        await Assert.That(lines[index + 2]).IsEqualTo("    1 pin would change.");
        await Assert.That(lines[index + 3]).IsEqualTo("    1 pin up to date, not listed.");
    }

    [Test]
    public async Task WriteUpdate_MarksAPinThatStays()
    {
        var held = new VersionResolution {
            Declaration = VersionDeclaration.Create(DependencyScope.Packages, "Polly", "7.2.4", "Directory.Packages.props"),
            Policy = Policy("minor"),
            State = VersionResolutionState.Held,
        };

        var resolution = Packages(UpToDate("Serilog", "4.0.0"), held);
        var lines = Lines(Render(resolution, [DependencyScope.Packages], listUpToDate: true));
        await Assert.That(lines).Contains("      = Serilog 4.0.0 (minor) -> up to date (latest: 4.0.0)");
        await Assert.That(lines).Contains("      = Polly 7.2.4 (minor) -> held");
    }

    [Test]
    public async Task WriteUpdate_OfASelectedScopeWithNoDeclaration_SaysSo()
    {
        var output = Render(new DependencyResolution(), [DependencyScope.Tools]);
        await Assert.That(output).Contains("no version stated");
    }

    [Test]
    public async Task WriteUpdate_SaysNothingAboutAnUnselectedScope()
    {
        var resolution = Packages(Moving("Serilog", "3.0.0", "3.1.0"));
        var output = Render(resolution, [DependencyScope.Packages]);
        await Assert.That(output).DoesNotContain(".NET SDK");
        await Assert.That(output).DoesNotContain("local tools");
    }

    [Test]
    public async Task WriteUpdate_StatesAGroupsDeclarationsUnderItsCaption()
    {
        var moving = Moving("StyleCop.Analyzers", "1.2.0", "1.3.0");
        var resolution = Packages(moving with { Declaration = moving.Declaration with { GroupCaption = "SDK package injections" } });
        var output = Render(resolution, [DependencyScope.Packages]);
        await Assert.That(output).Contains("NuGet packages: SDK package injections");
        await Assert.That(output).Contains("StyleCop.Analyzers");
    }

    [Test]
    public async Task WriteUpdate_OfEveryScope_StatesThemAll()
    {
        var resolution = new DependencyResolution {
            NetSdk = new NetSdkResolution {
                Baseline = NetSdkBaseline.Create("10.0.100", allowPrerelease: false),
                Policy = NetSdkPolicy("major"),
                State = VersionResolutionState.Updated,
                WritesAllowPrerelease = false,
                Target = NuGetVersion.Parse("10.0.201"),
            },
            Sdks = [Moving("Contoso.Sdk", "1.0.0", "1.1.0")],
            Tools = [Moving("ngbv", "0.5.1", "0.6.0")],
            Packages = [Moving("Serilog", "3.0.0", "3.1.0")],
        };

        var output = Render(resolution, AllScopes);
        await Assert.That(output).Contains("10.0.201");
        await Assert.That(output).Contains("Contoso.Sdk");
        await Assert.That(output).Contains("ngbv");
        await Assert.That(output).Contains("Serilog");
    }

    [Test]
    public async Task WriteUpdate_NamesTheScopeInTheHeadingOfEachSection()
    {
        var moving = Moving("StyleCop.Analyzers", "1.2.0", "1.3.0");
        var grouped = moving with { Declaration = moving.Declaration with { GroupCaption = "SDK package injections" } };
        var resolution = Packages(Moving("Serilog", "3.0.0", "3.1.0"), grouped);
        var lines = Lines(Render(resolution, AllScopes));
        await Assert.That(lines).Contains("""=== .NET SDK (scope "netsdk") ===""");
        await Assert.That(lines).Contains("""=== MSBuild project SDKs (scope "sdks") ===""");
        await Assert.That(lines).Contains("""=== .NET local tools (scope "tools") ===""");
        await Assert.That(lines).Contains("""=== NuGet packages (scope "packages") ===""");
        await Assert.That(lines).Contains("""=== NuGet packages: SDK package injections (scope "packages") ===""");
    }

    private static PackageUpdatePolicy Policy(string text)
    {
        _ = PackageUpdatePolicy.TryParse(text, out var policy);
        return policy;
    }

    private static NetSdkUpdatePolicy NetSdkPolicy(string text)
    {
        _ = NetSdkUpdatePolicy.TryParse(text, out var policy);
        return policy;
    }

    private static DependencyResolution AllowPrereleaseOnly()
        => new() {
            NetSdk = new NetSdkResolution {
                Baseline = NetSdkBaseline.Create("10.0.100", allowPrerelease: null),
                Policy = NetSdkPolicy("major"),
                State = VersionResolutionState.UpToDate,
                WritesAllowPrerelease = true,
            },
        };

    private static VersionResolution Moving(string id, string from, string to, string? latestStable = null)
        => new() {
            Declaration = VersionDeclaration.Create(DependencyScope.Packages, id, from, "Directory.Packages.props"),
            Policy = Policy("minor"),
            State = VersionResolutionState.Updated,
            Target = NuGetVersion.Parse(to),
            LatestStable = NuGetVersion.Parse(latestStable ?? to),
        };

    private static VersionResolution UpToDate(string id, string version)
        => new() {
            Declaration = VersionDeclaration.Create(DependencyScope.Packages, id, version, "Directory.Packages.props"),
            Policy = Policy("minor"),
            State = VersionResolutionState.UpToDate,
            LatestStable = NuGetVersion.Parse(version),
        };

    private static DependencyResolution Packages(params VersionResolution[] resolutions) => new() { Packages = resolutions };

    private static string[] Lines(string output) => output.ReplaceLineEndings("\n").Split('\n');

    private static string Render(
        DependencyResolution resolution,
        IReadOnlyList<DependencyScope> scopes,
        bool listUpToDate = false,
        bool applied = false,
        int width = 200)
    {
        // Wide enough by default that no line wraps: what most of these tests are about is what the report
        // says, not how a narrow terminal breaks it.
        using var console = new TestConsole();
        _ = console.Width(width);
        var renderer = new DependencyReportRenderer(console, new EffectivePolicyResolver(new DependenciesConfig()));
        renderer.WriteUpdate(resolution, new HashSet<DependencyScope>(scopes), listUpToDate, applied);
        return console.Output;
    }
}
