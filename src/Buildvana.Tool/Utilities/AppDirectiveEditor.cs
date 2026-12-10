// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Core.IO;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Reads and rewrites the <c>#:package</c> and <c>#:sdk</c> directives of a file-based app, by splicing text.
/// </summary>
/// <remarks>
/// <para>The editor reads directives up to the first line that is not blank, a comment, or a <c>#:</c>
/// directive. A <c>#!</c> line at the start of the file does not stop the reading either. The editor skips a
/// malformed directive.</para>
/// <para>A rewrite changes no byte of the file outside the version text. The file keeps its encoding and its
/// byte order mark.</para>
/// </remarks>
internal static partial class AppDirectiveEditor
{
    /// <summary>
    /// Reads the <c>#:package</c> and <c>#:sdk</c> directives of a file-based app.
    /// </summary>
    /// <param name="path">The path of the file to read.</param>
    /// <returns>The directives, in document order, those without a version included.</returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">The file could not be opened.</exception>
    /// <exception cref="System.Text.DecoderFallbackException">The file has no byte order mark, and is not valid
    /// UTF-8.</exception>
    public static IReadOnlyList<AppDirective> ReadDirectives(string path)
    {
        Guard.IsNotNull(path);
        var (text, _) = TextSpliceHelper.ReadAllTextWithEncoding(path);
        return [.. Scan(text).Select(m => m.Directive)];
    }

    /// <summary>
    /// Rewrites the version texts of the <c>#:package</c> and <c>#:sdk</c> directives of a file-based app.
    /// </summary>
    /// <param name="path">The path of the file to edit.</param>
    /// <param name="getNewVersionText">A function called once per directive with a version text, in document
    /// order. Its second argument is the version text. It returns the new version text, or
    /// <see langword="null"/> to leave the directive as it is. A text equal to the current one also leaves the
    /// directive as it is.</param>
    /// <returns><see langword="true"/> if the method wrote the file; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">The file could not be opened or written.</exception>
    /// <exception cref="System.Text.DecoderFallbackException">The file has no byte order mark, and is not valid
    /// UTF-8.</exception>
    public static bool RewriteVersions(string path, Func<AppDirective, string, string?> getNewVersionText)
    {
        Guard.IsNotNull(path);
        Guard.IsNotNull(getNewVersionText);
        var (text, encoding) = TextSpliceHelper.ReadAllTextWithEncoding(path);
        var edits = new List<TextEdit>();
        foreach (var match in Scan(text))
        {
            if (match.Directive.VersionText is not { } versionText)
            {
                continue;
            }

            var newVersionText = getNewVersionText(match.Directive, versionText);
            if (newVersionText is not null && !string.Equals(newVersionText, versionText, StringComparison.Ordinal))
            {
                edits.Add(new TextEdit(match.VersionStart, versionText.Length, newVersionText));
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
