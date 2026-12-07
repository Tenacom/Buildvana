// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;

namespace Buildvana.Tool.Services;

/// <summary>
/// The closed list of the Buildvana packages, which are released together at one version: bv, Buildvana SDK,
/// and Buildvana.Runtime. <c>bv self-update</c> moves every Buildvana version it finds to one version. The
/// readers of <c>bv deps</c> leave the ids of the list out, except the <c>bv</c> entry of a tool manifest below
/// the home directory. Both commands use this list.
/// </summary>
/// <remarks>
/// Membership is deliberately a closed list, not a <c>Buildvana.*</c> prefix match: a third-party package
/// under that prefix (e.g. a plugin) must not be forced into lockstep with the family.
/// </remarks>
internal static class BuildvanaFamily
{
    /// <summary>
    /// The ID of bv's own NuGet package, which is also its tool command name.
    /// </summary>
    public const string ToolPackageId = "bv";

    /// <summary>
    /// The ID of the Buildvana SDK package, which is also its MSBuild project SDK name.
    /// </summary>
    public const string SdkPackageId = "Buildvana.Sdk";

    /// <summary>
    /// The ID of the Buildvana.Runtime package, consumed by repository-owned hooks.
    /// </summary>
    public const string RuntimePackageId = "Buildvana.Runtime";

    private static readonly string[] PackageIds = [ToolPackageId, SdkPackageId, RuntimePackageId];

    /// <summary>
    /// Determines whether a package id is the id of a Buildvana package. NuGet package ids are case-insensitive,
    /// and so is this test.
    /// </summary>
    /// <param name="packageId">The package id to test.</param>
    /// <returns><see langword="true"/> if <paramref name="packageId"/> is the id of a Buildvana package;
    /// otherwise, <see langword="false"/>.</returns>
    public static bool Contains(string packageId) => PackageIds.Contains(packageId, StringComparer.OrdinalIgnoreCase);
}
