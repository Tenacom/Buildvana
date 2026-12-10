// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;

namespace Buildvana.Tool.Utilities;

partial class MsBuildPackageItemEditor
{
    // Malformed content throws nothing. The scan skips what it cannot parse, and resumes at the next '<'.
    private static List<ItemMatch> Scan(string text, IReadOnlyCollection<string> itemTypes)
    {
        var wanted = new HashSet<string>(itemTypes, StringComparer.OrdinalIgnoreCase);
        var matches = new List<ItemMatch>();
        var i = 0;
        while (i < text.Length)
        {
            var lt = text.IndexOf('<', i);
            if (lt < 0)
            {
                break;
            }

            if (IsMarkupStart(text, lt))
            {
                i = SkipMarkup(text, lt);
                continue;
            }

            if (!TryParseStartTag(text, lt, out var tag))
            {
                i = lt + 1;
                continue;
            }

            i = tag.End;
            if (!wanted.Contains(tag.Name))
            {
                continue;
            }

            if (tag.IncludeValue is not { Length: > 0 } id)
            {
                continue;
            }

            if (tag.VersionStart >= 0)
            {
                var versionText = text.Substring(tag.VersionStart, tag.VersionLength);
                var elementEnd = tag.SelfClosing ? tag.End : FindElementEnd(text, tag.End);
                matches.Add(new ItemMatch(new MsBuildPackageItem(tag.Name, id, versionText), tag.VersionStart, lt, elementEnd));
                continue;
            }

            if (tag.SelfClosing)
            {
                continue;
            }

            if (FindVersionChild(text, tag.End, out var continueAt) is { } child)
            {
                var versionText = text.Substring(child.Start, child.Length);
                var elementEnd = FindElementEnd(text, continueAt);
                matches.Add(new ItemMatch(new MsBuildPackageItem(tag.Name, id, versionText), child.Start, lt, elementEnd));
            }

            i = continueAt;
        }

        return matches;
    }

    // True when the '<' opens a comment, a CDATA section, a processing instruction, a doctype, or an end tag.
    private static bool IsMarkupStart(string text, int lt)
        => lt + 1 < text.Length && text[lt + 1] is '!' or '?' or '/';

    private static int SkipMarkup(string text, int lt)
    {
        if (HasAt(text, lt, "<!--"))
        {
            return SkipTo(text, lt + 4, "-->");
        }

        if (HasAt(text, lt, "<![CDATA["))
        {
            return SkipTo(text, lt + 9, "]]>");
        }

        if (HasAt(text, lt, "<?"))
        {
            return SkipTo(text, lt + 2, "?>");
        }

        // In an MSBuild file, an end tag, a doctype, or another "<!" construct ends at its first '>'.
        // XML allows a raw '>' in an attribute value, which only a start tag holds.
        return SkipTo(text, lt + 1, ">");
    }

    // The attributes are parsed in full, because a search for the closing '>' could stop inside one.
    // XML allows a raw '>' in a quoted attribute value, and an MSBuild condition may hold one.
    private static bool TryParseStartTag(string text, int lt, out StartTag tag)
    {
        tag = default;
        var i = lt + 1;
        var nameStart = i;
        while (i < text.Length && IsNameChar(text[i]))
        {
            i++;
        }

        if (i == nameStart)
        {
            return false;
        }

        var name = text[nameStart..i];
        string? includeValue = null;
        var versionStart = -1;
        var versionLength = 0;
        while (true)
        {
            while (i < text.Length && char.IsWhiteSpace(text[i]))
            {
                i++;
            }

            if (i >= text.Length)
            {
                return false;
            }

            var c = text[i];
            if (c == '>')
            {
                tag = new StartTag(name, includeValue, versionStart, versionLength, SelfClosing: false, End: i + 1);
                return true;
            }

            if (c == '/')
            {
                var isTagEnd = i + 1 < text.Length && text[i + 1] == '>';
                if (!isTagEnd)
                {
                    return false;
                }

                tag = new StartTag(name, includeValue, versionStart, versionLength, SelfClosing: true, End: i + 2);
                return true;
            }

            if (!TryParseAttribute(text, ref i, out var attributeName, out var valueStart, out var valueLength))
            {
                return false;
            }

            if (string.Equals(attributeName, "Include", StringComparison.OrdinalIgnoreCase))
            {
                includeValue = text.Substring(valueStart, valueLength);
            }
            else if (string.Equals(attributeName, "Version", StringComparison.OrdinalIgnoreCase))
            {
                versionStart = valueStart;
                versionLength = valueLength;
            }
        }
    }

