// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core;
using Buildvana.Tool.Build;
using Buildvana.Tool.Commands;

internal sealed class CleanSettingsTests
{
    [Test]
    public async Task Parse_WithoutArguments_WipesTheDefaultAreas()
    {
        await Assert.That(CleanSettings.Parse([]).Areas).IsEqualTo(CleanAreas.Default);
    }

    [Test]
    [Arguments("build", CleanAreas.Build)]
    [Arguments("artifacts", CleanAreas.Artifacts)]
    [Arguments("scratch", CleanAreas.Scratch)]
    [Arguments("temp", CleanAreas.Scratch)]
    [Arguments("test", CleanAreas.Test)]
    [Arguments("tests", CleanAreas.Test)]
    [Arguments("hooks", CleanAreas.Hooks)]
    [Arguments("vs", CleanAreas.VisualStudio)]
    [Arguments("resharper", CleanAreas.ReSharper)]
    [Arguments("rs", CleanAreas.ReSharper)]
    [Arguments("default", CleanAreas.Build | CleanAreas.Artifacts | CleanAreas.Scratch | CleanAreas.Test | CleanAreas.Hooks)]
    [Arguments("all", CleanAreas.Default | CleanAreas.VisualStudio | CleanAreas.ReSharper)]
    public async Task Parse_ReadsEachName(string name, CleanAreas expected)
    {
        await Assert.That(CleanSettings.Parse([name]).Areas).IsEqualTo(expected);
    }

    [Test]
    public async Task Parse_ReadsNamesCaseInsensitively()
    {
        await Assert.That(CleanSettings.Parse(["ReSharper", "VS"]).Areas).IsEqualTo(CleanAreas.ReSharper | CleanAreas.VisualStudio);
    }

    [Test]
    public async Task Parse_WithSeveralNames_WipesEveryNamedArea()
    {
        await Assert.That(CleanSettings.Parse(["artifacts", "test"]).Areas).IsEqualTo(CleanAreas.Artifacts | CleanAreas.Test);
    }

    [Test]
    public async Task Parse_WithAnAreaNamedTwiceOrIncludedInAnother_WipesItOnce()
    {
        await Assert.That(CleanSettings.Parse(["build", "build", "default"]).Areas).IsEqualTo(CleanAreas.Default);
    }

    [Test]
    public async Task Parse_WithUnknownName_ListsTheAcceptedNames()
    {
        await Assert.That(() => CleanSettings.Parse(["build", "bogus"]))
            .Throws<BuildFailedException>()
            .WithMessage(
                "Unknown area 'bogus' for command 'clean'. "
                + "Accepted areas: build, artifacts, scratch, temp, test, tests, hooks, vs, resharper, rs, default, all.",
                StringComparison.Ordinal);
    }
}
