// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using Buildvana.Core.IO;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Utilities;

partial class MsBuildPackageItemEditor
{
    /// <summary>
    /// Removes package items of the given item types from a file.
    /// </summary>
    /// <param name="path">The path of the file to edit.</param>
    /// <param name="itemTypes">The item types to remove, such as <c>PackageVersion</c>.</param>
    /// <param name="shouldRemove">A function called once per package item, in document order. It returns
    /// <see langword="true"/> to remove the item. The method skips an element whose end tag is missing.</param>
    /// <returns><see langword="true"/> if the method wrote the file; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">The file could not be opened or written.</exception>
    /// <exception cref="System.Text.DecoderFallbackException">The file has no byte order mark, and is not valid
    /// UTF-8.</exception>
    /// <remarks>
    /// <para>When an element is alone on its line, the method removes the whole line. Otherwise, it removes the
    /// element alone. An item group left with no items stays in the file.</para>
    /// </remarks>
    public static bool RemoveItems(
        string path,
        IReadOnlyCollection<string> itemTypes,
        Func<MsBuildPackageItem, bool> shouldRemove)
    {
        Guard.IsNotNull(path);
        Guard.IsNotNull(itemTypes);
        Guard.IsNotNull(shouldRemove);
        var (text, encoding) = TextSpliceHelper.ReadAllTextWithEncoding(path);
        var edits = new List<TextEdit>();
        foreach (var match in Scan(text, itemTypes))
        {
            // The end of an element without an end tag is a guess, and a wrong guess deletes the text after it.
            if (match.ElementEnd >= 0 && shouldRemove(match.Item))
            {
                edits.Add(RemovalOf(text, match));
            }
        }

        if (edits.Count == 0)
        {
            return false;
        }

        UserFile.WriteAllText(path, TextSpliceHelper.ApplyEdits(text, edits), encoding);
        return true;
    }

    private static TextEdit RemovalOf(string text, ItemMatch match)
    {
        var lineStart = StartOfLine(text, match.ElementStart);
        var lineEnd = EndOfLine(text, match.ElementEnd);
        var isAlone = IsWhiteSpace(text, lineStart, match.ElementStart) && IsWhiteSpace(text, match.ElementEnd, lineEnd);
        return isAlone
            ? new TextEdit(lineStart, lineEnd - lineStart, string.Empty)
            : new TextEdit(match.ElementStart, match.ElementEnd - match.ElementStart, string.Empty);
    }

    private static int StartOfLine(string text, int index)
    {
        for (var i = index - 1; i >= 0; i--)
        {
            if (text[i] == '\n')
            {
                return i + 1;
            }
        }

        return 0;
    }

    private static int EndOfLine(string text, int index)
    {
        var lineEnd = text.IndexOf('\n', index);
        return lineEnd < 0 ? text.Length : lineEnd + 1;
    }

    private static bool IsWhiteSpace(string text, int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            if (!char.IsWhiteSpace(text[i]))
            {
                return false;
            }
        }

        return true;
    }
}
