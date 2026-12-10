// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Dependencies;
using Buildvana.Tool.Services.Solution;
using CommunityToolkit.Diagnostics;
using NuGet.Common;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Names the central package pins nothing references any more.
/// </summary>
/// <remarks>
/// <para>The verdict is NuGet's own. A restore runs, and each project's assets file states what that project
/// references directly. A textual scan of the MSBuild files could not answer as much: a reference written
/// through a property or an item transform is one only an evaluation sees.</para>
/// <para>A versionless <c>#:package</c> directive counts as a reference too. It resolves through central
/// package management, so the pin it resolves through is in use.</para>
/// <para>A project with <c>CentralPackageTransitivePinningEnabled</c> set is judged by its whole graph
/// instead. There a pin raises the version of a package nothing references, so a pin binds something as soon
/// as its package is resolved at all.</para>
/// <para>The restore leaves the transitive override files out of the evaluation. Those files hold bv's own
/// references, and a promotion that made a pin look alive would keep it alive for good.</para>
/// <para>That restore rewrites every dependency graph on disk, so the repository is left stating a graph
/// without the overrides. A caller that regenerates them restores again on its own; one that writes nothing
/// asks for the second restore here.</para>
/// </remarks>
internal sealed class OrphanDetector(
    Lazy<SolutionContext> solution,
    IDependencyRestorer restorer,
    IReporter reporter)
{
    /// <summary>
    /// Names the orphaned pins of an inventory.
    /// </summary>
    /// <param name="inventory">What the repository pins.</param>
    /// <param name="restoreOverridesAfterwards"><see langword="true"/> to restore once more with the
    /// transitive override files in the evaluation, so that the graph left on disk is the one the repository
    /// builds against; <see langword="false"/> when the caller restores anyway.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the spawned restore.</param>
    /// <returns>A task whose result is the pins nothing references, in the order the inventory states
    /// them.</returns>
    /// <exception cref="BuildFailedException">The restore failed for a reason of its own, or wrote no
    /// dependency graph.</exception>
    public async Task<IReadOnlyList<VersionDeclaration>> DetectAsync(
        DependencyInventory inventory,
        bool restoreOverridesAfterwards = false,
        CancellationToken cancellationToken = default)
    {
        Guard.IsNotNull(inventory);
        var candidates = inventory.Packages.Where(IsCentralDeclaration).ToArray();
        if (candidates.Length == 0)
        {
            reporter.Detail("The repository states no central package version, so nothing here can be an orphan.");
            return [];
        }

        var projects = ProjectsOf(inventory.Evaluations);
        if (projects.Count == 0)
        {
            reporter.Detail("No project of the solution states where its dependency graph is written, so no reference could be read.");
            return [];
        }

        reporter.Info("Restoring the solution to see which packages its projects reference...");

        // A warning leaves the direct references of a project complete, whatever the repository makes of it.
        var exitCode = await restorer
            .RestoreAsync(solution.Value, suppressTransitiveOverrides: true, disableWarningsAsErrors: true, cancellationToken)
            .ConfigureAwait(false);

        // The exit code is not the verdict: MSBuild can fail a restore that writes every graph, as it does
        // under a configured -warnaserror. What went wrong, if anything did, is in the graphs themselves.
        reporter.Detail($"The restore exited with code {exitCode}.");
        var referenced = new HashSet<string>(inventory.DirectiveReferences, StringComparer.OrdinalIgnoreCase);
        foreach (var (projectFullPath, assetsFilePath) in projects)
        {
            var assets = ProjectAssetsReader.Read(projectFullPath, assetsFilePath);
            EnsureRestored(assets);
            referenced.UnionWith(assets.DirectReferences);

            // Where a project pins transitively, a central pin raises the version of a package the project
            // never references, so what makes such a pin bind something is being in the graph at all.
            if (assets.PinsTransitively)
            {
                referenced.UnionWith(assets.Packages.Select(static package => package.Id));
            }
        }

        var orphans = candidates.Where(declaration => !referenced.Contains(declaration.Id)).ToArray();

        // The restore above rewrote every graph from an evaluation without the override files, and a caller
        // that writes nothing has nothing else to put them back with.
        if (restoreOverridesAfterwards)
        {
            reporter.Info("Restoring the solution again, to leave its dependency graph as the repository builds it...");
            var restoredCode = await restorer
                .RestoreAsync(solution.Value, suppressTransitiveOverrides: false, disableWarningsAsErrors: true, cancellationToken)
                .ConfigureAwait(false);

            // Judged no more than the first one, and for the same reason: a non-zero code here says nothing
            // about the graph this restore wrote.
            reporter.Detail($"The restore exited with code {restoredCode}.");
        }

        return orphans;
    }

    // What a repository pins centrally, whatever file states it: a PackageVersion item is a central pin, and
    // a central pin is the one kind of pin that can be orphaned. A PackageReference is the reference itself,
    // and a directive pin is one too.
    private static bool IsCentralDeclaration(VersionDeclaration declaration)
        => string.Equals(declaration.ItemType, "PackageVersion", StringComparison.OrdinalIgnoreCase);

    // A project is evaluated once per target framework, and one assets file answers for all of them.
    private static IReadOnlyList<(string ProjectFullPath, string AssetsFilePath)> ProjectsOf(
        IReadOnlyList<PackageItemDump> evaluations)
    {
        return [
            .. PackageItemDumps.WithAssetsFile(evaluations)
                .GroupBy(static dump => dump.Evaluation.ProjectFullPath, StringComparer.OrdinalIgnoreCase)
                .Select(static grouped => (grouped.Key, grouped.First().AssetsFilePath)),
        ];
    }

    // Vulnerability data is no concern of orphan detection: what a project references does not depend on it.
    // No audit code stops a prune, whatever its level. NU1900 is one, although it stops the override lifecycle.
    private static void EnsureRestored(ProjectAssets assets)
    {
        foreach (var entry in assets.Logs)
        {
            if (entry is { Level: LogLevel.Error, IsAuditCode: false })
            {
                throw new BuildFailedException(
                    ExitCodes.ExternalProgramFailed,
                    $"The restore of '{assets.ProjectFullPath}' failed: {entry.Code}: {entry.Message}");
            }
        }
    }
}
