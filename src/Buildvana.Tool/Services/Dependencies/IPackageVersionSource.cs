// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Provides the versions of packages from the package sources of the repository.
/// </summary>
internal interface IPackageVersionSource
{
    /// <summary>
    /// Gets the names of the enabled package sources, in the order of the NuGet configuration.
    /// </summary>
    IReadOnlyList<string> Sources { get; }

    /// <summary>
    /// Asynchronously reads the versions of a package from the package sources.
    /// </summary>
    /// <param name="packageId">The package id.</param>
    /// <param name="cancellationToken">A token that, when signalled, abandons the lookup.</param>
    /// <returns>The listed and the delisted versions of the package. Both lists are empty when no package source
    /// has the package.</returns>
    /// <exception cref="BuildFailedException">A package source, or the NuGet configuration, could not be
    /// read.</exception>
    Task<PackageVersionCatalog> GetVersionsAsync(string packageId, CancellationToken cancellationToken = default);
}
