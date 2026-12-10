// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using Buildvana.Tool.Utilities;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// What every writer of pins needs: which pins move, and which version each of them moves to.
/// </summary>
/// <remarks>
/// <para>A pin is looked up by item type, id and version text. Ids and item types are compared without
/// regard to case, as MSBuild and NuGet compare them, and a version text is compared without the whitespace
/// a file may have put around it.</para>
/// <para>The declaring file is not part of the key. A caller indexes the declarations of one file at a time,
/// so that a move in one file is never read as a move in another.</para>
/// </remarks>
internal static class DeclarationWriting
{
    /// <summary>
    /// Names the pins a run moves.
    /// </summary>
    /// <param name="resolutions">What the run made of a scope's pins.</param>
    /// <returns>The pins that move, each with the version it moves to.</returns>
    public static IEnumerable<PinMove> Moving(IEnumerable<VersionResolution> resolutions)
    {
        foreach (var resolution in resolutions)
        {
            if (resolution is { State: VersionResolutionState.Updated, Target: { } target })
            {
                yield return new PinMove(resolution.Declaration, target);
            }
        }
    }

    /// <summary>
    /// Indexes the versions a set of pins moves to, by what identifies each pin in its file.
    /// </summary>
    /// <param name="moves">The pins that move.</param>
    /// <returns>The lookup a rewrite consults for every declaration it walks past.</returns>
    public static Dictionary<DeclarationKey, NuGetVersion> TargetsOf(IEnumerable<PinMove> moves)
    {
        var targets = new Dictionary<DeclarationKey, NuGetVersion>();
        foreach (var move in moves)
        {
            targets[KeyOf(move.Pin.ItemType, move.Pin.Id, move.Pin.VersionText)] = move.Target;
        }

        return targets;
    }

    /// <summary>
    /// Indexes a set of pins by what identifies each of them in its file.
    /// </summary>
    /// <param name="declarations">The pins, all of them declared in one file.</param>
    /// <returns>The lookup a removal consults for every declaration it walks past.</returns>
    public static HashSet<DeclarationKey> KeysOf(IEnumerable<VersionDeclaration> declarations)
        => [.. declarations.Select(static declaration => KeyOf(declaration.ItemType, declaration.Id, declaration.VersionText))];

    /// <summary>
    /// States the version a declaration moves to, in the place the file gives it.
    /// </summary>
    /// <param name="targets">The lookup from <see cref="TargetsOf"/>.</param>
    /// <param name="itemType">The item type of the declaration, or <see langword="null"/> for a directive.</param>
    /// <param name="id">The id the declaration names.</param>
    /// <param name="versionText">The version text the declaration holds.</param>
    /// <returns>The text to write, or <see langword="null"/> to leave the declaration alone.</returns>
    public static string? Restate(
        Dictionary<DeclarationKey, NuGetVersion> targets,
        string? itemType,
        string id,
        string versionText)
    {
        var target = TargetOf(targets, itemType, id, versionText);
        return target is null ? null : VersionTextWriter.Restate(versionText, target);
    }

    /// <summary>
    /// Names the version a declaration moves to.
    /// </summary>
    /// <param name="targets">The lookup from <see cref="TargetsOf"/>.</param>
    /// <param name="itemType">The item type of the declaration, or <see langword="null"/> for a directive.</param>
    /// <param name="id">The id the declaration names.</param>
    /// <param name="versionText">The version text the declaration holds.</param>
    /// <returns>The version the declaration moves to, or <see langword="null"/> for one that stays where it
    /// is.</returns>
    public static NuGetVersion? TargetOf(
        Dictionary<DeclarationKey, NuGetVersion> targets,
        string? itemType,
        string id,
        string versionText)
        => targets.GetValueOrDefault(KeyOf(itemType, id, versionText));

    /// <summary>
    /// Says whether a declaration is one of the pins indexed.
    /// </summary>
    /// <param name="keys">The lookup from <see cref="KeysOf"/>.</param>
    /// <param name="itemType">The item type of the declaration, or <see langword="null"/> for a directive.</param>
    /// <param name="id">The id the declaration names.</param>
    /// <param name="versionText">The version text the declaration holds.</param>
    /// <returns><see langword="true"/> when the declaration is one of the pins; otherwise,
    /// <see langword="false"/>.</returns>
    public static bool Names(HashSet<DeclarationKey> keys, string? itemType, string id, string versionText)
        => keys.Contains(KeyOf(itemType, id, versionText));

    private static DeclarationKey KeyOf(string? itemType, string id, string versionText)
        => new(
            (itemType ?? string.Empty).ToUpperInvariant(),
            id.ToUpperInvariant(),
            versionText.Trim());
}
