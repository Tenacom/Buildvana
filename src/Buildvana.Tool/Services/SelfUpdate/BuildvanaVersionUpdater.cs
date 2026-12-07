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
/// Finds and updates the Buildvana versions that the MSBuild files and the file-based apps of the repository
/// state.
/// </summary>
/// <remarks>
/// <para>The updater does not handle the Buildvana versions of the tool manifest and of
/// <c>global.json</c>.</para>
/// <para>The updater looks at every file under the home directory, except the files that Git ignores and the
/// directories that a build writes, such as <c>bin</c> and <c>obj</c>.</para>
/// <para>An MSBuild file is a file whose extension is <c>.props</c> or <c>.targets</c>, or ends with
/// <c>proj</c>, as <c>.csproj</c> does. In an MSBuild file, the updater reads the items of the types
/// <c>PackageVersion</c>, <c>GlobalPackageReference</c>, and <c>PackageReference</c>. It also reads the items
/// of every group that <c>dependencies.additionalPackages</c> declares in <c>buildvana.jsonc</c>, by the item
/// name of the group.</para>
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
    // ResolveScope and ResolveItemTypes both read the configuration, and ResolveConfig warns when
    // buildvana.jsonc cannot be read. The Lazy runs ResolveConfig once, so a run warns once.
    private readonly Lazy<BuildvanaConfig> _resolvedConfig = new(() => ResolveConfig(config, reporter));

    /// <summary>
    /// Finds the Buildvana versions that the MSBuild files and the file-based apps of the repository state.
    /// </summary>
    /// <returns>The Buildvana versions, in the order of the walk of the home directory.</returns>
    /// <exception cref="BuildFailedException">A directory or a file could not be read.</exception>
    public IReadOnlyList<BuildvanaVersion> FindVersions()
    {
        var scope = ResolveScope();
        var itemTypes = ResolveItemTypes();
        var versions = new List<BuildvanaVersion>();

        // MsBuildPinEditor and AppDirectiveEditor read a file as text. An MSBuild evaluation would need
        // Buildvana SDK at the version that the update may be about to change.
        foreach (var relativePath in RepositoryFiles.CreateFinder(home).GetFiles())
        {
            var path = home.GetFullPath(relativePath);
            if (IsMsBuildFile(relativePath))
            {
                foreach (var pin in MsBuildPinEditor.ReadPins(path, itemTypes))
                {
                    if (BuildvanaFamily.Contains(pin.Id))
                    {
                        versions.Add(CreateVersion(relativePath, pin.Id, pin.VersionText));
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
        var itemTypes = ResolveItemTypes();
        foreach (var group in versions.GroupBy(static p => p.RelativePath))
        {
            var path = home.GetFullPath(group.Key);
            if (IsMsBuildFile(group.Key))
            {
                _ = MsBuildPinEditor.RewritePins(
                    path,
                    itemTypes,
                    pin => BuildvanaFamily.Contains(pin.Id) ? PinVersionText.Restate(pin.VersionText, target) : null);
            }
            else
            {
                _ = AppDirectiveEditor.RewriteVersions(
                    path,
                    (directive, versionText) => BuildvanaFamily.Contains(directive.Id)
                        ? PinVersionText.Restate(versionText, target)
                        : null);
            }
        }

        return [.. versions.Select(version => LineFor(version, target))];
    }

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
                "The configuration file could not be read; file-based apps are searched only under "
                + $"{WellKnownPaths.HooksDirectory}, and package pins only under the built-in item types.");
            return new BuildvanaConfig();
        }
    }

    private FileBasedAppScope ResolveScope() => FileBasedAppScope.Parse(_resolvedConfig.Value.FileBasedApps);

    // MSBuild compares item names without regard to case, and so does the comparison here. A group whose item
    // name is a built-in type therefore adds nothing.
    private IReadOnlyList<string> ResolveItemTypes()
    {
        var groups = _resolvedConfig.Value.Dependencies.AdditionalPackages;
        if (groups.Count == 0)
        {
            return PackageItemTypes.BuiltIn;
        }

        var itemTypes = new List<string>(PackageItemTypes.BuiltIn);
        foreach (var group in groups)
        {
            if (!itemTypes.Contains(group.Items, StringComparer.OrdinalIgnoreCase))
            {
                itemTypes.Add(group.Items);
            }
        }

        return [.. itemTypes];
    }
}
