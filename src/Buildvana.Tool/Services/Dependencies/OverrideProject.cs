// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Core.Dependencies;
using Buildvana.Core.HomeDirectory;
using CommunityToolkit.Diagnostics;
using NuGet.Protocol;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents a project of the solution, with the facts needed by <see cref="OverrideLifecycle"/>.
/// </summary>
internal sealed record OverrideProject
{
    /// <summary>Gets the full path of the project.</summary>
    public required string ProjectFullPath { get; init; }

    /// <summary>Gets the full path of the project assets file.</summary>
    public required string AssetsFilePath { get; init; }

    /// <summary>Gets the lowest severity reported by the NuGet audit of the project.</summary>
    public required PackageVulnerabilitySeverity AuditLevel { get; init; }

    /// <summary>Gets a value indicating whether the project uses central package management.</summary>
    public required bool ManagesVersionsCentrally { get; init; }

    /// <summary>
    /// Gets the version stated by the <c>PackageVersion</c> item of each package, by package id.
    /// </summary>
    /// <remarks>
    /// <para>A pin moved by the run has its target version. A version declaration removed by the run has no
    /// entry. A version range has no entry either.</para>
    /// <para>The dictionary is empty for a project without central package management.</para>
    /// </remarks>
    public required IReadOnlyDictionary<string, NuGetVersion> CentralVersions { get; init; }

    /// <summary>
    /// Creates one instance per project of the solution, from the package item dumps of its evaluations.
    /// </summary>
    /// <param name="home">The provider of the home directory.</param>
    /// <param name="evaluations">The package item dumps of the solution, one per evaluation of a project.</param>
    /// <param name="packages">The resolutions of the version declarations of the packages. A pin that moves
    /// counts at its target version.</param>
    /// <param name="removed">The version declarations removed by the run. The package item dumps still hold
    /// them, because they predate the run.</param>
    /// <returns>One instance per project, ordered by project path. A project without a <c>ProjectAssetsFile</c>
    /// in its package item dumps is left out.</returns>
    public static IReadOnlyList<OverrideProject> Create(
        IHomeDirectoryProvider home,
        IReadOnlyList<PackageItemDump> evaluations,
        IReadOnlyList<VersionResolution> packages,
        IReadOnlyList<VersionDeclaration> removed)
    {
        Guard.IsNotNull(home);
        Guard.IsNotNull(evaluations);
        Guard.IsNotNull(packages);
        Guard.IsNotNull(removed);
        var moved = MovedCentralPins(packages);
        var gone = RemovedCentralDeclarations(removed);
        return [
            .. PackageItemDumps.WithAssetsFile(evaluations)
                .GroupBy(static dump => dump.Evaluation.ProjectFullPath, StringComparer.OrdinalIgnoreCase)
                .Select(grouped => Fold(home, grouped, moved, gone))
                .OrderBy(static project => project.ProjectFullPath, StringComparer.Ordinal),
        ];
    }

    // Indexes the moved central pins by declaring file, as PackageDeclarationWriter does.
    // Two files may each have a pin of one package at one version, and only one of the pins may move.
    private static Dictionary<string, Dictionary<DeclarationKey, NuGetVersion>> MovedCentralPins(
        IReadOnlyList<VersionResolution> packages)
    {
        var central = DeclarationWriting.Moving(packages)
            .Where(static move => string.Equals(move.Pin.ItemType, "PackageVersion", StringComparison.Ordinal))
            .GroupBy(static move => move.Pin.DeclaringFile, StringComparer.Ordinal);

        // A loop, because ToDictionary with TargetsOf as a method group crashes the overload resolution of ReSharper.
        // inspectcode then reports the whole file as unresolvable.
        var moved = new Dictionary<string, Dictionary<DeclarationKey, NuGetVersion>>(StringComparer.Ordinal);
        foreach (var file in central)
        {
            moved[file.Key] = DeclarationWriting.TargetsOf(file);
        }

        return moved;
    }

    // Indexes the central version declarations removed by the run, by declaring file, as MovedCentralPins does.
    // The evaluations still state them.
    private static Dictionary<string, HashSet<DeclarationKey>> RemovedCentralDeclarations(
        IReadOnlyList<VersionDeclaration> removed)
    {
        var central = removed
            .Where(static declaration => string.Equals(declaration.ItemType, "PackageVersion", StringComparison.OrdinalIgnoreCase))
            .GroupBy(static declaration => declaration.DeclaringFile, StringComparer.Ordinal);

        var gone = new Dictionary<string, HashSet<DeclarationKey>>(StringComparer.Ordinal);
        foreach (var file in central)
        {
            gone[file.Key] = DeclarationWriting.KeysOf(file);
        }

        return gone;
    }

