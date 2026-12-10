// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Tool.Services;
using Buildvana.Tool.Services.Solution;

/// <summary>
/// Implements <see cref="IDependencyRestorer"/> with a callback of the test, instead of <c>dotnet restore</c>.
/// </summary>
internal sealed class FakeDependencyRestorer : IDependencyRestorer
{
    /// <summary>
    /// Gets or sets the callback that runs at each restore.
    /// </summary>
    /// <remarks>
    /// <para>The argument of the callback is the value of <c>suppressTransitiveOverrides</c>. The callback can
    /// write the project assets files for the next read. Its result is the exit code of the restore.</para>
    /// </remarks>
    public Func<bool, int> OnRestore { get; set; } = static _ => 0;

    /// <summary>
    /// Gets the Boolean arguments of each restore, in the order of the calls.
    /// </summary>
    public List<(bool SuppressTransitiveOverrides, bool DisableWarningsAsErrors)> Restores { get; } = [];

    /// <inheritdoc/>
    public Task<int> RestoreAsync(
        SolutionContext solution,
        bool suppressTransitiveOverrides,
        bool disableWarningsAsErrors,
        CancellationToken cancellationToken = default)
    {
        Restores.Add((suppressTransitiveOverrides, disableWarningsAsErrors));
        return Task.FromResult(OnRestore(suppressTransitiveOverrides));
    }
}