    // The value is taken raw, without decoding entities. A package id or a version text holds none.
    private static bool TryParseAttribute(
        string text,
        ref int i,
        out string name,
        out int valueStart,
        out int valueLength)
    {
        name = string.Empty;
        valueStart = 0;
        valueLength = 0;
        var nameStart = i;
        while (i < text.Length && IsNameChar(text[i]))
        {
            i++;
        }

        if (i == nameStart)
        {
            return false;
        }

        name = text[nameStart..i];
        while (i < text.Length && char.IsWhiteSpace(text[i]))
        {
            i++;
        }

        if (i >= text.Length || text[i] != '=')
        {
            return false;
        }

        i++;
        while (i < text.Length && char.IsWhiteSpace(text[i]))
        {
            i++;
        }

        if (i >= text.Length || text[i] is not ('"' or '\''))
        {
            return false;
        }

        var quote = text[i];
        i++;
        valueStart = i;
        var closing = text.IndexOf(quote, i);
        if (closing < 0)
        {
            return false;
        }

        valueLength = closing - valueStart;
        i = closing + 1;
        return true;
    }

    // Finds a direct Version child of an open item element, with plain text as its content.
    // continueAt is where the outer scan resumes, also when the method finds no child.
    private static VersionChild? FindVersionChild(string text, int contentStart, out int continueAt)
    {
        var depth = 1;
        var i = contentStart;
        while (i < text.Length)
        {
            var lt = text.IndexOf('<', i);
            if (lt < 0)
            {
                break;
            }

            if (lt + 1 < text.Length && text[lt + 1] == '/')
            {
                i = SkipTo(text, lt + 1, ">");
                depth--;
                if (depth == 0)
                {
                    continueAt = i;
                    return null;
                }

                continue;
            }

            if (IsMarkupStart(text, lt))
            {
                i = SkipMarkup(text, lt);
                continue;
            }

            if (!TryParseStartTag(text, lt, out var tag))
            {
                i = lt + 1;
                continue;
            }

            i = tag.End;
            var isVersionChild = depth == 1
                && !tag.SelfClosing
                && string.Equals(tag.Name, "Version", StringComparison.OrdinalIgnoreCase);
            if (!isVersionChild)
            {
                if (!tag.SelfClosing)
                {
                    depth++;
                }

                continue;
            }

            // A Version child that holds markup, such as a comment, states no version text.
            // The scan goes on past it.
            var valueEnd = text.IndexOf('<', tag.End);
            if (valueEnd < 0)
            {
                break;
            }

            if (!IsEndTag(text, valueEnd, "Version"))
            {
                depth++;
                continue;
            }

            continueAt = SkipTo(text, valueEnd + 1, ">");
            return new VersionChild(tag.End, valueEnd - tag.End);
        }

        continueAt = text.Length;
        return null;
    }

    // Returns the index just past the end tag of an open item element, or -1 when the text ends first.
    // The outer scan resumes inside the element, so a removal needs this index to cut out the whole element.
    private static int FindElementEnd(string text, int contentStart)
    {
        var depth = 1;
        var i = contentStart;
        while (i < text.Length)
        {
            var lt = text.IndexOf('<', i);
            if (lt < 0)
            {
                break;
            }

            if (lt + 1 < text.Length && text[lt + 1] == '/')
            {
                var gt = text.IndexOf('>', lt + 1);
                if (gt < 0)
                {
                    break;
                }

                i = gt + 1;
                depth--;
                if (depth == 0)
                {
                    return i;
                }

                continue;
            }

            if (IsMarkupStart(text, lt))
            {
                i = SkipMarkup(text, lt);
                continue;
            }

            if (!TryParseStartTag(text, lt, out var tag))
            {
                i = lt + 1;
                continue;
            }

            i = tag.End;
            if (!tag.SelfClosing)
            {
                depth++;
            }
        }

        return -1;
    }

    private static bool IsEndTag(string text, int lt, string name)
    {
        var i = lt + 1;
        if (i >= text.Length || text[i] != '/')
        {
            return false;
        }

        i++;
        if (!HasAtIgnoreCase(text, i, name))
        {
            return false;
        }

        i += name.Length;
        while (i < text.Length && char.IsWhiteSpace(text[i]))
        {
            i++;
        }

        return i < text.Length && text[i] == '>';
    }

    private static int SkipTo(string text, int start, string terminator)
    {
        var index = text.IndexOf(terminator, start, StringComparison.Ordinal);
        return index < 0 ? text.Length : index + terminator.Length;
    }

    private static bool HasAt(string text, int index, string value)
        => text.AsSpan(index).StartsWith(value, StringComparison.Ordinal);

    private static bool HasAtIgnoreCase(string text, int index, string value)
        => text.AsSpan(index).StartsWith(value, StringComparison.OrdinalIgnoreCase);

    private static bool IsNameChar(char c)
        => char.IsLetterOrDigit(c) || c is '_' or '.' or '-' or ':';
}
