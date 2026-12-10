// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using Buildvana.Tool.Utilities;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Provides the moves of a run, and lookups of version declarations keyed by item type, id, and version text.
/// </summary>
/// <remarks>
/// <para>A lookup compares item types and ids without regard to case. It compares version texts without the
/// whitespace around them.</para>
/// <para>The declaring file is not part of the key. Build one lookup per file, so that a move in one file does
/// not apply to another.</para>
/// </remarks>
internal static class DeclarationWriting
{
    /// <summary>
    /// Selects the pins that move, each with its target version.
    /// </summary>
    /// <param name="resolutions">The resolutions of the version declarations of a scope.</param>
    /// <returns>A move for each resolution in the <see cref="VersionResolutionState.Updated"/> state, in the
    /// order of <paramref name="resolutions"/>.</returns>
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
    /// Builds a lookup of the target versions of a set of moves.
    /// </summary>
    /// <param name="moves">The moves of one file.</param>
    /// <returns>A lookup for <see cref="Restate"/> and <see cref="TargetOf"/>.</returns>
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
    /// Builds a lookup of a set of version declarations.
    /// </summary>
    /// <param name="declarations">The version declarations of one file.</param>
    /// <returns>A lookup for <see cref="Names"/>.</returns>
    public static HashSet<DeclarationKey> KeysOf(IEnumerable<VersionDeclaration> declarations)
        => [.. declarations.Select(static declaration => KeyOf(declaration.ItemType, declaration.Id, declaration.VersionText))];

    /// <summary>
    /// Restates the version text of a version declaration with its target version.
    /// </summary>
    /// <param name="targets">A lookup from <see cref="TargetsOf"/>.</param>
    /// <param name="itemType">The MSBuild item type, or <see langword="null"/> for a directive.</param>
    /// <param name="id">The package id.</param>
    /// <param name="versionText">The version text, as stated in the file.</param>
    /// <returns>The text to write in place of <paramref name="versionText"/>, or <see langword="null"/> to leave
    /// the version declaration as it is.</returns>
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
    /// Gets the target version of a version declaration.
    /// </summary>
    /// <param name="targets">A lookup from <see cref="TargetsOf"/>.</param>
    /// <param name="itemType">The MSBuild item type, or <see langword="null"/> for a directive.</param>
    /// <param name="id">The package id.</param>
    /// <param name="versionText">The version text, as stated in the file.</param>
    /// <returns>The target version, or <see langword="null"/> if the version declaration does not
    /// move.</returns>
    public static NuGetVersion? TargetOf(
        Dictionary<DeclarationKey, NuGetVersion> targets,
        string? itemType,
        string id,
        string versionText)
        => targets.GetValueOrDefault(KeyOf(itemType, id, versionText));

    /// <summary>
    /// Determines whether a lookup holds a version declaration.
    /// </summary>
    /// <param name="keys">A lookup from <see cref="KeysOf"/>.</param>
    /// <param name="itemType">The MSBuild item type, or <see langword="null"/> for a directive.</param>
    /// <param name="id">The package id.</param>
    /// <param name="versionText">The version text, as stated in the file.</param>
    /// <returns><see langword="true"/> if <paramref name="keys"/> holds the version declaration; otherwise,
    /// <see langword="false"/>.</returns>
    public static bool Names(HashSet<DeclarationKey> keys, string? itemType, string id, string versionText)
        => keys.Contains(KeyOf(itemType, id, versionText));

    private static DeclarationKey KeyOf(string? itemType, string id, string versionText)
        => new(
            (itemType ?? string.Empty).ToUpperInvariant(),
            id.ToUpperInvariant(),
            versionText.Trim());
}
