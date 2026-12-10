// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.Configuration;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the resolution of a version declaration of the <c>sdks</c>, <c>tools</c>, or <c>packages</c>
/// scope.
/// </summary>
/// <remarks>
/// <para><see cref="LatestStable"/> and <see cref="LatestPreview"/> may be outside the effective policy. They are
/// <see langword="null"/> when the run did not compare the pin with the versions of the package sources, as for
/// a stated version.</para>
/// </remarks>
internal sealed record VersionResolution
{
    /// <summary>Gets the version declaration.</summary>
    public required VersionDeclaration Declaration { get; init; }

    /// <summary>Gets the effective policy of the version declaration.</summary>
    public required PackageUpdatePolicy Policy { get; init; }

    /// <summary>Gets the state of the resolution.</summary>
    public required VersionResolutionState State { get; init; }

    /// <summary>
    /// Gets the target version of the pin, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    /// <para>The value is not <see langword="null"/> if, and only if, <see cref="State"/> is
    /// <see cref="VersionResolutionState.Updated"/>.</para>
    /// </remarks>
    public NuGetVersion? Target { get; init; }

    /// <summary>
    /// Gets the highest stable version listed by the package sources, or <see langword="null"/> for none.
    /// </summary>
    public NuGetVersion? LatestStable { get; init; }

    /// <summary>
    /// Gets the highest prerelease version above <see cref="LatestStable"/> listed by the package sources, or
    /// <see langword="null"/> for none.
    /// </summary>
    public NuGetVersion? LatestPreview { get; init; }

    /// <summary>Gets the note written beside the version declaration in the report, or an empty string for none.</summary>
    public string Note { get; init; } = string.Empty;
}
