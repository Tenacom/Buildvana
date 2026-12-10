// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using Buildvana.Core;
using Buildvana.Runtime;
using Buildvana.Tool.Services.Dependencies;
using NuGet.Versioning;

internal sealed class DependencyResolverTests
{
    [Test]
    public async Task ResolveAsync_MovesAPinAsFarAsItsPolicyAllows()
    {
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.0.0", "3.1.0", "4.0.0"]);
        var resolution = await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0"))).ConfigureAwait(false);
        var resolved = resolution.Packages.Single();
        await Assert.That(resolved.State).IsEqualTo(VersionResolutionState.Updated);
        await Assert.That(resolved.Target?.ToNormalizedString()).IsEqualTo("3.1.0");
        await Assert.That(resolved.LatestStable?.ToNormalizedString()).IsEqualTo("4.0.0");
        await Assert.That(resolved.LatestPreview).IsNull();
    }

    [Test]
    public async Task ResolveAsync_APinAtItsTarget_IsUpToDate()
    {
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.0.0", "3.1.0"]);
        var resolution = await ResolveAsync(versions, Packages(Declaration("Serilog", "3.1.0"))).ConfigureAwait(false);
        await Assert.That(resolution.Packages.Single().State).IsEqualTo(VersionResolutionState.UpToDate);
    }

    [Test]
    public async Task ResolveAsync_AnUnmanagedVersion_IsNotLookedUp()
    {
        var versions = new FakePackageVersionSource();
        var resolution = await ResolveAsync(versions, Packages(Declaration("Serilog", "[3.0.0,4.0.0)"))).ConfigureAwait(false);
        await Assert.That(resolution.Packages.Single().State).IsEqualTo(VersionResolutionState.Unmanaged);
        await Assert.That(resolution.Packages.Single().Note).IsEmpty();
        await Assert.That(versions.Asked).IsEmpty();
    }

    [Test]
    public async Task ResolveAsync_APinItsPolicyDisables_IsNotLookedUp()
    {
        var config = new DependenciesConfig { Policies = [new UpdatePolicyRule { Pattern = "Serilog", Policy = "disable" }] };
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.0.0", "4.0.0"]);
        var resolution = await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0")), config).ConfigureAwait(false);
        await Assert.That(resolution.Packages.Single().State).IsEqualTo(VersionResolutionState.Disabled);
        await Assert.That(versions.Asked).IsEmpty();
    }

    // The note is about the version the file holds after the run, and the delisted one is gone.
    [Test]
    public async Task ResolveAsync_ADelistedPin_MovesWithoutANote()
    {
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.1.0"], unlisted: ["3.0.0"]);
        var resolution = await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0"))).ConfigureAwait(false);
        var resolved = resolution.Packages.Single();
        await Assert.That(resolved.State).IsEqualTo(VersionResolutionState.Updated);
        await Assert.That(resolved.Note).IsEmpty();
    }

    [Test]
    public async Task ResolveAsync_ADelistedPinWithNothingToMoveTo_IsHeldAndSaysSo()
    {
        var versions = new FakePackageVersionSource().Knows("Serilog", ["2.0.0"], unlisted: ["3.0.0"]);
        var resolution = await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0"))).ConfigureAwait(false);
        var resolved = resolution.Packages.Single();
        await Assert.That(resolved.State).IsEqualTo(VersionResolutionState.Held);
        await Assert.That(resolved.Note).IsEqualTo(VersionNotes.Delisted);
    }

    [Test]
    public async Task ResolveAsync_APrereleasePinUnderAStablePolicy_IsHeldAndSaysSo()
    {
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.0.0-beta.1"]);
        var resolution = await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0-beta.1"))).ConfigureAwait(false);
        var resolved = resolution.Packages.Single();
        await Assert.That(resolved.State).IsEqualTo(VersionResolutionState.Held);
        await Assert.That(resolved.Note).IsEqualTo(VersionNotes.PrereleaseNotAllowed);
    }

    [Test]
    public async Task ResolveAsync_APrereleasePinMovingToItsStableRelease_HasNoNote()
    {
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.0.0-beta.1", "3.0.0"]);
        var resolution = await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0-beta.1"))).ConfigureAwait(false);
        var resolved = resolution.Packages.Single();
        await Assert.That(resolved.State).IsEqualTo(VersionResolutionState.Updated);
        await Assert.That(resolved.Note).IsEmpty();
    }

