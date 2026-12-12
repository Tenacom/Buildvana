// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core;
using Buildvana.Tool.Commands;
using TUnit.Assertions.Enums;

internal sealed class TestSettingsTests
{
    [Test]
    public async Task Parse_WithoutFramework_SelectsEveryTargetFramework()
    {
        var settings = TestSettings.Parse([]);

        await Assert.That(settings.Frameworks).IsEmpty();
    }

    [Test]
    public async Task Parse_WithRepeatedFramework_KeepsEveryValueInOrder()
    {
        var settings = TestSettings.Parse(["--framework", "net48", "-f", "net10.0", "--framework=net8.0"]);

        await Assert.That(settings.Frameworks).IsEquivalentTo(["net48", "net10.0", "net8.0"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Parse_WithBlankFramework_Throws()
    {
        await Assert.That(() => TestSettings.Parse(["-f", "net48", "--framework="]))
            .Throws<BuildFailedException>()
            .WithMessage("Invalid value '' for --framework. Expected a target framework, such as 'net10.0'.", StringComparison.Ordinal);
    }
}
