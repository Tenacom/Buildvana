// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;
using Spectre.Console;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Writes the reports of the subcommands of <c>bv dependencies</c>.
/// </summary>
/// <remarks>
/// <para>The reports go to the console at every verbosity.</para>
/// </remarks>
internal sealed class DependencyReportRenderer(IAnsiConsole console, EffectivePolicyResolver policies)
{
    private const string NetSdkName = "(the .NET SDK)";

    private const string ChangeMarker = "> ";
    private const string SettingMarker = "* ";
    private const string KeepMarker = "= ";
    private const string RemoveMarker = "- ";
    private const string NoMarker = "  ";

    /// <summary>
    /// Writes the report of <c>bv dependencies show</c> for the selected scopes.
    /// </summary>
    /// <param name="inventory">The version declarations of the repository.</param>
    /// <param name="scopes">The selected scopes.</param>
    public void Write(DependencyInventory inventory, IReadOnlySet<DependencyScope> scopes)
    {
        Guard.IsNotNull(inventory);
        Guard.IsNotNull(scopes);
        if (scopes.Contains(DependencyScope.NetSdk))
        {
            WriteNetSdk(inventory.NetSdk);
        }

        if (scopes.Contains(DependencyScope.Sdks))
        {
            WriteScope("MSBuild project SDKs", DependencyScope.Sdks, inventory.Sdks);
        }

        if (scopes.Contains(DependencyScope.Tools))
        {
            WriteScope(".NET local tools", DependencyScope.Tools, inventory.Tools);
        }

        if (scopes.Contains(DependencyScope.Packages))
        {
            WritePackages(inventory.Packages);
        }
    }

    /// <summary>
    /// Writes the entries of the transitive override files.
    /// </summary>
    /// <param name="overrides">The entries, as read from the files.</param>
    public void WriteOverrides(IReadOnlyList<TransitiveOverrideEntry> overrides)
    {
        Guard.IsNotNull(overrides);
        WriteHeading("Transitive overrides");
        if (overrides.Count == 0)
        {
            console.MarkupLine("    none in effect");
            return;
        }

        foreach (var file in overrides.GroupBy(static entry => entry.DeclaringFile))
        {
            console.MarkupLineInterpolated($"    {file.Key}");
            foreach (var entry in file)
            {
                var version = entry.Version ?? "at the version stated elsewhere in the repository";
                WriteDeclarationLine(NoMarker, $"{entry.PackageId} {version}", string.Empty);
            }
        }
    }

    /// <summary>
    /// Writes the report of <c>bv dependencies update</c> for the selected scopes.
    /// </summary>
    /// <param name="resolution">The resolutions of the version declarations.</param>
    /// <param name="scopes">The selected scopes.</param>
    /// <param name="listUpToDate"><see langword="true"/> to list the up-to-date and skipped version declarations
    /// too; otherwise, <see langword="false"/>.</param>
    /// <param name="applied"><see langword="true"/> to report the changes as made, after an apply run; otherwise,
    /// <see langword="false"/>.</param>
    public void WriteUpdate(
        DependencyResolution resolution,
        IReadOnlySet<DependencyScope> scopes,
        bool listUpToDate,
        bool applied)
    {
        Guard.IsNotNull(resolution);
        Guard.IsNotNull(scopes);
        if (scopes.Contains(DependencyScope.NetSdk))
        {
            WriteNetSdkUpdate(resolution.NetSdk, listUpToDate, applied);
        }

        if (scopes.Contains(DependencyScope.Sdks))
        {
            WriteScopeUpdate("MSBuild project SDKs", DependencyScope.Sdks, resolution.Sdks, listUpToDate, applied);
        }

        if (scopes.Contains(DependencyScope.Tools))
        {
            WriteScopeUpdate(".NET local tools", DependencyScope.Tools, resolution.Tools, listUpToDate, applied);
        }

        if (scopes.Contains(DependencyScope.Packages))
        {
            WritePackagesUpdate(resolution.Packages, listUpToDate, applied);
        }
    }