    [Test]
    public async Task ResolveAsync_AnIdNoSourceKnows_Fails()
    {
        var versions = new FakePackageVersionSource();
        var exception = await Assert.That(async () => await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0"))).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");
        var diagnostic = exception.Diagnostics.Single();
        await Assert.That(diagnostic.Code).IsEqualTo("BV1200");
        await Assert.That(diagnostic.File).IsEqualTo("Directory.Packages.props");
    }

    [Test]
    public async Task ResolveAsync_AVersionNoSourceHas_Fails()
    {
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.1.0"]);
        var exception = await Assert.That(async () => await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0"))).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");
        await Assert.That(exception.Diagnostics.Single().Code).IsEqualTo("BV1201");
    }

    [Test]
    public async Task ResolveAsync_ReportsEveryPinItCannotResolve()
    {
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.1.0"]);
        var inventory = Packages(Declaration("Serilog", "3.0.0"), Declaration("Newtonsoft.Json", "13.0.3"));
        var exception = await Assert.That(async () => await ResolveAsync(versions, inventory).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");
        await Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Code)).IsEquivalentTo(["BV1201", "BV1200"]);
    }

    [Test]
    public async Task ResolveAsync_WithNoConfiguredSource_Fails()
    {
        var versions = new FakePackageVersionSource { Sources = [] };
        await Assert.That(async () => await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0"))).ConfigureAwait(false))
            .Throws<BuildFailedException>();
    }

    [Test]
    public async Task ResolveAsync_MovesTheNetSdkWithinItsPolicy()
    {
        var releases = new FakeNetSdkReleaseSource().Knows(isLts: true, "10.0.100", "10.0.101", "10.0.201");
        var baseline = NetSdkBaseline.Create("10.0.100", allowPrerelease: false);
        var resolution = await ResolveNetSdkAsync(releases, baseline).ConfigureAwait(false);
        var netSdk = await Assert.That(resolution.NetSdk).IsNotNull();
        await Assert.That(netSdk.State).IsEqualTo(VersionResolutionState.Updated);
        await Assert.That(netSdk.Target?.ToNormalizedString()).IsEqualTo("10.0.201");
        await Assert.That(netSdk.WritesAllowPrerelease).IsFalse();
    }

    [Test]
    public async Task ResolveAsync_WhenAllowPrereleaseDisagreesWithThePolicy_SaysItMustBeWritten()
    {
        var releases = new FakeNetSdkReleaseSource().Knows(isLts: true, "10.0.100");
        var resolution = await ResolveNetSdkAsync(releases, NetSdkBaseline.Create("10.0.100", allowPrerelease: null)).ConfigureAwait(false);
        var netSdk = await Assert.That(resolution.NetSdk).IsNotNull();
        await Assert.That(netSdk.WritesAllowPrerelease).IsTrue();
        await Assert.That(netSdk.Note).IsEmpty();
    }

    // A disabled scope writes nothing, so the note states the disagreement it leaves in place.
    [Test]
    public async Task ResolveAsync_WhenTheNetSdkScopeIsDisabled_SaysAllowPrereleaseDoesNotMatch()
    {
        var config = new DependenciesConfig { Scopes = new DependencyScopesConfig { NetSdk = "disable" } };
        var baseline = NetSdkBaseline.Create("10.0.100", allowPrerelease: null);
        var resolution = await ResolveNetSdkAsync(new FakeNetSdkReleaseSource(), baseline, config: config).ConfigureAwait(false);
        var netSdk = await Assert.That(resolution.NetSdk).IsNotNull();
        await Assert.That(netSdk.WritesAllowPrerelease).IsFalse();
        await Assert.That(netSdk.Note).IsEqualTo(VersionNotes.AllowPrereleaseMismatch);
    }

    [Test]
    public async Task ResolveAsync_WhenBvDoesNotManageTheNetSdkVersion_DoesNotWriteAllowPrerelease()
    {
        var releases = new FakeNetSdkReleaseSource().Knows(isLts: true, "10.0.100");
        var baseline = NetSdkBaseline.Create("[10.0.100]", allowPrerelease: null);
        var resolution = await ResolveNetSdkAsync(releases, baseline).ConfigureAwait(false);
        var netSdk = await Assert.That(resolution.NetSdk).IsNotNull();
        await Assert.That(netSdk.State).IsEqualTo(VersionResolutionState.Unmanaged);
        await Assert.That(netSdk.WritesAllowPrerelease).IsFalse();
        await Assert.That(netSdk.Note).IsEmpty();
        await Assert.That(resolution.HasPendingWork).IsFalse();
    }

    [Test]
    public async Task ResolveAsync_ANetSdkVersionTheIndexHasNot_Fails()
    {
        var releases = new FakeNetSdkReleaseSource().Knows(isLts: true, "10.0.100");
        var baseline = NetSdkBaseline.Create("10.0.999", allowPrerelease: false);
        var exception = await Assert
            .That(async () => await ResolveNetSdkAsync(releases, baseline).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");
        var diagnostic = exception.Diagnostics.Single();
        await Assert.That(diagnostic.Code).IsEqualTo("BV1202");
        await Assert.That(diagnostic.File).IsEqualTo("global.json");
    }

    [Test]
    public async Task ResolveAsync_SkipsAPinNoFilterNames()
    {
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.0.0", "3.1.0"]).Knows("Newtonsoft.Json", ["13.0.3"]);
        var inventory = Packages(Declaration("Serilog", "3.0.0"), Declaration("Newtonsoft.Json", "13.0.3"));
        var request = new DependencyResolutionRequest { Filters = ["Newtonsoft.*"] };
        var resolution = await ResolveAsync(versions, inventory, request: request).ConfigureAwait(false);
        await Assert.That(resolution.Packages[0].State).IsEqualTo(VersionResolutionState.Skipped);
        await Assert.That(resolution.Packages[1].State).IsEqualTo(VersionResolutionState.UpToDate);
        await Assert.That(versions.Asked).IsEquivalentTo(["Newtonsoft.Json"]);
    }

    [Test]
    public async Task ResolveAsync_WithAFilterMatchingNoPin_ResolvesNothingAndFailsNot()
    {
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.0.0", "3.1.0"]);
        var request = new DependencyResolutionRequest { Filters = ["Northwind.*"] };
        var resolution = await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0")), request: request).ConfigureAwait(false);
        await Assert.That(resolution.Packages.Single().State).IsEqualTo(VersionResolutionState.Skipped);
        await Assert.That(resolution.HasPendingWork).IsFalse();
    }

    // A stated version is the user's own edit: it overrules the policy, and it may lower a pin.
    [Test]
    public async Task ResolveAsync_WithAStatedVersion_TakesItWhateverThePolicySays()
    {
        var config = new DependenciesConfig { Policies = [new UpdatePolicyRule { Pattern = "Serilog", Policy = "disable" }] };
        var versions = new FakePackageVersionSource().Knows("Serilog", ["2.0.0", "3.0.0"]);
        var request = new DependencyResolutionRequest { Filters = ["Serilog"], To = NuGetVersion.Parse("2.0.0") };
        var resolution = await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0")), config, request).ConfigureAwait(false);
        var resolved = resolution.Packages.Single();
        await Assert.That(resolved.State).IsEqualTo(VersionResolutionState.Updated);
        await Assert.That(resolved.Target?.ToNormalizedString()).IsEqualTo("2.0.0");
    }

    // The stated version overrules the policy, and the policy still governs every run after this one: a pin
    // left on a prerelease under a stable-only policy is one nothing will move again.
    [Test]
    public async Task ResolveAsync_WithAStatedPrereleaseUnderAStableOnlyPolicy_SaysSo()
    {
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.0.0", "4.0.0-preview.1"]);
        var request = new DependencyResolutionRequest { Filters = ["Serilog"], To = NuGetVersion.Parse("4.0.0-preview.1") };
        var resolution = await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0")), request: request).ConfigureAwait(false);
        await Assert.That(resolution.Packages.Single().Note).IsEqualTo(VersionNotes.PrereleaseNotAllowed);
    }

    // The version the file ends up holding is the one the note is about, not the one it held.
    [Test]
    public async Task ResolveAsync_WithAStatedStableVersionForAPrereleasePin_SaysNothing()
    {
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.0.0", "4.0.0-preview.1"]);
        var request = new DependencyResolutionRequest { Filters = ["Serilog"], To = NuGetVersion.Parse("3.0.0") };
        var inventory = Packages(Declaration("Serilog", "4.0.0-preview.1"));
        var resolution = await ResolveAsync(versions, inventory, request: request).ConfigureAwait(false);
        await Assert.That(resolution.Packages.Single().Note).IsEmpty();
    }

    [Test]
    public async Task ResolveAsync_WithAStatedVersionNoSourceHas_Fails()
    {
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.0.0"]);
        var request = new DependencyResolutionRequest { Filters = ["Serilog"], To = NuGetVersion.Parse("9.9.9") };
        var exception = await Assert
            .That(async () => await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0")), request: request).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");
        await Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Code)).Contains("BV1201");
    }

    [Test]
    public async Task ResolveAsync_WithAStatedVersionForAnIdNoPinHas_Fails()
    {
        var versions = new FakePackageVersionSource().Knows("Northwind.Data", ["1.0.0"]);
        var request = new DependencyResolutionRequest { Filters = ["Northwind.Data"], To = NuGetVersion.Parse("1.0.0") };
        var exception = await Assert
            .That(async () => await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0")), request: request).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");
        await Assert.That(exception.Diagnostics.Single().Code).IsEqualTo("BV1203");
    }

    // A family id with no pin gets the message that says where to go instead.
    [Test]
    public async Task ResolveAsync_WithAStatedVersionForAFamilyId_PointsAtSelfUpdate()
    {
        var versions = new FakePackageVersionSource().Knows("Buildvana.Sdk", ["2.1.0"]);
        var request = new DependencyResolutionRequest { Filters = ["Buildvana.Sdk"], To = NuGetVersion.Parse("2.1.0") };
        var exception = await Assert
            .That(async () => await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0")), request: request).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");
        await Assert.That(exception.Diagnostics.Single().Message).Contains("bv self-update");
    }

    // A request for the latest version moves past the kind of the policy, a disabled one included. The pin is
    // reported under its own policy.
    [Test]
    public async Task ResolveAsync_AskedForTheLatest_MovesAPinItsPolicyDisables()
    {
        var config = new DependenciesConfig { Policies = [new UpdatePolicyRule { Pattern = "Serilog", Policy = "disable" }] };
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.0.0", "4.0.0", "5.0.0-beta.1"]);
        var request = new DependencyResolutionRequest { Filters = ["Serilog"], Latest = true };
        var resolution = await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0")), config, request).ConfigureAwait(false);
        var resolved = resolution.Packages.Single();
        await Assert.That(resolved.State).IsEqualTo(VersionResolutionState.Updated);
        await Assert.That(resolved.Target?.ToNormalizedString()).IsEqualTo("4.0.0");
        await Assert.That(resolved.Policy.ToString()).IsEqualTo("disable");
    }

    // The prerelease flag of the policy holds: it says what the repository accepts, not how far a run moves.
    [Test]
    public async Task ResolveAsync_AskedForTheLatest_KeepsThePrereleaseFlagOfThePolicy()
    {
        var config = new DependenciesConfig { Scopes = new DependencyScopesConfig { Packages = "patch-" } };
        var versions = new FakePackageVersionSource().Knows("Serilog", ["3.0.0", "4.0.0", "5.0.0-beta.1"]);
        var request = new DependencyResolutionRequest { Filters = ["Serilog"], Latest = true };
        var resolution = await ResolveAsync(versions, Packages(Declaration("Serilog", "3.0.0")), config, request).ConfigureAwait(false);
        await Assert.That(resolution.Packages.Single().Target?.ToNormalizedString()).IsEqualTo("5.0.0-beta.1");
    }

    [Test]
    public async Task ResolveAsync_AskedForTheLatest_MovesEveryPinAPatternNames()
    {
        var config = new DependenciesConfig { Scopes = new DependencyScopesConfig { Packages = "patch" } };
        var versions = new FakePackageVersionSource()
            .Knows("Serilog", ["3.0.0", "4.0.0"])
            .Knows("Serilog.Sinks.Console", ["5.0.0", "6.0.0"])
            .Knows("Newtonsoft.Json", ["13.0.3", "14.0.0"]);
        var inventory = Packages(Declaration("Serilog", "3.0.0"), Declaration("Serilog.Sinks.Console", "5.0.0"), Declaration("Newtonsoft.Json", "13.0.3"));
        var request = new DependencyResolutionRequest { Filters = ["Serilog*"], Latest = true };
        var resolution = await ResolveAsync(versions, inventory, config, request).ConfigureAwait(false);
        await Assert.That(resolution.Packages[0].Target?.ToNormalizedString()).IsEqualTo("4.0.0");
        await Assert.That(resolution.Packages[1].Target?.ToNormalizedString()).IsEqualTo("6.0.0");
        await Assert.That(resolution.Packages[2].State).IsEqualTo(VersionResolutionState.Skipped);
    }

    // The baseline moves past its policy too, and under lts the latest release is the latest of all.
    [Test]
    public async Task ResolveAsync_AskedForTheLatest_MovesTheNetSdkPastItsPolicy()
    {
        var config = new DependenciesConfig { Scopes = new DependencyScopesConfig { NetSdk = "lts" } };
        var releases = new FakeNetSdkReleaseSource().Knows(isLts: true, "10.0.100", "10.0.101").Knows(isLts: false, "11.0.100");
        var request = new DependencyResolutionRequest { Latest = true };
        var baseline = NetSdkBaseline.Create("10.0.100", allowPrerelease: false);
        var resolution = await ResolveNetSdkAsync(releases, baseline, request, config).ConfigureAwait(false);
        var netSdk = await Assert.That(resolution.NetSdk).IsNotNull();
        await Assert.That(netSdk.State).IsEqualTo(VersionResolutionState.Updated);
        await Assert.That(netSdk.Target?.ToNormalizedString()).IsEqualTo("11.0.100");
        await Assert.That(netSdk.Policy.ToString()).IsEqualTo("lts");
    }

    [Test]
    public async Task ResolveAsync_WithAStatedVersionForTheNetSdk_TakesIt()
    {
        var releases = new FakeNetSdkReleaseSource().Knows(isLts: true, "10.0.100", "10.0.201");
        var request = new DependencyResolutionRequest { To = NuGetVersion.Parse("10.0.100") };
        var baseline = NetSdkBaseline.Create("10.0.201", allowPrerelease: false);
        var resolution = await ResolveNetSdkAsync(releases, baseline, request).ConfigureAwait(false);
        var netSdk = await Assert.That(resolution.NetSdk).IsNotNull();
        await Assert.That(netSdk.State).IsEqualTo(VersionResolutionState.Updated);
        await Assert.That(netSdk.Target?.ToNormalizedString()).IsEqualTo("10.0.100");
    }

    [Test]
    public async Task ResolveAsync_WithAStatedNetSdkVersionTheIndexHasNot_Fails()
    {
        var releases = new FakeNetSdkReleaseSource().Knows(isLts: true, "10.0.100");
        var request = new DependencyResolutionRequest { To = NuGetVersion.Parse("10.0.999") };
        var baseline = NetSdkBaseline.Create("10.0.100", allowPrerelease: false);
        var exception = await Assert.That(async () => await ResolveNetSdkAsync(releases, baseline, request).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");
        await Assert.That(exception.Diagnostics.Single().Code).IsEqualTo("BV1202");
    }

    private static VersionDeclaration Declaration(string id, string versionText)
        => VersionDeclaration.Create(DependencyScope.Packages, id, versionText, "Directory.Packages.props");

    private static DependencyInventory Packages(params VersionDeclaration[] declarations) => new() { Packages = declarations };

    private static Task<DependencyResolution> ResolveAsync(
        FakePackageVersionSource versions,
        DependencyInventory inventory,
        DependenciesConfig? config = null,
        DependencyResolutionRequest? request = null)
    {
        var resolver = new DependencyResolver(
            versions,
            new FakeNetSdkReleaseSource(),
            new EffectivePolicyResolver(config ?? new DependenciesConfig()));
        return resolver.ResolveAsync(inventory, request ?? DependencyResolutionRequest.None);
    }

    private static Task<DependencyResolution> ResolveNetSdkAsync(
        FakeNetSdkReleaseSource releases,
        NetSdkBaseline baseline,
        DependencyResolutionRequest? request = null,
        DependenciesConfig? config = null)
    {
        var resolver = new DependencyResolver(
            new FakePackageVersionSource(),
            releases,
            new EffectivePolicyResolver(config ?? new DependenciesConfig()));
        return resolver.ResolveAsync(new DependencyInventory { NetSdk = baseline }, request ?? DependencyResolutionRequest.None);
    }
}
