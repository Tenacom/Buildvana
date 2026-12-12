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

namespace Buildvana.Tool.Commands;

/// <summary>
/// Writes the report of the version declarations in the selected scopes, with the effective policy of each pin.
/// </summary>
/// <remarks>
/// <para>The command returns 0 whatever the report holds. A note about a pin in the report is no failure.</para>
/// </remarks>
[ImplementsCommand(
    "dependencies show | dependencies | deps show | deps",
    settingsType: typeof(DependenciesSettings),
    usesSdk: true)]
[Description("Show the repository's version declarations and the policy governing each pin.")]
internal sealed class DependenciesShowCommand(
    DependenciesSettings settings,
    BuildvanaConfig config,
    DependencyDiscovery discovery,
    SidecarReader sidecars,
    DependencyReportRenderer renderer,
    IReporter reporter) : IBvCommand
{
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
    {
        var scopes = DependencyScopeSelection.Resolve(settings.Included, settings.Excluded, config.Dependencies, reporter);
        var inventory = await discovery.DiscoverAsync(scopes, cancellationToken).ConfigureAwait(false);
        renderer.Write(inventory, scopes);

        // Transitive overrides belong to the packages scope, so a run without that scope does not list them.
        if (scopes.Contains(DependencyScope.Packages))
        {
            renderer.WriteOverrides(sidecars.Read());
        }

        return ExitCodes.Success;
    }
}
