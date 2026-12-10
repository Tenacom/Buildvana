// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Dependencies;
using Buildvana.Tool.Infrastructure;
using Buildvana.Tool.Services.Solution;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Reads the package item dumps of the projects in a solution.
/// </summary>
internal sealed class SolutionPackageItemReader(SolutionTargetRunner runner, IReporter reporter)
{
    private static readonly SolutionTarget<PackageItemDump> Target = new(
        Name: "BV_DumpPackageItems",
        OutputDirectory: CommonPaths.PackageItemDump,
        OutputDirectoryProperty: "BV_PackageItemDumpDirectory",
        ContentDescription: "package item dump",
        TypeInfo: PackageItemDumpJsonContext.Default.PackageItemDump);

    private static readonly Dictionary<string, string> Properties = new() {
        [TransitiveOverrides.SuppressionProperty] = "true",
    };

    /// <summary>
    /// Asynchronously runs MSBuild on every project of a solution, and reads the package item dumps.
    /// </summary>
    /// <param name="solution">The solution to read.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the spawned process.</param>
    /// <returns>One package item dump per evaluation of a project. A multi-targeting project gives one per
    /// target framework. A project that does not use Buildvana SDK gives none.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>MSBuild could not evaluate the solution.</para>
    /// <para>- or -</para>
    /// <para>A package item dump could not be read.</para>
    /// </exception>
    public async Task<IReadOnlyList<PackageItemDump>> ReadAsync(
        SolutionContext solution,
        CancellationToken cancellationToken = default)
    {
        Guard.IsNotNull(solution);
        if (solution.Model.SolutionProjects.Count == 0)
        {
            return [];
        }

        reporter.Info("Reading the solution's package versions...");
        var dumps = await runner.RunAsync(Target, solution, Properties, cancellationToken).ConfigureAwait(false);

        // A project without Buildvana SDK writes no dump, and the run goes on without it.
        // Without the warning, a solution of such projects would read as a repository with no package versions.
        if (dumps.Count == 0)
        {
            reporter.Warning(
                "No project of the solution answered the package item dump, so no package versions were read. "
                + "The version stated in global.json for Buildvana SDK may predate the dump.");
        }

        return dumps;
    }
}
