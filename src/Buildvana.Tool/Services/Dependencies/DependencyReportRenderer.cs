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
/// <para>The report is the command's deliverable, not narration: it goes to the console whatever the
/// verbosity, like the report of <c>bv version show</c>.</para>
/// <para>Pins are grouped by the file that declares them, because that file is what an update would edit
/// and what a reader would open. Nothing is hidden: a pin nothing can move is listed with the reason, and a
/// selected scope with no pins says that it has none.</para>
/// <para>Every pin that <c>bv</c> may move or remove carries a marker:</para>
/// <list type="bullet">
/// <item><description><c>&gt;</c> indicates a managed pin moved by <c>update</c>;</description></item>
/// <item><description><c>=</c> indicates a managed pin that stays;</description></item>
/// <item><description><c>-</c> indicates an orphaned pin, managed or not, removed by <c>prune</c>;</description></item>
/// <item><description><c>*</c> indicates the managed .NET SDK pin, when <c>update</c> changes only its
/// <c>allowPrerelease</c>.</description></item>
/// </list>
/// <para>Any other pin, and every transitive override, carries no marker.</para>
/// <para>A pin is one line, and that line never breaks an id or a version. A column layout cannot promise
/// as much: it divides the console width among the columns, and at the eighty columns of a CI log a preview
/// version is wider than the share it gets. What a reader must know beyond the line goes under it, indented,
/// where it wraps as the prose it is.</para>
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
                var version = entry.Version ?? "at the version the repository pins";
                WritePinLine(NoMarker, $"{entry.PackageId} {version}", string.Empty);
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
    public void WritePrune(IReadOnlyList<DependencyPin> orphans, bool removed)
    {
        Guard.IsNotNull(orphans);
        WriteHeading("Orphaned NuGet package pins");
        if (orphans.Count == 0)
        {
            console.MarkupLine("    none: something references every pin");
            return;
        }

        foreach (var file in orphans.GroupBy(static pin => pin.DeclaringFile))
        {
            console.MarkupLineInterpolated($"    {file.Key}");
            foreach (var pin in file)
            {
                WritePinLine(RemoveMarker, $"{pin.Id} {pin.VersionText} -> {(removed ? "removed" : "to remove")}", string.Empty);
            }
        }

        console.MarkupLineInterpolated($"    {Pins(orphans.Count)} {(removed ? "removed" : "would be removed")}.");
    }

    private static string UpdateMarkerOf(PinResolution resolution)
        => resolution switch {
            { Pin.Management: not PinManagement.Managed } => NoMarker,
            { State: PinResolutionState.Updated } => ChangeMarker,
            _ => KeepMarker,
        };

    private static string UpdateMarkerOfNetSdk(NetSdkResolution resolution)
        => resolution switch {
            { Pin.Management: not PinManagement.Managed } => NoMarker,
            { State: PinResolutionState.Updated } => ChangeMarker,
            { WritesAllowPrerelease: true } => SettingMarker,
            _ => KeepMarker,
        };

    private static string UpdateLineOf(PinResolution resolution)
    {
        var pin = resolution.Pin;
        if (pin.Management != PinManagement.Managed)
        {
            return UnmanagedLine(pin.Id, pin.VersionText, pin.Management);
        }

        var outcome = Outcome(resolution.State, resolution.Target);
        var latest = Latest(resolution.LatestStable, resolution.LatestPreview);
        return $"{pin.Id} {pin.VersionText} ({resolution.Policy}) -> {outcome}{latest}";
    }

    private static string UpdateLineOfNetSdk(NetSdkResolution resolution)
    {
        var pin = resolution.Pin;
        if (pin.Management != PinManagement.Managed)
        {
            return UnmanagedLine(NetSdkName, pin.VersionText, pin.Management);
        }

        var outcome = Outcome(resolution.State, resolution.Target);
        var latest = Latest(resolution.LatestStable, resolution.LatestPreview);
        return $"{NetSdkName} {pin.VersionText} ({resolution.Policy}) -> {outcome}{latest}";
    }

    // No policy acts on a version bv does not manage, and no run resolves anything for it.
    private static string UnmanagedLine(string name, string versionText, PinManagement management)
        => $"{name} {versionText} (unmanaged: {PinNotes.Unmanaged(management)})";

    // What the arrow points at: the version a pin moves to, or the words that say why it moves nowhere. An
    // unmanaged version has no arrow, so the last state is Held, which is resolution finding nothing the policy
    // allows.
    private static string Outcome(PinResolutionState state, NuGetVersion? target)
        => state switch {
            PinResolutionState.Updated => VersionText(target),
            PinResolutionState.UpToDate => "up to date",
            PinResolutionState.Disabled => "disabled",
            PinResolutionState.Skipped => "not selected",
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

    private void WriteNetSdk(NetSdkPin? pin)
    {
        WriteHeading(".NET SDK", DependencyScope.NetSdk);
        if (pin is null)
        {
            console.MarkupLineInterpolated($"    {GlobalJsonPinReader.RelativePath} pins no .NET SDK version");
            return;
        }

        console.MarkupLineInterpolated($"    {GlobalJsonPinReader.RelativePath}");
        if (pin.Management != PinManagement.Managed)
        {
            WritePinLine(NoMarker, UnmanagedLine(NetSdkName, pin.VersionText, pin.Management), string.Empty);
            return;
        }

        var policy = policies.ResolveNetSdk();
        WritePinLine(KeepMarker, $"{NetSdkName} {pin.VersionText} ({policy})", PinNotes.ForNetSdk(pin, policy));
    }

    private void WriteScope(string heading, DependencyScope scope, IReadOnlyList<DependencyPin> pins)
    {
        WriteHeading(heading, scope);
        WriteFileGroups(pins);
    }

    // An additional group is a section of its own, under the caption its configuration gives it: its pins
    // are package pins, and the group is how a reader recognizes them.
    private void WritePackages(IReadOnlyList<DependencyPin> pins)
    {
        var ungrouped = pins.Where(static pin => pin.GroupCaption is null).ToArray();
        var groups = pins.Where(static pin => pin.GroupCaption is not null).GroupBy(static pin => pin.GroupCaption).ToArray();
        WriteHeading("NuGet packages", DependencyScope.Packages);

        // "nothing pinned" is said of the scope, not of one heading: with a group's pins listed below, the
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

    private void WriteFileGroups(IReadOnlyList<DependencyPin> pins)
    {
        if (pins.Count == 0)
        {
            console.MarkupLine("    nothing pinned");
            return;
        }

        foreach (var file in pins.GroupBy(static pin => pin.DeclaringFile))
        {
            console.MarkupLineInterpolated($"    {file.Key}");
            foreach (var pin in file)
            {
                WritePin(pin);
            }
        }
    }

    private void WritePin(DependencyPin pin)
    {
        if (pin.Management != PinManagement.Managed)
        {
            WritePinLine(NoMarker, UnmanagedLine(pin.Id, pin.VersionText, pin.Management), string.Empty);
            return;
        }

        var policy = policies.Resolve(pin);
        WritePinLine(KeepMarker, $"{pin.Id} {pin.VersionText} ({policy})", PinNotes.For(pin, policy));
    }

    // The baseline is one row, listed when it has news: a version to move to, or an allowPrerelease setting
    // an apply run will write.
    private void WriteNetSdkUpdate(NetSdkResolution? resolution, bool listUpToDate, bool applied)
    {
        WriteHeading(".NET SDK", DependencyScope.NetSdk);
        if (resolution is null)
        {
            console.MarkupLineInterpolated($"    {GlobalJsonPinReader.RelativePath} pins no .NET SDK version");
            return;
        }

        var changes = resolution.State == PinResolutionState.Updated || resolution.WritesAllowPrerelease;
        var isUpToDate = resolution is { State: PinResolutionState.UpToDate, WritesAllowPrerelease: false };
        if (listUpToDate || !isUpToDate)
        {
            console.MarkupLineInterpolated($"    {GlobalJsonPinReader.RelativePath}");
            var note = resolution.WritesAllowPrerelease ? PinNotes.AllowPrereleaseSet(resolution.Policy, applied) : resolution.Note;
            WritePinLine(UpdateMarkerOfNetSdk(resolution), UpdateLineOfNetSdk(resolution), note);
        }

        WriteCounts(changes ? 1 : 0, isUpToDate ? 1 : 0, listUpToDate, applied);
    }

    private void WriteScopeUpdate(
        string heading,
        DependencyScope scope,
        IReadOnlyList<PinResolution> pins,
        bool listUpToDate,
        bool applied)
    {
        WriteHeading(heading, scope);
        WriteUpdateFileGroups(pins, listUpToDate);
        WriteScopeCounts(pins, listUpToDate, applied);
    }

    // An additional group is a section of its own here as well, under the caption its configuration gives it.
    private void WritePackagesUpdate(IReadOnlyList<PinResolution> pins, bool listUpToDate, bool applied)
    {
        var ungrouped = pins.Where(static pin => pin.Pin.GroupCaption is null).ToArray();
        var groups = pins.Where(static pin => pin.Pin.GroupCaption is not null).GroupBy(static pin => pin.Pin.GroupCaption).ToArray();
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

    private void WriteUpdateFileGroups(IReadOnlyList<PinResolution> pins, bool listUpToDate)
    {
        if (pins.Count == 0)
        {
            console.MarkupLine("    nothing pinned");
            return;
        }

        // A pin no filter named has no news either: the report leaves it out with the up-to-date ones.
        var listed = pins.Where(pin => listUpToDate || pin.State is not (PinResolutionState.UpToDate or PinResolutionState.Skipped))
            .ToArray();
        foreach (var file in listed.GroupBy(static pin => pin.Pin.DeclaringFile))
        {
            console.MarkupLineInterpolated($"    {file.Key}");
            foreach (var pin in file)
            {
                WritePinLine(UpdateMarkerOf(pin), UpdateLineOf(pin), pin.Note);
            }
        }
    }

    private void WriteScopeCounts(IReadOnlyList<PinResolution> pins, bool listUpToDate, bool applied)
    {
        if (pins.Count == 0)
        {
            return;
        }

        var changed = pins.Count(static pin => pin.State == PinResolutionState.Updated);
        var upToDate = pins.Count(static pin => pin.State == PinResolutionState.UpToDate);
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
    private void WritePinLine(string marker, string line, string note)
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
