// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;

namespace Buildvana.Core.Dependencies;

/// <summary>
/// Represents the package items of one evaluation of a project, as written by Buildvana SDK for <c>bv</c>.
/// </summary>
/// <remarks>
/// <para>A multi-targeting project gives one instance per target framework. An item with a condition on the
/// target framework appears only in the instances of the matching frameworks.</para>
/// </remarks>
public sealed record PackageItemDump
{
    /// <summary>Gets the full path of the evaluated project.</summary>
    public required string ProjectFullPath { get; init; }

    /// <summary>
    /// Gets the target framework of the evaluation, or <see langword="null"/> for a project without one.
    /// </summary>
    public string? TargetFramework { get; init; }

    /// <summary>
    /// Gets a value indicating whether the <c>ManagePackageVersionsCentrally</c> property of the project is
    /// <c>true</c>.
    /// </summary>
    public bool ManagePackageVersionsCentrally { get; init; }

    /// <summary>
    /// Gets the evaluated <c>ProjectAssetsFile</c> property, or <see langword="null"/> when the evaluation
    /// states none.
    /// </summary>
    public string? ProjectAssetsFile { get; init; }

    /// <summary>
    /// Gets the evaluated <c>NuGetAuditLevel</c> property, or <see langword="null"/> when the evaluation states
    /// none.
    /// </summary>
    public string? NuGetAuditLevel { get; init; }

    /// <summary>Gets the package items of the evaluation, grouped by item type.</summary>
    /// <remarks>
    /// <para>Each group keeps the evaluation order. The list includes the implicitly defined items.</para>
    /// </remarks>
    public IReadOnlyList<DumpedPackageItem> Items { get; init; } = [];
}
