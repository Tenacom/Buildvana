// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Tool.Commands;
using Buildvana.Tool.Services.Dependencies;

internal sealed class DependenciesSettingsTests
{
    [Test]
    public async Task Parse_WithNoOption_NamesNoScope()
    {
        var settings = DependenciesSettings.Parse([]);
        await Assert.That(settings.Included).IsEmpty();
        await Assert.That(settings.Excluded).IsEmpty();
    }

    [Test]
    public async Task Parse_ReadsTheScopesToManage()
    {
        var settings = DependenciesSettings.Parse(["--packages", "--netsdk"]);
        await Assert.That(settings.Included).IsEquivalentTo([DependencyScope.NetSdk, DependencyScope.Packages]);
        await Assert.That(settings.Excluded).IsEmpty();
    }

    [Test]
    public async Task Parse_ReadsTheScopesToLeaveOut()
    {
        var settings = DependenciesSettings.Parse(["--no-tools", "--no-sdks"]);
        await Assert.That(settings.Excluded).IsEquivalentTo([DependencyScope.Sdks, DependencyScope.Tools]);
        await Assert.That(settings.Included).IsEmpty();
    }

    // --no-netsdk differs from --netsdk by a prefix alone, and the parser must not read one as the other.
    [Test]
    public async Task Parse_TellsAScopeFromItsNegation()
    {
        var settings = DependenciesSettings.Parse(["--no-netsdk"]);
        await Assert.That(settings.Included).IsEmpty();
        await Assert.That(settings.Excluded).IsEquivalentTo([DependencyScope.NetSdk]);
    }
}
