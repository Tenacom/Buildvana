// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the selection of a target version for a pin by <see cref="UpdatePolicyEngine"/>.
/// </summary>
/// <remarks>
/// <para><see cref="LatestStable"/> and <see cref="LatestPreview"/> may be outside the update policy.</para>
/// </remarks>
internal sealed record TargetSelection
{
    /// <summary>Gets the outcome of the selection.</summary>
    public required TargetSelectionOutcome Outcome { get; init; }

    /// <summary>
    /// Gets the target version of the pin, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    /// <para>The value is not <see langword="null"/> if, and only if, <see cref="Outcome"/> is
    /// <see cref="TargetSelectionOutcome.Update"/>.</para>
    /// </remarks>
    public NuGetVersion? Target { get; init; }

    /// <summary>
    /// Gets the highest stable candidate, or <see langword="null"/> for none.
    /// </summary>
    public NuGetVersion? LatestStable { get; init; }

    /// <summary>
    /// Gets the highest prerelease candidate above <see cref="LatestStable"/>, or <see langword="null"/> for none.
    /// </summary>
    public NuGetVersion? LatestPreview { get; init; }
}
