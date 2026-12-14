// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;

namespace Buildvana.Sdk.Internal;

// Matches a pattern of content.exclude in docgen.json, by the rules of GlobPattern in Meziantou.DocumentationGenerator:
// https://github.com/meziantou/Meziantou.DocumentationGenerator/blob/main/src/Meziantou.DocumentationGenerator/Content/GlobPattern.cs
// "**/" matches zero or more whole segments, "**" matches anything, "*" matches within a segment, and "?" matches one
// character other than '/'. The match is anchored at both ends, and ignores case.
internal sealed class DocumentationGlob
{
    private readonly string _pattern;

    public DocumentationGlob(string pattern)
    {
        _pattern = pattern.Replace('\\', '/').TrimStart('/');
    }

    public bool IsMatch(string path) => Match(_pattern, path);

    private static bool Match(ReadOnlySpan<char> pattern, ReadOnlySpan<char> path)
    {
        while (pattern.Length > 0)
        {
            if (pattern.StartsWith("**/", StringComparison.Ordinal))
            {
                return MatchAnySegments(pattern[3..], path);
            }

            if (pattern.StartsWith("**", StringComparison.Ordinal))
            {
                return MatchAnyText(pattern[2..], path);
            }

            if (pattern[0] == '*')
            {
                return MatchWithinSegment(pattern[1..], path);
            }

            if (path.Length == 0)
            {
                return false;
            }

            var isCharacterMatch = pattern[0] == '?'
                ? path[0] != '/'
                : char.ToUpperInvariant(pattern[0]) == char.ToUpperInvariant(path[0]);
            if (!isCharacterMatch)
            {
                return false;
            }

            pattern = pattern[1..];
            path = path[1..];
        }

        return path.Length == 0;
    }

    private static bool MatchAnySegments(ReadOnlySpan<char> rest, ReadOnlySpan<char> path)
    {
        if (Match(rest, path))
        {
            return true;
        }

        for (var i = 0; i < path.Length; i++)
        {
            if (path[i] == '/' && Match(rest, path[(i + 1)..]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchAnyText(ReadOnlySpan<char> rest, ReadOnlySpan<char> path)
    {
        for (var i = 0; i <= path.Length; i++)
        {
            if (Match(rest, path[i..]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchWithinSegment(ReadOnlySpan<char> rest, ReadOnlySpan<char> path)
    {
        for (var i = 0; i <= path.Length; i++)
        {
            if (Match(rest, path[i..]))
            {
                return true;
            }

            if (i < path.Length && path[i] == '/')
            {
                return false;
            }
        }

        return false;
    }
}
