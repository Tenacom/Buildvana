// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Buildvana.Core.IO;

namespace Buildvana.Tool.Services;

/// <summary>
/// Represents the line endings and the final newline of a tool manifest. This class cannot be inherited.
/// </summary>
/// <remarks>
/// <para>Read the format before another program, such as the .NET CLI, writes the tool manifest. Then apply the
/// format to the written file.</para>
/// </remarks>
internal sealed class ToolManifestFormat
{
    private readonly string? _originalText;
    private readonly string _newLine;
    private readonly bool _hasFinalNewline;

    private ToolManifestFormat(string? originalText, string newLine, bool hasFinalNewline)
    {
        _originalText = originalText;
        _newLine = newLine;
        _hasFinalNewline = hasFinalNewline;
    }

    /// <summary>
    /// Reads the format of a tool manifest.
    /// </summary>
    /// <param name="path">The path of the tool manifest.</param>
    /// <returns>
    /// <para>The format of the tool manifest.</para>
    /// <para>For a file with mixed line endings, the format has the first line ending of the file.</para>
    /// <para>For a file of one line, without a line ending, the format has LF line endings and no final
    /// newline.</para>
    /// <para>For a missing file, the format has LF line endings and a final newline.</para>
    /// </returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">The file could not be read.</exception>
    public static ToolManifestFormat Read(string path)
    {
        if (!UserFile.Exists(path))
        {
            return new ToolManifestFormat(null, "\n", hasFinalNewline: true);
        }

        var text = UserFile.ReadAllText(path);
        var firstNewline = text.IndexOf('\n', StringComparison.Ordinal);
        var isCrLf = firstNewline > 0 && text[firstNewline - 1] == '\r';
        return new ToolManifestFormat(text, isCrLf ? "\r\n" : "\n", text.EndsWith('\n'));
    }

    /// <summary>
    /// Gives this format to a tool manifest.
    /// </summary>
    /// <param name="path">The path of the tool manifest.</param>
    /// <exception cref="Buildvana.Core.BuildFailedException">
    /// <para>The file could not be read.</para>
    /// <para>- or -</para>
    /// <para>The file could not be written.</para>
    /// </exception>
    /// <remarks>
    /// <para>When the text of the file is the same as when the format was read, the method leaves the file alone.
    /// Mixed line endings then stay in the file.</para>
    /// <para>When the file does not exist, the method does nothing.</para>
    /// </remarks>
    public void Apply(string path)
    {
        if (!UserFile.Exists(path))
        {
            return;
        }

        // A file that still has its original text needs no write, even when its line endings are mixed.
        var text = UserFile.ReadAllText(path);
        if (string.Equals(text, _originalText, StringComparison.Ordinal))
        {
            return;
        }

        var formatted = text.TrimEnd('\r', '\n').ReplaceLineEndings(_newLine) + (_hasFinalNewline ? _newLine : string.Empty);
        if (!string.Equals(text, formatted, StringComparison.Ordinal))
        {
            UserFile.WriteAllText(path, formatted);
        }
    }
}
