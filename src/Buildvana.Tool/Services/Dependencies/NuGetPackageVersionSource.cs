// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Diagnostics;
using CommunityToolkit.Diagnostics;
using NuGet.Configuration;
using NuGet.Credentials;
using NuGet.Protocol;
using NuGet.Protocol.Core.Types;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Reads the versions of packages from the package sources of the repository, with the NuGet client libraries.
/// </summary>
/// <remarks>
/// <para>An instance asks the package sources once per package id, and keeps the answer.</para>
/// <para>The lists of a <see cref="PackageVersionCatalog"/> are in ascending order of precedence, with no
/// version twice. A version listed by one source and delisted by another is listed.</para>
/// </remarks>
internal sealed class NuGetPackageVersionSource : IPackageVersionSource, IDisposable
{
    private readonly PackageSourceCatalog _catalog;
    private readonly NuGetReporterLogger _logger;
    private readonly SourceCacheContext _cacheContext;
    private readonly Dictionary<string, PackageVersionCatalog> _known = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SourceRepository> _repositories = new(StringComparer.OrdinalIgnoreCase);
    private bool _credentialsReady;

    /// <summary>
    /// Initializes a new instance of the <see cref="NuGetPackageVersionSource"/> class.
    /// </summary>
    /// <param name="catalog">The package sources to read.</param>
    /// <param name="reporter">The reporter for the messages of the NuGet client libraries.</param>
    public NuGetPackageVersionSource(PackageSourceCatalog catalog, IReporter reporter)
    {
        Guard.IsNotNull(catalog);
        Guard.IsNotNull(reporter);
        _catalog = catalog;
        _logger = new NuGetReporterLogger(reporter);

        // An answer from the HTTP cache could miss the latest versions.
        // The run asks once per package id, so a request to the source costs little.
        _cacheContext = new SourceCacheContext { NoCache = true };
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> Sources => [.. _catalog.Sources.Select(static source => source.Name)];

    /// <inheritdoc/>
    public async Task<PackageVersionCatalog> GetVersionsAsync(string packageId, CancellationToken cancellationToken = default)
    {
        Guard.IsNotNullOrWhiteSpace(packageId);
        if (_known.TryGetValue(packageId, out var known))
        {
            return known;
        }

        var listed = new HashSet<NuGetVersion>(VersionComparer.VersionRelease);
        var unlisted = new HashSet<NuGetVersion>(VersionComparer.VersionRelease);
        foreach (var source in _catalog.SourcesFor(packageId))
        {
            var metadata = await ReadMetadataAsync(source, packageId, cancellationToken).ConfigureAwait(false);
            foreach (var package in metadata)
            {
                _ = (package.IsListed ? listed : unlisted).Add(package.Identity.Version);
            }
        }

        // A version one source lists and another has delisted is a version a restore would take.
        unlisted.ExceptWith(listed);
        var catalog = new PackageVersionCatalog { Listed = Ordered(listed), Unlisted = Ordered(unlisted) };
        _known[packageId] = catalog;
        return catalog;
    }

    /// <inheritdoc cref="IDisposable.Dispose"/>
    public void Dispose() => _cacheContext.Dispose();

    private static IReadOnlyList<NuGetVersion> Ordered(HashSet<NuGetVersion> versions)
        => [.. versions.OrderBy(static version => version, VersionComparer.VersionRelease)];

    private async Task<IEnumerable<IPackageSearchMetadata>> ReadMetadataAsync(
        PackageSource source,
        string packageId,
        CancellationToken cancellationToken)
    {
        try
        {
            var repository = GetRepository(source);
            var resource = await repository.GetResourceAsync<PackageMetadataResource>(cancellationToken).ConfigureAwait(false);
            BuildFailedException.ThrowIf(
                resource is null,
                $"Package source '{source.Name}' cannot be asked what versions of a package it has.");
            return await resource.GetMetadataAsync(
                packageId,
                includePrerelease: true,
                includeUnlisted: true,
                _cacheContext,
                _logger,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is NuGetProtocolException || exception.IsIORelatedException)
        {
            // An I/O failure, such as an unreadable cache directory, fails the run like a protocol failure.
            throw new BuildFailedException(
                $"Package source '{source.Name}' could not be asked about {packageId}: {exception.Message}",
                exception);
        }
    }

    private SourceRepository GetRepository(PackageSource source)
    {
        // The credential providers run non-interactively, because a prompt would stop a CI run.
        // The credential service is process-wide state, so it is set up once, for the first HTTP source.
        if (source.IsHttp && !_credentialsReady)
        {
            DefaultCredentialServiceUtility.SetupDefaultCredentialService(_logger, nonInteractive: true);
            _credentialsReady = true;
        }

        if (!_repositories.TryGetValue(source.Name, out var repository))
        {
            repository = Repository.Factory.GetCoreV3(source);
            _repositories[source.Name] = repository;
        }

        return repository;
    }
}
