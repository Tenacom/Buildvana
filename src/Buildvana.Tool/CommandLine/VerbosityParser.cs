// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.CommandLine;

/// <summary>
/// Provides a method that reads the value of the <c>--verbosity</c> global option.
/// </summary>
internal static class VerbosityParser
{
    /// <summary>
    /// Converts a value of the <c>--verbosity</c> global option to a verbosity level.
    /// </summary>
    /// <param name="raw">The value of the option, such as <c>minimal</c> or <c>m</c>, in any casing.</param>
    /// <returns>The verbosity level named by <paramref name="raw"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="raw"/> is <see langword="null"/>.</exception>
    /// <exception cref="BuildFailedException"><paramref name="raw"/> names no verbosity level.</exception>
    public static Verbosity Parse(string raw)
    {
        Guard.IsNotNull(raw);
        return raw.ToUpperInvariant() switch {
            "QUIET" or "Q" => Verbosity.Quiet,
            "MINIMAL" or "M" => Verbosity.Minimal,
            "NORMAL" or "N" => Verbosity.Normal,
            "DETAILED" or "D" => Verbosity.Detailed,
            "DIAGNOSTIC" or "DIAG" => Verbosity.Diagnostic,
            _ => throw new BuildFailedException(
                ExitCodes.Usage,
                $"Unknown verbosity level '{raw}'. Use one of: [q]uiet, [m]inimal, [n]ormal, [d]etailed, [diag]nostic."),
        };
    }
}
