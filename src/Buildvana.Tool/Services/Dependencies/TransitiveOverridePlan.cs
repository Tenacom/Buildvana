// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the content of every transitive override file at the end of a run.
/// </summary>
internal sealed record TransitiveOverridePlan
{
    /// <summary>
    /// Gets the entries of the <see cref="TransitiveOverrides.CentralFileName"/> file, each with a version.
    /// </summary>
    public required IReadOnlyList<PackageOverride> Central { get; init; }

    /// <summary>
    /// Gets the content of the transitive override file of each project, one entry per project of the solution.
    /// </summary>
    /// <remarks>
    /// <para>A project missing from the list keeps its file as it is.</para>
    /// </remarks>
    public required IReadOnlyList<ProjectOverrides> Projects { get; init; }
}
