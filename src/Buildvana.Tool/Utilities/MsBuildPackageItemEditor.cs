// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Core.IO;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Reads, rewrites, and removes package items in MSBuild files, by splicing text.
/// </summary>
/// <remarks>
/// <para>The editor reads each element of an item type named by the caller, with a non-empty <c>Include</c>
/// attribute and a <c>Version</c> value. The <c>Version</c> value is an attribute or a child element. When an
/// element has both, the editor reads the attribute. The editor evaluates nothing, so it reads an item whatever
/// its condition. It skips an item inside a comment.</para>
/// <para>A rewrite or a removal changes no byte of the file outside the package item. The file keeps its
/// encoding and its byte order mark.</para>
/// </remarks>
internal static partial class MsBuildPackageItemEditor
{
    /// <summary>
    /// Reads the package items of the given item types from a file.
    /// </summary>
    /// <param name="path">The path of the file to read.</param>
    /// <param name="itemTypes">The item types to read, such as <c>PackageVersion</c>.</param>
    /// <returns>The package items, in document order.</returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">The file could not be opened.</exception>
    /// <exception cref="System.Text.DecoderFallbackException">The file has no byte order mark, and is not valid
    /// UTF-8.</exception>
    public static IReadOnlyList<MsBuildPackageItem> ReadItems(string path, IReadOnlyCollection<string> itemTypes)
    {
        Guard.IsNotNull(path);
        Guard.IsNotNull(itemTypes);
        var (text, _) = TextSpliceHelper.ReadAllTextWithEncoding(path);
        return [.. Scan(text, itemTypes).Select(m => m.Item)];
    }

    /// <summary>
    /// Rewrites the version texts of the package items of the given item types in a file.
    /// </summary>
    /// <param name="path">The path of the file to edit.</param>
    /// <param name="itemTypes">The item types to rewrite, such as <c>PackageVersion</c>.</param>
    /// <param name="getNewVersionText">A function called once per package item, in document order. It returns
    /// the new version text, or <see langword="null"/> to leave the item as it is. A text equal to the current
    /// one also leaves the item as it is.</param>
    /// <returns><see langword="true"/> if the method wrote the file; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">The file could not be opened or written.</exception>
    /// <exception cref="System.Text.DecoderFallbackException">The file has no byte order mark, and is not valid
    /// UTF-8.</exception>
    public static bool RewriteVersions(
        string path,
        IReadOnlyCollection<string> itemTypes,
        Func<MsBuildPackageItem, string?> getNewVersionText)
    {
        Guard.IsNotNull(path);
        Guard.IsNotNull(itemTypes);
        Guard.IsNotNull(getNewVersionText);
        var (text, encoding) = TextSpliceHelper.ReadAllTextWithEncoding(path);
        var edits = new List<TextEdit>();
        foreach (var match in Scan(text, itemTypes))
        {
            var newVersionText = getNewVersionText(match.Item);
            if (newVersionText is not null && !string.Equals(newVersionText, match.Item.VersionText, StringComparison.Ordinal))
            {
                edits.Add(new TextEdit(match.VersionStart, match.Item.VersionText.Length, newVersionText));
            }
        }

        if (edits.Count == 0)
        {
            return false;
        }

        UserFile.WriteAllText(path, TextSpliceHelper.ApplyEdits(text, edits), encoding);
        return true;
    }
}
