// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;
using Spectre.Console;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Writes what a repository pins, scope by scope, with the policy governing every pin.
/// </summary>
/// <remarks>
/// <para>The report is the command's deliverable, not narration: it goes to the console whatever the verbosity,
/// like the report of <c>bv version show</c>.</para>
/// <para>Dependency versions are grouped by the file that states them.</para>
/// <para>A selected scope for which no versions are found is still listed, and says that it has none.</para>
/// <para>Every pin carries a marker:</para>
/// <list type="bullet">
/// <item><description><c>&gt;</c> indicates a pin moved by <c>update</c>;</description></item>
/// <item><description><c>=</c> indicates a pin that stays;</description></item>
/// <item><description><c>-</c> indicates an orphaned version, managed or not, removed by <c>prune</c>;</description></item>
/// <item><description><c>*</c> indicates the managed .NET SDK version, when <c>update</c> changes only its
/// <c>allowPrerelease</c>.</description></item>
/// </list>
/// <para>An unmanaged version is listed with the reason, and carries no marker unless it is orphaned.</para>
/// <para>A transitive override carries no marker.</para>
/// <para>Every version is listed on one line. Additional facts about a pin, if any, go under the line, indented,
/// and wrap there as prose. No column layout, as it would be way too wide for the average console.</para>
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
    /// Writes the report of what the selected scopes pin.
    /// </summary>
    /// <param name="inventory">What the repository pins.</param>
    /// <param name="scopes">The scopes the invocation selected.</param>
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
    /// Writes the transitive overrides the repository's files state.
    /// </summary>
    /// <param name="overrides">The overrides in effect.</param>
    /// <remarks>
    /// <para>These are the state the last apply run left behind, read from the files. They are listed rather
    /// than judged: whether they are still needed is a question a restore answers, and this report is
    /// offline.</para>
    /// </remarks>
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
    /// Writes the report of what a run made of the selected scopes.
    /// </summary>
    /// <param name="resolution">What the run made of every pin.</param>
    /// <param name="scopes">The scopes the invocation selected.</param>
    /// <param name="listUpToDate">Whether the report lists the pins that are already at their target.</param>
    /// <param name="applied">Whether the run made the changes it reports, as opposed to foreseeing them.</param>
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
    /// Writes the report of the orphaned pins a run found.
    /// </summary>
    /// <param name="orphans">The pins nothing references any more.</param>
    /// <param name="removed">Whether the run removed them, as opposed to foreseeing their removal.</param>
    /// <remarks>
    /// <para>No policy is stated here. A policy says how far a pin may move, and an orphan is not moved: it
    /// is a pin the repository states and nothing uses, whatever its policy allows.</para>
    /// </remarks>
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

    // No policy acts on a version bv does not manage, and no run resolves anything for it.
    private static string UnmanagedLine(string name, string versionText, VersionManagement management)
        => $"{name} {versionText} (unmanaged: {VersionNotes.Unmanaged(management)})";

    // What the arrow points at: the version a pin moves to, or the words that say why it moves nowhere. An
    // unmanaged version has no arrow, so the last state is Held, which is resolution finding nothing the policy
    // allows.
    private static string Outcome(VersionResolutionState state, NuGetVersion? target)
        => state switch {
            VersionResolutionState.Updated => VersionText(target),
            VersionResolutionState.UpToDate => "up to date",
            VersionResolutionState.Disabled => "disabled",
            VersionResolutionState.Skipped => "not selected",
            _ => "held",
        };

    // What the sources have beyond the pin, stable first, and nothing at all where they have nothing to add.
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

    // An additional group is a section of its own, under the caption its configuration gives it: its pins
    // are package pins, and the group is how a reader recognizes them.
    private void WritePackages(IReadOnlyList<VersionDeclaration> declarations)
    {
        var ungrouped = declarations.Where(static declaration => declaration.GroupCaption is null).ToArray();
        var groups = declarations.Where(static declaration => declaration.GroupCaption is not null).GroupBy(static declaration => declaration.GroupCaption).ToArray();
        WriteHeading("NuGet packages", DependencyScope.Packages);

        // "no version stated" is said of the scope, not of one heading: with a group's pins listed below, the
        // scope has pins, and the heading of what belongs to no group says nothing at all.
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

    // The baseline is one row, listed when it has news: a version to move to, or an allowPrerelease setting
    // an apply run will write.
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

    // An additional group is a section of its own here as well, under the caption its configuration gives it.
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

        // A pin no filter named has no news either: the report leaves it out with the up-to-date ones.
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

    // A line is markup, and a version is data: `[13.0.4]` names one version, and Spectre would read it as a
    // style tag. Both halves go in as interpolated values, which Spectre escapes for us. A pin with nothing
    // to say beyond its line gets no second line, so a report of pins nothing is wrong with carries none.
    // The two lines are written as lines, not as an indented block: Spectre pads every line of a block to
    // the block's width, and a report full of trailing spaces is a poor thing to paste into an issue. The
    // cost is that a line too long for the console continues at column 0.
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
