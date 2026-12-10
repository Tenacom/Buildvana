// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the content of the project assets file of one project.
/// </summary>
internal sealed record ProjectAssets
{
    /// <summary>Gets the full path of the project.</summary>
    public required string ProjectFullPath { get; init; }

    /// <summary>Gets the packages resolved by the restore, once per target graph.</summary>
    public required IReadOnlyList<ResolvedPackage> Packages { get; init; }

    /// <summary>Gets the ids of the packages referenced by the project, in any target framework.</summary>
    /// <remarks>
    /// <para>The list has no duplicates and no particular order. It includes the references written by the
    /// transitive override files, unless the restore left those files out.</para>
    /// </remarks>
    public required IReadOnlyList<string> DirectReferences { get; init; }

    /// <summary>Gets a value indicating whether the project enables transitive pinning.</summary>
    /// <remarks>
    /// <para>The value comes from <c>CentralPackageTransitivePinningEnabled</c>. When it is
    /// <see langword="true"/>, a <c>PackageVersion</c> item also sets the version of a transitive
    /// dependency.</para>
    /// </remarks>
    public required bool PinsTransitively { get; init; }

    /// <summary>Gets the log entries of the restore, in the order of the log.</summary>
    public required IReadOnlyList<AssetsLogEntry> Logs { get; init; }
}
