// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents a set of security advisories, indexed by package id.
/// </summary>
internal sealed class AdvisoryIndex
{
    private readonly Dictionary<string, IReadOnlyList<PackageAdvisory>> _advisories;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdvisoryIndex"/> class.
    /// </summary>
    /// <param name="advisories">The advisories, each with the id of the covered package, in any order.</param>
    public AdvisoryIndex(IReadOnlyList<(string PackageId, PackageAdvisory Advisory)> advisories)
    {
        Guard.IsNotNull(advisories);
        _advisories = advisories
            .GroupBy(static entry => entry.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                static group => group.Key,
                static group => (IReadOnlyList<PackageAdvisory>)[.. group.Select(static entry => entry.Advisory)],
                StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Gets an index without advisories.
    /// </summary>
    public static AdvisoryIndex Empty { get; } = new([]);

    /// <summary>
    /// Gets the advisories of a package.
    /// </summary>
    /// <param name="packageId">The package id, compared without regard to case.</param>
    /// <returns>The advisories of the package, or an empty list for none.</returns>
    public IReadOnlyList<PackageAdvisory> For(string packageId)
    {
        Guard.IsNotNullOrWhiteSpace(packageId);
        return _advisories.TryGetValue(packageId, out var advisories) ? advisories : [];
    }
}
