// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the versions of a package in the package sources.
/// </summary>
/// <remarks>
/// <para><see cref="Knows"/> and <see cref="IsListed"/> compare versions by precedence. For example,
/// <c>13.0</c> finds <c>13.0.0</c>.</para>
/// </remarks>
internal sealed record PackageVersionCatalog
{
    /// <summary>Gets a catalog with no version.</summary>
    public static PackageVersionCatalog Empty { get; } = new() { Listed = [], Unlisted = [] };

    /// <summary>Gets the listed versions.</summary>
    public required IReadOnlyList<NuGetVersion> Listed { get; init; }

    /// <summary>Gets the delisted versions.</summary>
    public required IReadOnlyList<NuGetVersion> Unlisted { get; init; }

    /// <summary>
    /// Determines whether a version is listed or delisted.
    /// </summary>
    /// <param name="version">The version.</param>
    /// <returns><see langword="true"/> if <paramref name="version"/> is listed or delisted; otherwise,
    /// <see langword="false"/>.</returns>
    public bool Knows(NuGetVersion version) => IsListed(version) || Contains(Unlisted, version);

    /// <summary>
    /// Determines whether a version is listed.
    /// </summary>
    /// <param name="version">The version.</param>
    /// <returns><see langword="true"/> if <paramref name="version"/> is listed; otherwise,
    /// <see langword="false"/>.</returns>
    public bool IsListed(NuGetVersion version) => Contains(Listed, version);

    private static bool Contains(IReadOnlyList<NuGetVersion> versions, NuGetVersion version)
        => versions.Any(known => VersionComparer.VersionRelease.Equals(known, version));
}
