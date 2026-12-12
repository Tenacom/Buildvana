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
/// Removes the orphaned versions, which are <c>PackageVersion</c> items for packages without a reference.
/// </summary>
/// <remarks>
/// <para>The command removes an orphaned pin and an orphaned unmanaged version alike. The policy of a pin plays
/// no part, so the command also removes an orphaned pin under <c>disable</c>.</para>
/// <para>Only the <c>packages</c> scope can hold an orphaned version. When a run leaves that scope out, the
/// command changes nothing, runs no hook, and returns 0.</para>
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
            return ExitCodes.Success;
        }

        var inventory = await discovery.DiscoverAsync(scopes, cancellationToken).ConfigureAwait(false);

        // OrphanDetector restores without the transitive override files, and no build may start from that graph.
        // An apply run restores again in OverrideLifecycle, so only a check run asks the detector for a second restore.
        var orphans = await detector
            .DetectAsync(inventory, restoreOverridesAfterwards: settings.Check, cancellationToken)
            .ConfigureAwait(false);

        if (!settings.Check)
        {
            writer.Remove(orphans);

            // A promotion may depend on a version removed by this run, and the next restore rejects a reference without a version.
            // OverrideLifecycle therefore runs after every apply run, even when the run removes nothing.
            await overrides.RunAsync(inventory.Evaluations, packages: [], orphans, cancellationToken).ConfigureAwait(false);
        }

        // The args describe the repository as the run leaves it, without the versions removed by the run.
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
        return settings.Check && isStale ? ExitCodes.Failure : ExitCodes.Success;
    }
}
