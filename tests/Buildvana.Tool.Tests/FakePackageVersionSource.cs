// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Tool.Services.Dependencies;
using NuGet.Versioning;

/// <summary>
/// Provides scripted package versions, and records the package ids asked about.
/// </summary>
internal sealed class FakePackageVersionSource : IPackageVersionSource
{
    private readonly Dictionary<string, PackageVersionCatalog> _catalogs = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the names of the package sources.</summary>
    public IReadOnlyList<string> Sources { get; init; } = ["local"];

    /// <summary>Gets the package ids asked about, in order.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>
    /// Sets the versions of a package.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="listed">The listed versions.</param>
    /// <param name="unlisted">The delisted versions, or <see langword="null"/> for none.</param>
    /// <returns>This instance.</returns>
    public FakePackageVersionSource Knows(string id, string[] listed, string[]? unlisted = null)
    {
        _catalogs[id] = new PackageVersionCatalog {
            Listed = [.. listed.Select(NuGetVersion.Parse)],
            Unlisted = [.. (unlisted ?? []).Select(NuGetVersion.Parse)],
        };

        return this;
    }

    /// <inheritdoc/>
    public Task<PackageVersionCatalog> GetVersionsAsync(string packageId, CancellationToken cancellationToken = default)
    {
        Asked.Add(packageId);
        return Task.FromResult(_catalogs.TryGetValue(packageId, out var catalog) ? catalog : PackageVersionCatalog.Empty);
    }
}
