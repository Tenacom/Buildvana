// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

internal sealed class SdkPropsTests
{
    // Every test fixture plants at least one marker inside the temporary home directory, so discovery
    // always resolves within the fixture (the nearest marker wins) and stray markers above the
    // temporary directory cannot interfere. The no-marker case (BVSDK1003) is deliberately not
    // tested: GetDirectoryNameOfFileAbove walks to the drive root, which cannot be made hermetic.
    [Test]
    [Arguments("buildvana.jsonc")]
    [Arguments(".git")]
    [Arguments(".git/HEAD")]
    public async Task Evaluate_MarkerAboveProject_MakesItsDirectoryTheHomeDirectory(string marker)
    {
        using var fixture = new SdkPropsFixture();
        fixture.WriteFile(marker);
        var result = fixture.Evaluate();
        await Assert.That(result.HomeDirectory).IsEqualTo(fixture.HomeDirectory + Path.DirectorySeparatorChar);
        await Assert.That(result.Errors).IsEmpty();
    }

    // Hooks are projects living under .buildvana/, so Buildvana SDK evaluates from there on every hook build.
    // Nothing inside that directory is a marker, which is what keeps a hook's home directory the one of the fixture.
    [Test]
    public async Task Evaluate_ProjectUnderBuildvanaDirectory_HomeIsTheDirectoryAbove()
    {
        using var fixture = new SdkPropsFixture();
        fixture.WriteFile("buildvana.jsonc");
        var result = fixture.Evaluate(".buildvana/hooks/release");
        await Assert.That(result.HomeDirectory).IsEqualTo(fixture.HomeDirectory + Path.DirectorySeparatorChar);
        await Assert.That(result.Errors).IsEmpty();
    }

    // The same rule HomeDirectoryDiscoveryTests pins for the C# implementation: buildvana.jsonc marks the
    // directory it sits in, and .buildvana/ is not an exception. Nothing but this test checks the two agree.
    [Test]
    public async Task Evaluate_ConfigFileInBuildvanaSubdirectory_DoesNotMarkTheParent()
    {
        using var fixture = new SdkPropsFixture();
        fixture.WriteFile(".git/HEAD");
        fixture.WriteFile("nested/.buildvana/buildvana.jsonc");
        var result = fixture.Evaluate("nested");
        await Assert.That(result.HomeDirectory).IsEqualTo(fixture.HomeDirectory + Path.DirectorySeparatorChar);
        await Assert.That(result.Errors).IsEmpty();
    }
}
