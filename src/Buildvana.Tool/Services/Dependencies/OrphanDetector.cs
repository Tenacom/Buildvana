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
/// Finds the orphaned versions of the repository.
/// </summary>
/// <remarks>
/// <para>An orphaned version is a <c>PackageVersion</c> item for a package without a reference. A
/// <c>#:package</c> directive without a version counts as a reference. In a project with
/// <c>CentralPackageTransitivePinningEnabled</c>, every package of the graph counts as referenced.</para>
/// <para>A reference written by a transitive override file does not count.</para>
/// </remarks>
internal sealed class OrphanDetector(
    Lazy<SolutionContext> solution,
    IDependencyRestorer restorer,
    IReporter reporter)
{
    /// <summary>
    /// Asynchronously finds the orphaned versions among the version declarations of an inventory.
    /// </summary>
    /// <param name="inventory">The version declarations of the repository.</param>
    /// <param name="restoreOverridesAfterwards"><see langword="true"/> to restore the solution again with the
    /// transitive override files; otherwise, <see langword="false"/>. Without the second restore, the project
    /// assets files describe the graph without the transitive override files.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the spawned restore.</param>
    /// <returns>A task whose result is the orphaned versions, in the order of the inventory.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The restore wrote no project assets file for a project.</para>
    /// <para>- or -</para>
    /// <para>A project assets file could not be read.</para>
    /// <para>- or -</para>
    /// <para>The restore logged an error without an audit code.</para>
    /// </exception>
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

        // A warning leaves the direct references of a project complete, also where the repository makes it an error.
        var exitCode = await restorer
            .RestoreAsync(solution.Value, suppressTransitiveOverrides: true, disableWarningsAsErrors: true, cancellationToken)
            .ConfigureAwait(false);

        // MSBuild can fail a restore that writes every graph, as under a configured -warnaserror.
        // The detector therefore reads a failure from the log of each assets file, not from the exit code.
        reporter.Detail($"The restore exited with code {exitCode}.");
        var referenced = new HashSet<string>(inventory.DirectiveReferences, StringComparer.OrdinalIgnoreCase);
        foreach (var (projectFullPath, assetsFilePath) in projects)
        {
            var assets = ProjectAssetsReader.Read(projectFullPath, assetsFilePath);
            EnsureRestored(assets);
            referenced.UnionWith(assets.DirectReferences);

            // Under transitive pinning, a central pin also sets the version of a package not referenced by the project.
            // Every package of the graph then counts as referenced.
            if (assets.PinsTransitively)
            {
                referenced.UnionWith(assets.Packages.Select(static package => package.Id));
            }
        }

        var orphans = candidates.Where(declaration => !referenced.Contains(declaration.Id)).ToArray();

        // The first restore wrote every graph without the transitive override files.
        // This restore puts them back in the graph, for a caller that writes no override file.
        if (restoreOverridesAfterwards)
        {
            reporter.Info("Restoring the solution again, to leave its dependency graph as the repository builds it...");
            var restoredCode = await restorer
                .RestoreAsync(solution.Value, suppressTransitiveOverrides: false, disableWarningsAsErrors: true, cancellationToken)
                .ConfigureAwait(false);

            // As for the first restore, a non-zero exit code does not mean that the graph is incomplete.
            reporter.Detail($"The restore exited with code {restoredCode}.");
        }

        return orphans;
    }

    // Only a PackageVersion item can be orphaned.
    // A PackageReference item and a #:package directive are references themselves.
    private static bool IsCentralDeclaration(VersionDeclaration declaration)
        => string.Equals(declaration.ItemType, "PackageVersion", StringComparison.OrdinalIgnoreCase);

    // A project has one evaluation per target framework, and one assets file for all of them.
    private static IReadOnlyList<(string ProjectFullPath, string AssetsFilePath)> ProjectsOf(
        IReadOnlyList<PackageItemDump> evaluations)
    {
        return [
            .. PackageItemDumps.WithAssetsFile(evaluations)
                .GroupBy(static dump => dump.Evaluation.ProjectFullPath, StringComparer.OrdinalIgnoreCase)
                .Select(static grouped => (grouped.Key, grouped.First().AssetsFilePath)),
        ];
    }

    // The references of a project do not depend on vulnerability data, so no audit code stops the detection, at any level.
    // NU1900 is an audit code too, although it stops OverrideLifecycle.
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
