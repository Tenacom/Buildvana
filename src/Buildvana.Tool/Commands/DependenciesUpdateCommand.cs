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
/// Moves the pins of the selected scopes as far as their policies allow.
/// </summary>
/// <remarks>
/// <para>When a pin cannot be resolved, the command fails before it changes any file.</para>
/// <para>A check run returns 1 when an apply run would change a file, or when the hook reports pending work.
/// The exit code 1 is also the default exit code of a failure.</para>
/// </remarks>
[ImplementsCommand(
    "dependencies update | deps update",
    settingsType: typeof(DependenciesUpdateSettings),
    usesSdk: true)]
[Description("Update the repository's dependency pins as far as their policies allow.")]
internal sealed class DependenciesUpdateCommand(
    DependenciesUpdateSettings settings,
    BuildvanaConfig config,
    DependencyDiscovery discovery,
    DependencyResolver resolver,
    DependencyApplier applier,
    OverrideLifecycle overrides,
    PostUpdateHookArgsFactory hookArgsFactory,
    HookRunner hookRunner,
    DependencyReportRenderer renderer,
    IReporter reporter) : IBvCommand
{
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
    {
        var selected = DependencyScopeSelection.Resolve(settings.Included, settings.Excluded, config.Dependencies, reporter);
        var scopes = DependencyScopeSelection.Narrow(selected, settings.Filters.Count > 0, settings.To is not null);
        var request = new DependencyResolutionRequest { Filters = settings.Filters, To = settings.To, Latest = settings.Latest };
        var inventory = await discovery.DiscoverAsync(scopes, cancellationToken).ConfigureAwait(false);
        var resolution = await resolver.ResolveAsync(inventory, request, cancellationToken).ConfigureAwait(false);
        var pending = resolution.HasPendingWork;
        if (!settings.Check)
        {
            await applier.ApplyPinsAsync(resolution, scopes, cancellationToken).ConfigureAwait(false);

            // OverrideLifecycle needs a restore, which a check run does not run.
            if (scopes.Contains(DependencyScope.Packages))
            {
                await overrides.RunAsync(inventory.Evaluations, resolution.Packages, removed: [], cancellationToken).ConfigureAwait(false);
            }
        }

        // A .NET SDK version that is not installed breaks every later dotnet invocation, the hook included.
        // global.json is therefore written last, and the hook finds the new .NET SDK version in its args alone.
        var hookOutcome = await hookRunner
            .RunHookAsync(
                token => hookArgsFactory.CreateAsync(resolution, settings.Check, token),
                acceptsPendingWork: settings.Check,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (!settings.Check)
        {
            applier.ApplyNetSdk(resolution, scopes);
        }

        renderer.WriteUpdate(resolution, scopes, settings.All, applied: !settings.Check);
        var isStale = pending || hookOutcome == HookOutcome.PendingWork;
        return settings.Check && isStale ? BuildFailedException.DefaultExitCode : 0;
    }
}
