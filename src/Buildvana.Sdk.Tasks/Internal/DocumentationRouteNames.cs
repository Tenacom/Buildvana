// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace Buildvana.Sdk.Internal;

// Computes the URL segment of a page or a folder of the documentation site, by the rules of Meziantou.DocumentationGenerator:
// GetSegment in https://github.com/meziantou/Meziantou.DocumentationGenerator/blob/main/src/Meziantou.DocumentationGenerator/Content/ContentProcessor.cs
// and RouteNames in https://github.com/meziantou/Meziantou.DocumentationGenerator/blob/main/src/Meziantou.DocumentationGenerator/Links/RouteNames.cs
internal static class DocumentationRouteNames
{
    private static readonly FrozenSet<string> WindowsDeviceNames = FrozenSet.Create(
        StringComparer.OrdinalIgnoreCase,
        "CON",
        "PRN",
        "AUX",
        "NUL",
        "COM1",
        "COM2",
        "COM3",
        "COM4",
        "COM5",
        "COM6",
        "COM7",
        "COM8",
        "COM9",
        "LPT1",
        "LPT2",
        "LPT3",
        "LPT4",
        "LPT5",
        "LPT6",
        "LPT7",
        "LPT8",
        "LPT9");

    // The generator takes a valid slug as it is. Otherwise, it takes the title in slug form, then the name without
    // its order prefix in slug form, then the name made safe for a file system.
    public static string GetSegment(string? slug, string title, string name)
    {
        if (slug?.Trim() is { Length: > 0 } trimmedSlug && IsValidSlug(trimmedSlug))
        {
            return trimmedSlug;
        }

        var segment = Slugify(title);
        if (segment.Length == 0)
        {
            segment = Slugify(RemoveOrderPrefix(name));
        }

        return segment.Length > 0 ? segment : SanitizeFileName(name);
    }

    // Removes one leading run of ASCII digits, followed by at least one separator: '-', '_', '.', or white space.
    // A name that would become empty stays as it is.
    public static string RemoveOrderPrefix(string name)
    {
        var digitCount = 0;
        while (digitCount < name.Length && char.IsAsciiDigit(name[digitCount]))
        {
            digitCount++;
        }

        if (digitCount == 0)
        {
            return name;
        }

        var prefixLength = digitCount;
        while (prefixLength < name.Length && IsOrderSeparator(name[prefixLength]))
        {
            prefixLength++;
        }

        var hasPrefix = prefixLength > digitCount && prefixLength < name.Length;
        return hasPrefix ? name[prefixLength..] : name;
    }

    // Keeps the ASCII letters and digits of the text, in lowercase, after the text is decomposed to Unicode form D
    // and its combining marks are dropped. A run of other characters becomes one hyphen between two kept characters.
    public static string Slugify(string text)
    {
        var builder = new StringBuilder(text.Length);
        var separatorPending = false;
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (IsCombiningMark(c))
            {
                continue;
            }

            if (!char.IsAsciiLetterOrDigit(c))
            {
                separatorPending = true;
                continue;
            }

            if (separatorPending && builder.Length > 0)
            {
                _ = builder.Append('-');
            }

            _ = builder.Append(char.ToLowerInvariant(c));
            separatorPending = false;
        }

        return builder.ToString();
    }

    // Replaces each control character and each of / \ : * ? " < > | # % with '_', then drops trailing dots and spaces.
    // An empty name, ".", and ".." become "_". A Windows device name before the first dot gets a leading '_'.
    public static string SanitizeFileName(string name)
    {
        var builder = new StringBuilder(name.Length);
        foreach (var c in name)
        {
            _ = builder.Append(IsUnsafeFileNameCharacter(c) ? '_' : c);
        }

        var result = builder.ToString().TrimEnd('.', ' ');
        if (result.Length == 0)
        {
            return "_";
        }

        var dotIndex = result.IndexOf('.', StringComparison.Ordinal);
        var stem = dotIndex < 0 ? result : result[..dotIndex];
        return WindowsDeviceNames.Contains(stem) ? $"_{result}" : result;
    }

    // A slug that a file system would change, or that ends with ".html", is not valid.
    // SanitizeFileName changes every slug that holds '/', '\', or ':', and also "." and "..".
    private static bool IsValidSlug(string slug)
        => !slug.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
        && string.Equals(SanitizeFileName(slug), slug, StringComparison.Ordinal);

    private static bool IsOrderSeparator(char c) => c is '-' or '_' or '.' || char.IsWhiteSpace(c);

    private static bool IsCombiningMark(char c)
        => CharUnicodeInfo.GetUnicodeCategory(c)
            is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark
            or UnicodeCategory.EnclosingMark;

    private static bool IsUnsafeFileNameCharacter(char c)
        => char.IsControl(c) || c is '/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|' or '#' or '%';
}
