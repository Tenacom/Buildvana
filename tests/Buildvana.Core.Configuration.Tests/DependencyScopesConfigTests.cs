// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.Configuration;
using Buildvana.Runtime;

// Buildvana.Runtime does not reference the policy types, so its scope defaults are plain strings.
// These tests check that each default is a policy string of the kind its position accepts.
internal sealed class DependencyScopesConfigTests
{
    [Test]
    public async Task Default_NetSdk_IsStableLatestVersion()
    {
        var parsed = NetSdkUpdatePolicy.TryParse(new DependencyScopesConfig().NetSdk, out var policy);

        await Assert.That(parsed).IsTrue();
        await Assert.That(policy.Kind).IsEqualTo(NetSdkUpdatePolicyKind.Major);
        await Assert.That(policy.AllowPrerelease).IsFalse();
    }

    [Test]
    public async Task Default_PackageScopes_AreStableLatestMinor()
    {
        var defaults = new DependencyScopesConfig();
        var stableMinor = new PackageUpdatePolicy(PackageUpdatePolicyKind.Minor, AllowPrerelease: false);

        await Assert.That(ParsePackagePolicy(defaults.Sdks)).IsEqualTo(stableMinor);
        await Assert.That(ParsePackagePolicy(defaults.Tools)).IsEqualTo(stableMinor);
        await Assert.That(ParsePackagePolicy(defaults.Packages)).IsEqualTo(stableMinor);
    }

    // Null for text that is no policy string, so that a failed comparison does not show a default policy.
    private static PackageUpdatePolicy? ParsePackagePolicy(string text)
        => PackageUpdatePolicy.TryParse(text, out var policy) ? policy : null;
}
