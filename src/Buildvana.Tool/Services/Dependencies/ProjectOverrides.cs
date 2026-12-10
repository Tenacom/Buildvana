// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the content of the transitive override file of one project.
/// </summary>
internal sealed record ProjectOverrides
{
    /// <summary>Gets the full path of the project.</summary>
    public required string ProjectFullPath { get; init; }

    /// <summary>Gets the package references to write in the transitive override file of the project.</summary>
    /// <remarks>
    /// <para>An empty list leaves the project without a transitive override file.</para>
    /// </remarks>
    public required IReadOnlyList<PackageOverride> Promotions { get; init; }
}