    // Where the evaluations of one project disagree, the lower audit level and the lower central version win.
    // The lower audit level reports more findings. The lower central version blocks more promotions.
    private static OverrideProject Fold(
        IHomeDirectoryProvider home,
        IGrouping<string, (PackageItemDump Evaluation, string AssetsFilePath)> evaluations,
        Dictionary<string, Dictionary<DeclarationKey, NuGetVersion>> moved,
        Dictionary<string, HashSet<DeclarationKey>> gone)
    {
        var centralVersions = new Dictionary<string, NuGetVersion>(StringComparer.OrdinalIgnoreCase);
        var auditLevel = PackageVulnerabilitySeverity.Critical;
        var managesCentrally = false;
        foreach (var (evaluation, _) in evaluations)
        {
            managesCentrally |= evaluation.ManagePackageVersionsCentrally;
            auditLevel = (PackageVulnerabilitySeverity)Math.Min((int)auditLevel, (int)AuditLevelOf(evaluation));
            AddCentralVersions(home, centralVersions, evaluation, moved, gone);
        }

        return new OverrideProject {
            ProjectFullPath = evaluations.Key,
            AssetsFilePath = evaluations.First().AssetsFilePath,
            AuditLevel = auditLevel,
            ManagesVersionsCentrally = managesCentrally,
            CentralVersions = managesCentrally ? centralVersions : new Dictionary<string, NuGetVersion>(StringComparer.OrdinalIgnoreCase),
        };
    }

    // NuGet reads NuGetAuditLevel as the name of a severity from low to critical, and falls back to low.
    // Enum.TryParse also accepts a number and Unknown, so the method rejects both.
    private static PackageVulnerabilitySeverity AuditLevelOf(PackageItemDump evaluation)
    {
        var stated = evaluation.NuGetAuditLevel?.Trim() ?? string.Empty;
        var isName = stated.Length > 0 && stated.All(char.IsAsciiLetter);
        return isName && Enum.TryParse<PackageVulnerabilitySeverity>(stated, ignoreCase: true, out var level) && level >= 0
            ? level
            : PackageVulnerabilitySeverity.Low;
    }

    // An item without a plain version gives no version to compare.
    // The method skips it, and the package then has no central version.
    private static void AddCentralVersions(
        IHomeDirectoryProvider home,
        Dictionary<string, NuGetVersion> versions,
        PackageItemDump evaluation,
        Dictionary<string, Dictionary<DeclarationKey, NuGetVersion>> moved,
        Dictionary<string, HashSet<DeclarationKey>> gone)
    {
        foreach (var item in evaluation.Items)
        {
            if (!string.Equals(item.ItemType, "PackageVersion", StringComparison.Ordinal))
            {
                continue;
            }

            var versionText = EvaluatedMetadata.Stated(item.Version);
            if (versionText is null || !NuGetVersion.TryParse(versionText, out var stated))
            {
                continue;
            }

            // The evaluation predates the run, so it still states a pin removed by the run.
            // An override may give that package a version of its own.
            if (WasRemoved(home, gone, item, versionText))
            {
                continue;
            }

            var effective = MovedTo(home, moved, item, versionText) ?? stated;
            var isLower = !versions.TryGetValue(item.Id, out var known) || VersionComparer.VersionRelease.Compare(effective, known) < 0;
            if (isLower)
            {
                versions[item.Id] = effective;
            }
        }
    }

    // An item declared outside the home directory is no pin, so the run did not remove it.
    private static bool WasRemoved(
        IHomeDirectoryProvider home,
        Dictionary<string, HashSet<DeclarationKey>> gone,
        DumpedPackageItem item,
        string versionText)
    {
        if (!home.TryGetRelativePath(item.DefiningProjectFullPath, out var declaringFile))
        {
            return false;
        }

        return gone.TryGetValue(declaringFile, out var keys) && DeclarationWriting.Names(keys, item.ItemType, item.Id, versionText);
    }

    // Returns the target version of a moved pin, or null for an item that did not move.
    // An item declared outside the home directory is no pin, so it did not move.
    private static NuGetVersion? MovedTo(
        IHomeDirectoryProvider home,
        Dictionary<string, Dictionary<DeclarationKey, NuGetVersion>> moved,
        DumpedPackageItem item,
        string versionText)
    {
        if (!home.TryGetRelativePath(item.DefiningProjectFullPath, out var declaringFile))
        {
            return null;
        }

        return moved.TryGetValue(declaringFile, out var targets)
            ? DeclarationWriting.TargetOf(targets, item.ItemType, item.Id, versionText)
            : null;
    }
}