    /// <summary>
    /// Writes the report of <c>bv dependencies prune</c>.
    /// </summary>
    /// <param name="orphans">The orphaned versions.</param>
    /// <param name="removed"><see langword="true"/> to report the orphaned versions as removed; otherwise,
    /// <see langword="false"/>.</param>
    public void WritePrune(IReadOnlyList<VersionDeclaration> orphans, bool removed)
    {
        Guard.IsNotNull(orphans);
        WriteHeading("Orphaned NuGet package versions");
        if (orphans.Count == 0)
        {
            console.MarkupLine("    none: something references every package");
            return;
        }

        foreach (var file in orphans.GroupBy(static declaration => declaration.DeclaringFile))
        {
            console.MarkupLineInterpolated($"    {file.Key}");
            foreach (var declaration in file)
            {
                WriteDeclarationLine(RemoveMarker, $"{declaration.Id} {declaration.VersionText} -> {(removed ? "removed" : "to remove")}", string.Empty);
            }
        }

        console.MarkupLineInterpolated($"    {Versions(orphans.Count)} {(removed ? "removed" : "would be removed")}.");
    }

    private static string UpdateMarkerOf(VersionResolution resolution)
        => resolution switch {
            { Declaration.Management: not VersionManagement.Managed } => NoMarker,
            { State: VersionResolutionState.Updated } => ChangeMarker,
            _ => KeepMarker,
        };

    private static string UpdateMarkerOfNetSdk(NetSdkResolution resolution)
        => resolution switch {
            { Baseline.Management: not VersionManagement.Managed } => NoMarker,
            { State: VersionResolutionState.Updated } => ChangeMarker,
            { WritesAllowPrerelease: true } => SettingMarker,
            _ => KeepMarker,
        };

    private static string UpdateLineOf(VersionResolution resolution)
    {
        var declaration = resolution.Declaration;
        if (declaration.Management != VersionManagement.Managed)
        {
            return UnmanagedLine(declaration.Id, declaration.VersionText, declaration.Management);
        }

        var outcome = Outcome(resolution.State, resolution.Target);
        var latest = Latest(resolution.LatestStable, resolution.LatestPreview);
        return $"{declaration.Id} {declaration.VersionText} ({resolution.Policy}) -> {outcome}{latest}";
    }

    private static string UpdateLineOfNetSdk(NetSdkResolution resolution)
    {
        var baseline = resolution.Baseline;
        if (baseline.Management != VersionManagement.Managed)
        {
            return UnmanagedLine(NetSdkName, baseline.VersionText, baseline.Management);
        }

        var outcome = Outcome(resolution.State, resolution.Target);
        var latest = Latest(resolution.LatestStable, resolution.LatestPreview);
        return $"{NetSdkName} {baseline.VersionText} ({resolution.Policy}) -> {outcome}{latest}";
    }

    // An unmanaged version has no policy and no target, so its line shows the reason in their place.
    private static string UnmanagedLine(string name, string versionText, VersionManagement management)
        => $"{name} {versionText} (unmanaged: {VersionNotes.Unmanaged(management)})";

    // The text after the arrow: the target, or the reason why the pin stays.
    // An unmanaged version has no arrow, so the default case is Held.
    private static string Outcome(VersionResolutionState state, NuGetVersion? target)
        => state switch {
            VersionResolutionState.Updated => VersionText(target),
            VersionResolutionState.UpToDate => "up to date",
            VersionResolutionState.Disabled => "disabled",
            VersionResolutionState.Skipped => "not selected",
            _ => "held",
        };

    private static string Latest(NuGetVersion? stable, NuGetVersion? preview)
        => (stable, preview) switch {
            (null, null) => string.Empty,
            (not null, null) => $" (latest: {VersionText(stable)})",
            (null, not null) => $" (latest: {VersionText(preview)})",
            _ => $" (latest: {VersionText(stable)}, {VersionText(preview)})",
        };

    private static string VersionText(NuGetVersion? version) => version?.ToNormalizedString() ?? string.Empty;

    private static string Pins(int count)
        => count switch {
            0 => "No pin",
            1 => "1 pin",
            _ => $"{count} pins",
        };

