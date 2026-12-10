// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.HomeDirectory;
using Buildvana.Runtime;
using Buildvana.Tool.Utilities;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.SelfUpdate;

/// <summary>
/// Finds and updates the Buildvana versions stated in the MSBuild files, the files of the additional package
/// groups, and the file-based apps of the repository.
/// </summary>
/// <remarks>
/// <para>The updater does not handle the tool manifest and <c>global.json</c>.</para>
/// <para>When <c>buildvana.jsonc</c> cannot be read, the updater warns once, and goes on with the default
/// configuration. It then has no additional package group. It searches for file-based apps under the hooks
/// directory alone.</para>
/// </remarks>
internal sealed class BuildvanaVersionUpdater(
    IHomeDirectoryProvider home,
    Lazy<BuildvanaConfig> config,
    IReporter reporter)
{
    // ResolveScope and ResolveGroups both read the configuration. The Lazy loads it once, so a buildvana.jsonc
    // that cannot be read gives one warning per run.
    private readonly Lazy<BuildvanaConfig> _resolvedConfig = new(() => ResolveConfig(config, reporter));

    /// <summary>
    /// Finds the Buildvana versions stated in the MSBuild files, the files of the additional package groups,
    /// and the file-based apps of the repository.
    /// </summary>
    /// <returns>The Buildvana versions, in the order of <see cref="RepositoryFiles"/>.</returns>
    /// <exception cref="BuildFailedException">A directory or a file could not be read.</exception>
    public IReadOnlyList<BuildvanaVersion> FindVersions()
    {
        var scope = ResolveScope();
        var groups = ResolveGroups();
        var versions = new List<BuildvanaVersion>();

        // MsBuildPackageItemEditor and AppDirectiveEditor read a file as text. An MSBuild evaluation would need
        // Buildvana SDK at the version that the update may be about to change.
        foreach (var relativePath in RepositoryFiles.CreateFinder(home).GetFiles())
        {
            var path = home.GetFullPath(relativePath);
            if (ItemTypesOf(relativePath, groups) is { } itemTypes)
            {
                foreach (var item in MsBuildPackageItemEditor.ReadItems(path, itemTypes))
                {
                    if (BuildvanaFamily.Contains(item.Id))
                    {
                        versions.Add(CreateVersion(relativePath, item.Id, item.VersionText));
                    }
                }
            }
            else if (scope.Contains(relativePath))
            {
                foreach (var directive in AppDirectiveEditor.ReadDirectives(path))
                {
                    if (directive.VersionText is { } versionText && BuildvanaFamily.Contains(directive.Id))
                    {
                        versions.Add(CreateVersion(relativePath, directive.Id, versionText));
                    }
                }
            }
        }

        return versions;
    }

    /// <summary>
    /// Moves the Buildvana versions of the given files to the target version.
    /// </summary>
    /// <remarks>
    /// <para>The method updates every literal Buildvana version in the files of <paramref name="versions"/>,
    /// including a version missing from <paramref name="versions"/>.</para>
    /// </remarks>
    /// <param name="versions">The Buildvana versions returned by <see cref="FindVersions"/>.</param>
    /// <param name="target">The target version.</param>
    /// <returns>One line of the report per element of <paramref name="versions"/>, in the same order.</returns>
    /// <exception cref="BuildFailedException">A file could not be read or written.</exception>
    public IReadOnlyList<string> UpdateVersions(IReadOnlyList<BuildvanaVersion> versions, NuGetVersion target)
    {
        Guard.IsNotNull(versions);
        Guard.IsNotNull(target);
        var groups = ResolveGroups();
        foreach (var file in versions.GroupBy(static p => p.RelativePath))
        {
            var path = home.GetFullPath(file.Key);
            if (ItemTypesOf(file.Key, groups) is { } itemTypes)
            {
                _ = MsBuildPackageItemEditor.RewriteVersions(
                    path,
                    itemTypes,
                    item => BuildvanaFamily.Contains(item.Id) ? VersionTextWriter.Restate(item.VersionText, target) : null);
            }
            else
            {
                _ = AppDirectiveEditor.RewriteVersions(
                    path,
                    (directive, versionText) => BuildvanaFamily.Contains(directive.Id)
                        ? VersionTextWriter.Restate(versionText, target)
                        : null);
            }
        }

        return [.. versions.Select(version => LineFor(version, target))];
    }

    // A file of a group is read for the item name of the group, whatever its extension. MSBuild compares item
    // names without regard to case, and so does the comparison here. A group whose item name is a built-in
    // type therefore adds nothing.
    private static IReadOnlyList<string>? ItemTypesOf(string relativePath, AdditionalGroupMatcher groups)
        => (groups.Match(relativePath)?.Group, IsMsBuildFile(relativePath)) switch {
            (null, false) => null,
            (null, true) => PackageItemTypes.BuiltIn,
            ({ } group, false) => [group.Items],
            ({ } group, true) when PackageItemTypes.BuiltIn.Contains(group.Items, StringComparer.OrdinalIgnoreCase)
                => PackageItemTypes.BuiltIn,
            ({ } group, true) => [.. PackageItemTypes.BuiltIn, group.Items],
        };

    private static bool IsMsBuildFile(string relativePath)
    {
        var extension = Path.GetExtension(relativePath);
        var isSharedFile = string.Equals(extension, ".props", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".targets", StringComparison.OrdinalIgnoreCase);
        return isSharedFile || extension.EndsWith("proj", StringComparison.OrdinalIgnoreCase);
    }

    // The text of a Version child element may have white space around the version, so the parse takes the
    // trimmed text.
    private static BuildvanaVersion CreateVersion(string relativePath, string id, string versionText)
    {
        var version = NuGetVersion.TryParse(versionText.Trim(), out var parsed) ? parsed : null;
        return new BuildvanaVersion(relativePath, id, versionText, version);
    }

    private static string LineFor(BuildvanaVersion version, NuGetVersion target)
    {
        var targetText = target.ToNormalizedString();
        if (version.Version is null)
        {
            return $"{version.Id}: {version.VersionText.Trim()} ({version.RelativePath}, left alone)";
        }

        return VersionComparer.VersionRelease.Equals(version.Version, target)
            ? $"{version.Id}: {targetText} ({version.RelativePath}, unchanged)"
            : $"{version.Id}: {version.Version.ToNormalizedString()} -> {targetText} ({version.RelativePath})";
    }

    // The catch drops the message of the exception on purpose. SelfVersionService loads buildvana.jsonc again
    // at the end of the update, and reports the problems of the file then. The warning here says only what the
    // updater does without the configuration.
    private static BuildvanaConfig ResolveConfig(Lazy<BuildvanaConfig> config, IReporter reporter)
    {
        try
        {
            return config.Value;
        }
        catch (BuildFailedException)
        {
            reporter.Warning(
                "buildvana.jsonc could not be read; file-based apps are searched only under "
                + $"{WellKnownPaths.HooksDirectory}, and Buildvana versions only under the built-in item types.");
            return new BuildvanaConfig();
        }
    }

    private FileBasedAppScope ResolveScope() => FileBasedAppScope.Parse(_resolvedConfig.Value.FileBasedApps);

    private AdditionalGroupMatcher ResolveGroups() => new(_resolvedConfig.Value.Dependencies.AdditionalPackages);
}
