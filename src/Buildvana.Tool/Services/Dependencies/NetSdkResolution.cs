// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.Configuration;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the resolution of the .NET SDK baseline.
/// </summary>
/// <remarks>
/// <para><see cref="LatestStable"/> and <see cref="LatestPreview"/> may be outside the update policy. They are
/// <see langword="null"/> when the run did not compare the baseline with the releases of the .NET release index,
/// as for a stated version.</para>
/// </remarks>
internal sealed record NetSdkResolution
{
    /// <summary>Gets the .NET SDK baseline.</summary>
    public required NetSdkBaseline Baseline { get; init; }

    /// <summary>Gets the update policy of the <c>netsdk</c> scope.</summary>
    public required NetSdkUpdatePolicy Policy { get; init; }

    /// <summary>Gets the state of the resolution.</summary>
    public required VersionResolutionState State { get; init; }

    /// <summary>
    /// Gets a value indicating whether an apply run writes <c>sdk.allowPrerelease</c> to match the update policy.
    /// </summary>
    public required bool WritesAllowPrerelease { get; init; }

    /// <summary>
    /// Gets the target version of the baseline, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    /// <para>The value is not <see langword="null"/> if, and only if, <see cref="State"/> is
    /// <see cref="VersionResolutionState.Updated"/>.</para>
    /// </remarks>
    public NuGetVersion? Target { get; init; }

    /// <summary>Gets the highest stable .NET SDK version in the .NET release index, or <see langword="null"/> for none.</summary>
    public NuGetVersion? LatestStable { get; init; }

    /// <summary>
    /// Gets the highest prerelease .NET SDK version above <see cref="LatestStable"/> in the .NET release index, or
    /// <see langword="null"/> for none.
    /// </summary>
    public NuGetVersion? LatestPreview { get; init; }

    /// <summary>
    /// Gets the note written beside the baseline in the report, or an empty string for none.
    /// </summary>
    /// <remarks>
    /// <para>The note leaves out a write of <c>sdk.allowPrerelease</c>. <see cref="WritesAllowPrerelease"/> states
    /// that write.</para>
    /// </remarks>
    public string Note { get; init; } = string.Empty;
}
