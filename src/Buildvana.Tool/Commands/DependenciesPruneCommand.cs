// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Runtime;
using Buildvana.Tool.Infrastructure.Execution;
using Buildvana.Tool.Services.Dependencies;
using Buildvana.Tool.Services.Hooks;

namespace Buildvana.Tool.Commands;

/// <summary>
/// Removes the central package pins nothing references any more.
/// </summary>
/// <remarks>
/// <para>Removing an entry and moving a version forward are different verbs with different consequences,
/// which is why this is a command of its own rather than an option of <c>dependencies update</c>.</para>
/// <para>Orphans exist among central package pins alone, so every other scope is left alone here. The scopes
/// are still read, because the hook answers for every pin of every selected scope.</para>
/// <para>Policy plays no part: a pin whose policy is <c>disable</c> is removed like any other. A policy says
/// how far a pin may move, and says nothing about whether the repository still needs it.</para>
/// </remarks>
[ImplementsCommand(
    "dependencies prune | deps prune",
    settingsType: typeof(DependenciesPruneSettings),
    usesSdk: true)]
[Description("Remove the NuGet package versions nothing references any more.")]
internal sealed class DependenciesPruneCommand(
    DependenciesPruneSettings settings,
    BuildvanaConfig config,
    DependencyDiscovery discovery,
    OrphanDetector detector,
    PackageDeclarationWriter writer,
    OverrideLifecycle overrides,
    EffectivePolicyResolver policies,
    PostUpdateHookArgsFactory hookArgsFactory,
    HookRunner hookRunner,
    DependencyReportRenderer renderer,
    IReporter reporter) : IBvCommand
{
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
    {
        var scopes = DependencyScopeSelection.Resolve(settings.Included, settings.Excluded, config.Dependencies, reporter);
        if (!scopes.Contains(DependencyScope.Packages))
        {
            reporter.Info("Only the packages scope can hold an orphaned version, and this run leaves it out.");
            return 0;
        }

        var inventory = await discovery.DiscoverAsync(scopes, cancellationToken).ConfigureAwait(false);

        // Detection restores with the override files left out of the evaluation, which is a graph no build
        // may be left with. The lifecycle below restores again; a check run, writing nothing, asks the
        // detector to do it.
        var orphans = await detector
            .DetectAsync(inventory, restoreOverridesAfterwards: settings.Check, cancellationToken)
            .ConfigureAwait(false);

        if (!settings.Check)
        {
            writer.Remove(orphans);

            // A promotion may depend on a pin this run has just removed, and a reference with no version to
            // resolve is one the next restore rejects. The lifecycle runs at the end of every apply run that
            // manages the packages scope, as it does for an update, whether or not a pin moved.
            await overrides.RunAsync(inventory.Evaluations, packages: [], orphans, cancellationToken).ConfigureAwait(false);
        }

        // The args state the repository as the run leaves it, so a pin the run removed is gone from them. A
        // check run removed none, and states them all.
        var removed = settings.Check ? [] : orphans;
        var resolution = DependencyResolution.Skipping(inventory, policies, removed);
        var hookOutcome = await hookRunner
            .RunHookAsync(
                token => hookArgsFactory.CreateAsync(resolution, settings.Check, token),
                acceptsPendingWork: settings.Check,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        renderer.WritePrune(orphans, removed: !settings.Check);
        var isStale = orphans.Count > 0 || hookOutcome == HookOutcome.PendingWork;
        return settings.Check && isStale ? BuildFailedException.DefaultExitCode : 0;
    }
}
