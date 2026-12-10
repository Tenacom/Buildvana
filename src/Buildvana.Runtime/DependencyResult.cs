// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the result of a <c>bv dependencies</c> run for one version declaration.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record DependencyResult
{
    /// <summary>
    /// Gets the package id, or <see langword="null"/> for the .NET SDK.
    /// </summary>
    public string? Id { get; init; }

    /// <summary>
    /// Gets the path of the declaring file, relative to the home directory, with forward slashes.
    /// </summary>
    public required string DeclaringFile { get; init; }

    /// <summary>Gets the version text stated in <see cref="DeclaringFile"/> before the run.</summary>
    public required string CurrentVersion { get; init; }

    /// <summary>
    /// Gets the target version, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    /// <para>The value is not <see langword="null"/> if, and only if, <see cref="State"/> is
    /// <see cref="DependencyResultState.Updated"/>.</para>
    /// </remarks>
    public string? Target { get; init; }

    /// <summary>Gets the result of the run for the version declaration.</summary>
    public required DependencyResultState State { get; init; }

    /// <summary>
    /// Gets the highest stable version available, whatever the policy, or <see langword="null"/> when the run
    /// found none.
    /// </summary>
    public string? LatestStable { get; init; }

    /// <summary>
    /// Gets the highest prerelease version above <see cref="LatestStable"/>, or <see langword="null"/> when the
    /// run found none.
    /// </summary>
    public string? LatestPreview { get; init; }

    /// <summary>
    /// Gets the effective policy of the version declaration, as a policy string (see
    /// <see cref="DependencyScopesConfig"/>).
    /// </summary>
    public required string Policy { get; init; }
}
