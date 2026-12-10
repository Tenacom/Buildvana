// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core;

// DependenciesUpdateCommand holds the order of the writes and the exit code of a check run.
// No test of a service covers them.
internal sealed class DependenciesUpdateCommandTests
{
    // A .NET SDK version that is not installed breaks every later dotnet invocation, so global.json is written last.
    // The tool update runs before the hook, and the hook before the baseline.
    [Test]
    public async Task ExecuteAsync_WritesTheBaselineLastOfAll()
    {
        using var harness = new DependenciesCommandHarness();
        var exitCode = await harness.RunAsync().ConfigureAwait(false);
        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(harness.Steps.Count).IsEqualTo(2);
        await Assert.That(harness.Steps[0].Name).IsEqualTo("tool");
        await Assert.That(harness.Steps[1].Name).IsEqualTo("hook");
        await Assert.That(harness.ProcessRunner.Runs.Single().Args).Contains("0.6.0");
        await Assert.That(harness.GlobalJsonNow).Contains(DependenciesCommandHarness.NewNetSdkVersion);
    }

    // The hook finds the new .NET SDK version in its args, and the old one in global.json.
    // The project SDK of global.json is already at its target, because the sdks scope is written before the hook.
    [Test]
    public async Task ExecuteAsync_RunsTheHookBeforeTheBaselineIsWritten()
    {
        using var harness = new DependenciesCommandHarness();
        _ = await harness.RunAsync().ConfigureAwait(false);
        var hook = harness.Steps.Single(step => step.Name == "hook");
        await Assert.That(hook.GlobalJson).Contains(DependenciesCommandHarness.OldNetSdkVersion);
        await Assert.That(hook.GlobalJson).DoesNotContain(DependenciesCommandHarness.NewNetSdkVersion);
        await Assert.That(hook.GlobalJson).Contains("1.1.0");
    }

    // A hook that would change a file makes a check run fail, as a pin behind its target does.
    [Test]
    public async Task ExecuteAsync_OfACheckRunWhoseHookFindsPendingWork_Fails()
    {
        using var harness = new DependenciesCommandHarness(hookExitCode: 1, upToDate: true);
        var exitCode = await harness.RunAsync("--check").ConfigureAwait(false);
        await Assert.That(exitCode).IsEqualTo(BuildFailedException.DefaultExitCode);
    }

    [Test]
    public async Task ExecuteAsync_OfACheckRunWithNothingPending_Succeeds()
    {
        using var harness = new DependenciesCommandHarness(upToDate: true);
        var exitCode = await harness.RunAsync("--check").ConfigureAwait(false);
        await Assert.That(exitCode).IsEqualTo(0);
    }

    // A check run resolves the same targets as an apply run, and writes none of them.
    [Test]
    public async Task ExecuteAsync_OfACheckRun_WritesNothing()
    {
        using var harness = new DependenciesCommandHarness();
        var exitCode = await harness.RunAsync("--check").ConfigureAwait(false);
        await Assert.That(exitCode).IsEqualTo(BuildFailedException.DefaultExitCode);
        await Assert.That(harness.GlobalJsonNow).Contains(DependenciesCommandHarness.OldNetSdkVersion);
        await Assert.That(harness.ProcessRunner.Runs).IsEmpty();
        await Assert.That(harness.Steps.Single().Name).IsEqualTo("hook");
    }

    // Only the packages scope spawns MSBuild, and these runs leave it out.
    [Test]
    public async Task ExecuteAsync_WithoutThePackagesScope_NeverReadsTheSolution()
    {
        using var harness = new DependenciesCommandHarness();
        _ = await harness.RunAsync().ConfigureAwait(false);
        await Assert.That(harness.SolutionWasAsked).IsFalse();
    }
}
