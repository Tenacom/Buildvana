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
/// <para>The updater does not handle the Buildvana versions of the tool manifest and of
/// <c>global.json</c>.</para>
/// <para>The updater looks at every file under the home directory, except the files that Git ignores and the
/// directories that a build writes, such as <c>bin</c> and <c>obj</c>.</para>
/// <para>An MSBuild file is a file whose extension is <c>.props</c> or <c>.targets</c>, or ends with
/// <c>proj</c>, as <c>.csproj</c> does. In an MSBuild file, the updater reads the items of the types
/// <c>PackageVersion</c>, <c>GlobalPackageReference</c>, and <c>PackageReference</c>.</para>
/// <para>The <c>dependencies.additionalPackages</c> setting of <c>buildvana.jsonc</c> declares the additional
/// package groups. A group has a <c>files</c> pattern and an item name. A file of two groups belongs to the first
/// of them. In a file of a group, the updater reads the items with the item name of the group, whatever the
/// extension of the file. When a file of a group is also an MSBuild file, the updater reads the items of the
/// three types above too. In a file outside a group, the updater does not read the items with the item name of
/// that group.</para>
/// <para>The updater reads the <c>Version</c> of an item, and never its <c>VersionOverride</c>. A
/// <c>VersionOverride</c> is a decision of its author for one project, so no update moves it.</para>
/// <para>The updater does not evaluate an MSBuild file. A version that an item states as a property reference
/// is therefore not a literal version, and the updater leaves it alone.</para>
/// <para>The updater reads the file-based apps in the scope that <see cref="BuildvanaConfig.FileBasedApps"/>
/// declares. In a file-based app, it reads the <c>#:package</c> and <c>#:sdk</c> directives that have a
/// version. A directive without a version states no Buildvana version.</para>
/// <para>When <c>buildvana.jsonc</c> cannot be read, the updater warns, and goes on with the built-in values.
/// It then searches file-based apps under the hooks directory alone, and reads the item types named above
/// alone. <c>bv self-update</c> is the command that repairs a half-updated repository, so it must run where
/// the running bv cannot read <c>buildvana.jsonc</c>.</para>
/// </remarks>
internal sealed class BuildvanaVersionUpdater(
    IHomeDirectoryProvider home,
    Lazy<BuildvanaConfig> config,
    IReporter reporter)
{
    // ResolveScope and ResolveGroups both read the configuration, and ResolveConfig warns when
    // buildvana.jsonc cannot be read. The Lazy runs ResolveConfig once, so a run warns once.
    private readonly Lazy<BuildvanaConfig> _resolvedConfig = new(() => ResolveConfig(config, reporter));

    /// <summary>
    /// Finds the Buildvana versions stated in the MSBuild files, the files of the additional package groups,
    /// and the file-based apps of the repository.
    /// </summary>
    /// <returns>The Buildvana versions, in the order of the walk of the home directory.</returns>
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
    /// Moves the Buildvana versions of the given files to the target version, and describes what happened to
    /// each given version.
    /// </summary>
    /// <remarks>
    /// <para>In each file that <paramref name="versions"/> names, the method updates every literal Buildvana
    /// version, also one that <paramref name="versions"/> does not hold.</para>
    /// </remarks>
    /// <param name="versions">The Buildvana versions that <see cref="FindVersions"/> returned. They name the
    /// files to update, and each of them gets a line of the result.</param>
    /// <param name="target">The target version.</param>
    /// <returns>One line per element of <paramref name="versions"/>, in the same order. A line says that the
    /// version changed, that it was at the target version already, or that the method left it alone because it
    /// is not a literal version.</returns>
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