    private static string Versions(int count)
        => count switch {
            0 => "No version",
            1 => "1 version",
            _ => $"{count} versions",
        };

    private void WriteNetSdk(NetSdkBaseline? baseline)
    {
        WriteHeading(".NET SDK", DependencyScope.NetSdk);
        if (baseline is null)
        {
            console.MarkupLineInterpolated($"    {GlobalJsonDeclarationReader.RelativePath} states no .NET SDK version");
            return;
        }

        console.MarkupLineInterpolated($"    {GlobalJsonDeclarationReader.RelativePath}");
        if (baseline.Management != VersionManagement.Managed)
        {
            WriteDeclarationLine(NoMarker, UnmanagedLine(NetSdkName, baseline.VersionText, baseline.Management), string.Empty);
            return;
        }

        var policy = policies.ResolveNetSdk();
        WriteDeclarationLine(KeepMarker, $"{NetSdkName} {baseline.VersionText} ({policy})", VersionNotes.ForNetSdk(baseline, policy));
    }

    private void WriteScope(string heading, DependencyScope scope, IReadOnlyList<VersionDeclaration> declarations)
    {
        WriteHeading(heading, scope);
        WriteFileGroups(declarations);
    }

    private void WritePackages(IReadOnlyList<VersionDeclaration> declarations)
    {
        var ungrouped = declarations.Where(static declaration => declaration.GroupCaption is null).ToArray();
        var groups = declarations.Where(static declaration => declaration.GroupCaption is not null).GroupBy(static declaration => declaration.GroupCaption).ToArray();
        WriteHeading("NuGet packages", DependencyScope.Packages);

        // "no version stated" describes the whole scope.
        // When only the additional groups have versions, the heading of the scope has nothing under it.
        if (ungrouped.Length > 0 || groups.Length == 0)
        {
            WriteFileGroups(ungrouped);
        }

        foreach (var group in groups)
        {
            WriteHeading($"NuGet packages: {group.Key}", DependencyScope.Packages);
            WriteFileGroups([.. group]);
        }
    }

    private void WriteFileGroups(IReadOnlyList<VersionDeclaration> declarations)
    {
        if (declarations.Count == 0)
        {
            console.MarkupLine("    no version stated");
            return;
        }

        foreach (var file in declarations.GroupBy(static declaration => declaration.DeclaringFile))
        {
            console.MarkupLineInterpolated($"    {file.Key}");
            foreach (var declaration in file)
            {
                WriteDeclaration(declaration);
            }
        }
    }

    private void WriteDeclaration(VersionDeclaration declaration)
    {
        if (declaration.Management != VersionManagement.Managed)
        {
            WriteDeclarationLine(NoMarker, UnmanagedLine(declaration.Id, declaration.VersionText, declaration.Management), string.Empty);
            return;
        }

        var policy = policies.Resolve(declaration);
        WriteDeclarationLine(KeepMarker, $"{declaration.Id} {declaration.VersionText} ({policy})", VersionNotes.For(declaration, policy));
    }

    // A baseline at an up-to-date version is still listed when an apply run writes its allowPrerelease setting.
    private void WriteNetSdkUpdate(NetSdkResolution? resolution, bool listUpToDate, bool applied)
    {
        WriteHeading(".NET SDK", DependencyScope.NetSdk);
        if (resolution is null)
        {
            console.MarkupLineInterpolated($"    {GlobalJsonDeclarationReader.RelativePath} states no .NET SDK version");
            return;
        }

        var changes = resolution.State == VersionResolutionState.Updated || resolution.WritesAllowPrerelease;
        var isUpToDate = resolution is { State: VersionResolutionState.UpToDate, WritesAllowPrerelease: false };
        if (listUpToDate || !isUpToDate)
        {
            console.MarkupLineInterpolated($"    {GlobalJsonDeclarationReader.RelativePath}");
            var note = resolution.WritesAllowPrerelease ? VersionNotes.AllowPrereleaseSet(resolution.Policy, applied) : resolution.Note;
            WriteDeclarationLine(UpdateMarkerOfNetSdk(resolution), UpdateLineOfNetSdk(resolution), note);
        }

        WriteCounts(changes ? 1 : 0, isUpToDate ? 1 : 0, listUpToDate, applied);
    }

