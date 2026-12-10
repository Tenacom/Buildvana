// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Core.Dependencies;

/// <summary>
/// Represents a package item of a <see cref="PackageItemDump"/>.
/// </summary>
/// <remarks>
/// <para>A metadatum that is not stated is <see langword="null"/> here, and never an empty string. A stated
/// value keeps the whitespace around it.</para>
/// </remarks>
public sealed record DumpedPackageItem
{
    /// <summary>
    /// Gets the item type: <c>PackageVersion</c>, <c>GlobalPackageReference</c>, or <c>PackageReference</c>.
    /// </summary>
    public required string ItemType { get; init; }

    /// <summary>Gets the identity of the item, which is the package id.</summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets the evaluated <c>Version</c> metadata of the item, or <see langword="null"/> when the item states
    /// none.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    /// Gets the evaluated <c>VersionOverride</c> metadata of the item, or <see langword="null"/> when the item
    /// states none.
    /// </summary>
    public string? VersionOverride { get; init; }

    /// <summary>
    /// Gets the evaluated <c>UpdatePolicy</c> metadata of the item, or <see langword="null"/> when the item
    /// states none.
    /// </summary>
    public string? UpdatePolicy { get; init; }

    /// <summary>
    /// Gets a value indicating whether the <c>IsImplicitlyDefined</c> metadata of the item is <c>true</c>.
    /// </summary>
    public bool IsImplicitlyDefined { get; init; }

    /// <summary>
    /// Gets the full path of the file that declares the item.
    /// </summary>
    public required string DefiningProjectFullPath { get; init; }
}
