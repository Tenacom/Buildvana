// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using System.Text;
using Buildvana.Core.IO;
using Louis.Fluency;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Provides the file I/O and the splice shared by <see cref="MsBuildPackageItemEditor"/> and
/// <see cref="AppDirectiveEditor"/>.
/// </summary>
internal static class TextSpliceHelper
{
    /// <summary>
    /// Reads the whole text of a file, with the encoding to write it back with.
    /// </summary>
    /// <param name="path">The path of the file to read.</param>
    /// <returns>The text, and the encoding of the file. A file without a byte order mark gives UTF-8 without a
    /// byte order mark.</returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">The file could not be opened.</exception>
    /// <exception cref="DecoderFallbackException">The file has no byte order mark, and is not valid
    /// UTF-8.</exception>
    public static (string Text, Encoding Encoding) ReadAllTextWithEncoding(string path)
    {
        using var reader = UserFile.OpenText(path, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true);
        var text = reader.ReadToEnd();
        return (text, reader.CurrentEncoding);
    }

    /// <summary>
    /// Applies a set of edits to a text.
    /// </summary>
    /// <param name="text">The text to edit.</param>
    /// <param name="edits">The edits to apply, in any order. No two edits may overlap.</param>
    /// <returns>The edited text.</returns>
    public static string ApplyEdits(string text, IReadOnlyList<TextEdit> edits)
        => new StringBuilder(text)

            // Apply in descending start order, so that an applied edit never shifts the start of a pending one.
            .ForEach(
                edits.OrderByDescending(static e => e.Start),
                static (builder, edit) => builder.Remove(edit.Start, edit.Length).Insert(edit.Start, edit.Text))
            .ToString();
}
