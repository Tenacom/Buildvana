// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Globalization;
using System.Text;
using Louis.Diagnostics;
using Louis.Processes;
using Louis.Text;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Provides the message that describes a failed run of a child process to a user.
/// </summary>
internal static class ProcessFailureMessage
{
    private const int HeadLines = 20;
    private const int TailLines = 20;

    /// <summary>
    /// Creates a message that describes a failed run of a child process to a user.
    /// </summary>
    /// <param name="executable">The name or the path of the program, as the message names it.</param>
    /// <param name="result">The outcome of the run.</param>
    /// <returns>
    /// <para>A text that names the program and its exit code, then shows the command line of the run.</para>
    /// <para>The text then shows the standard output and the standard error of the process, each when it holds a line
    /// that is not blank.</para>
    /// <para>A stream of more than 41 lines appears as its first 20 lines and its last 20 lines, with the count of the lines
    /// left out between them.</para>
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <para><paramref name="executable"/> is <see langword="null"/>.</para>
    /// <para>- or -</para>
    /// <para><paramref name="result"/> is <see langword="null"/>.</para>
    /// </exception>
    public static string Format(string executable, ProcessResult result)
    {
        Param.NotNull(executable);
        Param.NotNull(result);

        var message = new StringBuilder()
            .AppendLine(CultureInfo.InvariantCulture, $"Command '{executable}' exited with code {result.ExitCode}.")
            .AppendLine("=== full command line ===")
            .AppendLine(result.CommandLine);
        AppendStream(message, "stdout", result.StandardOutput);
        AppendStream(message, "stderr", result.StandardError);
        return message.ToString();
    }

    private static void AppendStream(StringBuilder message, string name, string text)
    {
        var clipping = text.ComputeLineClipping(HeadLines, TailLines);
        if (clipping.HeadLineCount == 0)
        {
            return;
        }

        if (clipping.OmittedLineCount == 0)
        {
            message.AppendLine(CultureInfo.InvariantCulture, $"=== {name} ===");
            AppendLines(message, text.AsSpan(clipping.Head));
            return;
        }

        var totalLines = clipping.HeadLineCount + clipping.OmittedLineCount + clipping.TailLineCount;
        var counts = $"{totalLines} total lines, displaying first {clipping.HeadLineCount} and last {clipping.TailLineCount}";
        message.AppendLine(CultureInfo.InvariantCulture, $"=== {name} ({counts}) ===");
        AppendLines(message, text.AsSpan(clipping.Head));
        message.AppendLine(CultureInfo.InvariantCulture, $"=== ... {clipping.OmittedLineCount} lines truncated ... ===");
        AppendLines(message, text.AsSpan(clipping.Tail));
    }

    // The last line of a text has no terminator when the text ends without one.
    private static void AppendLines(StringBuilder message, ReadOnlySpan<char> lines)
    {
        message.Append(lines);
        if (lines is not [.., '\n' or '\r'])
        {
            message.AppendLine();
        }
    }
}
