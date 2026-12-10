// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Core;
using Buildvana.Core.Diagnostics;
using Buildvana.Core.HomeDirectory;
using CommunityToolkit.Diagnostics;
using NuGet.Configuration;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Reads the package sources of the repository, and their package source mapping, from the NuGet configuration.
/// </summary>
/// <remarks>
/// <para>The catalog reads the NuGet configuration as a restore in the home directory does. It reads the
/// configuration on the first use of a property or method, and not in the constructor.</para>
/// </remarks>
internal sealed class PackageSourceCatalog
{
    private readonly Lazy<IReadOnlyList<PackageSource>> _sources;
    private readonly Lazy<IReadOnlyList<PackageSource>> _auditSources;
    private readonly Lazy<PackageSourceMapping> _mapping;

    /// <summary>
    /// Initializes a new instance of the <see cref="PackageSourceCatalog"/> class.
    /// </summary>
    /// <param name="home">The provider of the home directory.</param>
    public PackageSourceCatalog(IHomeDirectoryProvider home)
    {
        Guard.IsNotNull(home);
        var settings = new Lazy<ISettings>(() => LoadSettings(home));
        var sources = new Lazy<IReadOnlyList<PackageSource>>(() => [.. SettingsUtility.GetEnabledSources(settings.Value)]);
        _sources = sources;
        _auditSources = new Lazy<IReadOnlyList<PackageSource>>(() => LoadAuditSources(settings.Value, sources.Value));
        _mapping = new Lazy<PackageSourceMapping>(() => PackageSourceMapping.GetPackageSourceMapping(settings.Value));
    }

    /// <summary>
    /// Gets the enabled package sources, in the order of the NuGet configuration.
    /// </summary>
    /// <exception cref="BuildFailedException">The NuGet configuration could not be read.</exception>
    public IReadOnlyList<PackageSource> Sources => _sources.Value;

    /// <summary>
    /// Gets the enabled audit sources, or the enabled package sources when the NuGet configuration enables no audit
    /// source.
    /// </summary>
    /// <exception cref="BuildFailedException">The NuGet configuration could not be read.</exception>
    public IReadOnlyList<PackageSource> AuditSources => _auditSources.Value;

    /// <summary>
    /// Gets the package sources to ask about a package id.
    /// </summary>
    /// <param name="packageId">The package id.</param>
    /// <returns>The enabled package sources mapped to <paramref name="packageId"/> by package source mapping, or
    /// every enabled package source when mapping is off. The list is empty when mapping maps the id to no enabled
    /// source.</returns>
    /// <exception cref="BuildFailedException">The NuGet configuration could not be read.</exception>
    public IReadOnlyList<PackageSource> SourcesFor(string packageId)
    {
        Guard.IsNotNullOrWhiteSpace(packageId);
        if (!_mapping.Value.IsEnabled)
        {
            return Sources;
        }

        var names = _mapping.Value.GetConfiguredPackageSources(packageId);
        if (names.Count == 0)
        {
            return [];
        }

        var mapped = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        return [.. Sources.Where(source => mapped.Contains(source.Name))];
    }

    private static IReadOnlyList<PackageSource> LoadAuditSources(ISettings settings, IReadOnlyList<PackageSource> packageSources)
    {
        try
        {
            var configured = new PackageSourceProvider(settings).LoadAuditSources();
            List<PackageSource> enabled = [.. configured.Where(static source => source.IsEnabled)];
            return enabled.Count > 0 ? enabled : packageSources;
        }
        catch (Exception exception) when (exception is NuGetConfigurationException || exception.IsIORelatedException)
        {
            throw new BuildFailedException($"The NuGet configuration could not be read: {exception.Message}", exception);
        }
    }

    private static ISettings LoadSettings(IHomeDirectoryProvider home)
    {
        try
        {
            return Settings.LoadDefaultSettings(home.HomeDirectory);
        }
        catch (Exception exception) when (exception is NuGetConfigurationException || exception.IsIORelatedException)
        {
            // An I/O failure, such as an unreadable nuget.config, fails the run like a configuration error.
            throw new BuildFailedException($"The NuGet configuration could not be read: {exception.Message}", exception);
        }
    }
}
