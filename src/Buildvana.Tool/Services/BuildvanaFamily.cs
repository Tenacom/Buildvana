// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;

namespace Buildvana.Tool.Services;

/// <summary>
/// Provides the package ids of the Buildvana family.
/// </summary>
/// <remarks>
/// <para>A package whose id starts with <c>Buildvana.</c> is not a Buildvana package, unless this class lists
/// its id.</para>
/// </remarks>
internal static class BuildvanaFamily
{
    /// <summary>
    /// Represents the package id of bv, which is also the name of its tool command.
    /// </summary>
    public const string ToolPackageId = "bv";

    /// <summary>
    /// Represents the package id of Buildvana SDK, which is also its name as an MSBuild project SDK.
    /// </summary>
    public const string SdkPackageId = "Buildvana.Sdk";

    /// <summary>
    /// Represents the package id of <c>Buildvana.Runtime</c>.
    /// </summary>
    public const string RuntimePackageId = "Buildvana.Runtime";

    private static readonly string[] PackageIds = [ToolPackageId, SdkPackageId, RuntimePackageId];

    /// <summary>
    /// Determines whether a package id is the id of a Buildvana package.
    /// </summary>
    /// <param name="packageId">The package id to test, compared without regard to case.</param>
    /// <returns><see langword="true"/> if <paramref name="packageId"/> is the id of a Buildvana package;
    /// otherwise, <see langword="false"/>.</returns>
    public static bool Contains(string packageId) => PackageIds.Contains(packageId, StringComparer.OrdinalIgnoreCase);
}
