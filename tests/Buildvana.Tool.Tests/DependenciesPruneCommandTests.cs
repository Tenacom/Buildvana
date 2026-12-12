// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core;

// DependenciesPruneCommand holds the rule tested here, so no test of a service covers it.
internal sealed class DependenciesPruneCommandTests
{
    // Only the packages scope can hold an orphaned version.
    // Without that scope, the command restores nothing and runs no hook, unlike `bv dependencies update`.
    [Test]
    public async Task ExecuteAsync_WithoutThePackagesScope_SucceedsWithoutRunningAnything()
    {
        using var harness = new DependenciesCommandHarness();
        var exitCode = await harness.RunPruneAsync().ConfigureAwait(false);
        await Assert.That(exitCode).IsEqualTo(ExitCodes.Success);
        await Assert.That(harness.Steps).IsEmpty();
        await Assert.That(harness.SolutionWasAsked).IsFalse();
    }

    [Test]
    public async Task ExecuteAsync_OfACheckRunWithoutThePackagesScope_SucceedsAllTheSame()
    {
        using var harness = new DependenciesCommandHarness();
        var exitCode = await harness.RunPruneAsync("--check").ConfigureAwait(false);
        await Assert.That(exitCode).IsEqualTo(ExitCodes.Success);
        await Assert.That(harness.Steps).IsEmpty();
    }
}
