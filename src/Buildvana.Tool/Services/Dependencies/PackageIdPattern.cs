// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Matches package ids against package id patterns, such as the ones of <c>dependencies.policies</c>.
/// </summary>
/// <remarks>
/// <para>A <c>*</c> matches any run of characters, an empty one included. Any other character matches itself,
/// in any case.</para>
/// <para>A pattern must match the whole id. A pattern without <c>*</c> therefore matches one id alone.</para>
/// </remarks>
internal static class PackageIdPattern
{
    /// <summary>
    /// Determines whether a package id matches a pattern.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="id">The package id.</param>
    /// <returns><see langword="true"/> if the whole id matches; otherwise, <see langword="false"/>.</returns>
    public static bool Matches(string pattern, string id)
    {
        Guard.IsNotNull(pattern);
        Guard.IsNotNull(id);

        // On a mismatch after a wildcard, the wildcard takes one more character of the id, and matching resumes.
        var patternIndex = 0;
        var idIndex = 0;
        var starIndex = -1;
        var idIndexAtStar = 0;
        while (idIndex < id.Length)
        {
            if (patternIndex < pattern.Length && pattern[patternIndex] == '*')
            {
                starIndex = patternIndex;
                idIndexAtStar = idIndex;
                patternIndex++;
            }
            else if (patternIndex < pattern.Length && IsSameCharacter(pattern[patternIndex], id[idIndex]))
            {
                patternIndex++;
                idIndex++;
            }
            else if (starIndex < 0)
            {
                return false;
            }
            else
            {
                patternIndex = starIndex + 1;
                idIndexAtStar++;
                idIndex = idIndexAtStar;
            }
        }

        while (patternIndex < pattern.Length && pattern[patternIndex] == '*')
        {
            patternIndex++;
        }

        return patternIndex == pattern.Length;
    }

    // The invariant culture makes a pattern match the same ids on every machine.
    private static bool IsSameCharacter(char a, char b)
        => a == b || char.ToUpperInvariant(a) == char.ToUpperInvariant(b);
}
