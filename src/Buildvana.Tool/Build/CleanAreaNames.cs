// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Buildvana.Tool.Build;

/// <summary>
/// Provides the names of areas, and converts a name into its <see cref="CleanAreas"/> value.
/// </summary>
internal static class CleanAreaNames
{
    private static readonly (string Name, CleanAreas Areas)[] Table = [
        ("build", CleanAreas.Build),
        ("artifacts", CleanAreas.Artifacts),
        ("scratch", CleanAreas.Scratch),
        ("temp", CleanAreas.Scratch),
        ("test", CleanAreas.Test),
        ("tests", CleanAreas.Test),
        ("hooks", CleanAreas.Hooks),
        ("vs", CleanAreas.VisualStudio),
        ("resharper", CleanAreas.ReSharper),
        ("rs", CleanAreas.ReSharper),
        ("default", CleanAreas.Default),
        ("all", CleanAreas.All),
    ];

    /// <summary>
    /// Gets every name of an area, aliases included.
    /// </summary>
    /// <value>A list of lowercase names, in the same order at every call.</value>
    public static IReadOnlyList<string> Names { get; } = [.. Table.Select(static entry => entry.Name)];

    /// <summary>
    /// Converts the name of an area into its <see cref="CleanAreas"/> value. A return value indicates whether the conversion succeeded.
    /// </summary>
    /// <param name="name">The name to convert, in any case.</param>
    /// <param name="areas">When this method returns, the areas that <paramref name="name"/> stands for if the conversion succeeded,
    /// or <see cref="CleanAreas.None"/> if the conversion failed.</param>
    /// <returns><see langword="true"/> if <paramref name="name"/> is the name of an area; otherwise, <see langword="false"/>.</returns>
    public static bool TryParse(string name, out CleanAreas areas)
    {
        foreach (var (candidate, value) in Table)
        {
            if (!string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            areas = value;
            return true;
        }

        areas = CleanAreas.None;
        return false;
    }
}
