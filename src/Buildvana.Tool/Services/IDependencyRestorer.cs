// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Threading;
using System.Threading.Tasks;
using Buildvana.Tool.Services.Solution;

namespace Buildvana.Tool.Services;

/// <summary>
/// Restores the solution for <c>bv dependencies</c>.
/// </summary>
/// <remarks>
/// <para>Each restore runs the NuGet audit again. It never reuses the results of an earlier restore.</para>
/// </remarks>
internal interface IDependencyRestorer
{
    /// <summary>
    /// Asynchronously restores the solution.
    /// </summary>
    /// <param name="solution">The solution to restore.</param>
    /// <param name="suppressTransitiveOverrides"><see langword="true"/> to leave the transitive override
    /// files out of the evaluation; otherwise, <see langword="false"/>.</param>
    /// <param name="disableWarningsAsErrors"><see langword="true"/> to have NuGet report every warning as a
    /// warning; otherwise, <see langword="false"/>. A project that lists <c>TreatWarningsAsErrors</c> or
    /// <c>WarningsAsErrors</c> in <c>TreatAsLocalProperty</c> keeps its own values.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the spawned
    /// <c>dotnet</c> child process.</param>
    /// <returns>A task whose result is the exit code of <c>dotnet restore</c>. A non-zero exit code throws no
    /// exception, because a failed restore may still write every project assets file.</returns>
    Task<int> RestoreAsync(
        SolutionContext solution,
        bool suppressTransitiveOverrides,
        bool disableWarningsAsErrors,
        CancellationToken cancellationToken = default);
}
