// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using Buildvana.Core.Configuration;
using NuGet.Protocol;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the input of <see cref="OverrideSelector.Select"/>, for one vulnerable package of one project.
/// </summary>
internal sealed record OverrideRequest
{
    /// <summary>Gets the version of the package resolved by the restore of the project.</summary>
    public required NuGetVersion ResolvedVersion { get; init; }

    /// <summary>Gets the versions of the package listed by the package sources, without the delisted ones.</summary>
    public required IReadOnlyCollection<NuGetVersion> Candidates { get; init; }

    /// <summary>Gets the advisories of the package, at every severity.</summary>
    public required IReadOnlyList<PackageAdvisory> Advisories { get; init; }

    /// <summary>Gets the lowest severity reported by the NuGet audit of the project.</summary>
    public required PackageVulnerabilitySeverity AuditLevel { get; init; }

    /// <summary>Gets the effective update policy of the package.</summary>
    public required PackageUpdatePolicy Policy { get; init; }

    /// <summary>
    /// Gets a value indicating whether the project references the package outside the transitive override files.
    /// </summary>
    public bool IsDirectReference { get; init; }

    /// <summary>
    /// Gets the version stated by the <c>PackageVersion</c> item of the package, or <see langword="null"/> for none.
    /// </summary>
    public NuGetVersion? CentralVersion { get; init; }
}