    private void WriteScopeUpdate(
        string heading,
        DependencyScope scope,
        IReadOnlyList<VersionResolution> resolutions,
        bool listUpToDate,
        bool applied)
    {
        WriteHeading(heading, scope);
        WriteUpdateFileGroups(resolutions, listUpToDate);
        WriteScopeCounts(resolutions, listUpToDate, applied);
    }

    private void WritePackagesUpdate(IReadOnlyList<VersionResolution> resolutions, bool listUpToDate, bool applied)
    {
        var ungrouped = resolutions.Where(static resolution => resolution.Declaration.GroupCaption is null).ToArray();
        var groups = resolutions
            .Where(static resolution => resolution.Declaration.GroupCaption is not null)
            .GroupBy(static resolution => resolution.Declaration.GroupCaption)
            .ToArray();
        WriteHeading("NuGet packages", DependencyScope.Packages);
        if (ungrouped.Length > 0 || groups.Length == 0)
        {
            WriteUpdateFileGroups(ungrouped, listUpToDate);
            WriteScopeCounts(ungrouped, listUpToDate, applied);
        }

        foreach (var group in groups)
        {
            WriteHeading($"NuGet packages: {group.Key}", DependencyScope.Packages);
            WriteUpdateFileGroups([.. group], listUpToDate);
            WriteScopeCounts([.. group], listUpToDate, applied);
        }
    }

    private void WriteUpdateFileGroups(IReadOnlyList<VersionResolution> resolutions, bool listUpToDate)
    {
        if (resolutions.Count == 0)
        {
            console.MarkupLine("    no version stated");
            return;
        }

        // Nothing happened to a skipped version, so the report lists it only with the up-to-date ones.
        var listed = resolutions.Where(resolution => listUpToDate || resolution.State is not (VersionResolutionState.UpToDate or VersionResolutionState.Skipped))
            .ToArray();
        foreach (var file in listed.GroupBy(static resolution => resolution.Declaration.DeclaringFile))
        {
            console.MarkupLineInterpolated($"    {file.Key}");
            foreach (var resolution in file)
            {
                WriteDeclarationLine(UpdateMarkerOf(resolution), UpdateLineOf(resolution), resolution.Note);
            }
        }
    }

    private void WriteScopeCounts(IReadOnlyList<VersionResolution> resolutions, bool listUpToDate, bool applied)
    {
        if (resolutions.Count == 0)
        {
            return;
        }

        var changed = resolutions.Count(static resolution => resolution.State == VersionResolutionState.Updated);
        var upToDate = resolutions.Count(static resolution => resolution.State == VersionResolutionState.UpToDate);
        WriteCounts(changed, upToDate, listUpToDate, applied);
    }

    private void WriteCounts(int changed, int upToDate, bool listUpToDate, bool applied)
    {
        console.MarkupLineInterpolated($"    {Pins(changed)} {(applied ? "changed" : "would change")}.");
        if (!listUpToDate && upToDate > 0)
        {
            console.MarkupLineInterpolated($"    {Pins(upToDate)} up to date, not listed.");
        }
    }

    // MarkupLineInterpolated escapes the values, so that Spectre does not read a version such as [13.0.4] as a style tag.
    // Each line is written alone, because Spectre pads every line of a block with trailing spaces to the width of the block.
    // A line too long for the console therefore continues at column 0.
    private void WriteDeclarationLine(string marker, string line, string note)
    {
        console.MarkupLineInterpolated($"      {marker}{line}");
        if (note.Length > 0)
        {
            console.MarkupLineInterpolated($"          {note}");
        }
    }

    private void WriteHeading(string heading, DependencyScope scope)
        => WriteHeading($"""{heading} (scope "{DependencyScopeNames.Of(scope)}")""");

    private void WriteHeading(string heading)
    {
        console.WriteLine();
        console.MarkupLineInterpolated($"[bold]=== {heading} ===[/]");
    }
}
