// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core;
using Buildvana.Tool.Services.Solution;

/// <summary>
/// Implements <see cref="ISolutionContextFactory"/> for a run that must not read the solution.
/// </summary>
/// <remarks>
/// <para><see cref="Create"/> throws, so a run that reads the solution fails. In <c>bv dependencies</c>, only
/// the <c>packages</c> scope reads the solution, with MSBuild.</para>
/// <para><see cref="TryCreate"/> returns <see langword="null"/>, as for a home directory without a solution file.
/// The args of a hook then hold no project, and need no MSBuild.</para>
/// </remarks>
internal sealed class ThrowingSolutionContextFactory : ISolutionContextFactory
{
    /// <summary>
    /// Gets a value indicating whether <see cref="Create"/> was called.
    /// </summary>
    public bool WasAsked { get; private set; }

    /// <inheritdoc/>
    public SolutionContext Create()
    {
        WasAsked = true;
        throw new BuildFailedException("This run was not supposed to read the solution.");
    }

    /// <inheritdoc/>
    public SolutionContext? TryCreate() => null;
}
