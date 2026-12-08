// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Spectre.Console;

namespace Buildvana.Tool.Infrastructure;

/// <summary>
/// Provides extension methods for <see cref="IAnsiConsole"/>.
/// </summary>
internal static class AnsiConsoleExtensions
{
    /// <param name="this">The console to configure.</param>
    extension(IAnsiConsole @this)
    {
        /// <summary>
        /// Removes the width limit of the console when its output is not a terminal.
        /// </summary>
        /// <remarks>
        /// <para>When the output of the console is not a terminal, Spectre.Console takes 80 columns as the width
        /// of the console, and breaks every longer line. In that case, this method sets the width to
        /// <see cref="int.MaxValue"/>, so that the console writes each line whole.</para>
        /// <para>When the output is a terminal, this method leaves the width alone. The console keeps breaking
        /// lines at the width of the terminal.</para>
        /// </remarks>
        public void RemoveWidthLimitWhenRedirected()
        {
            if (!@this.Profile.Out.IsTerminal)
            {
                @this.Profile.Width = int.MaxValue;
            }
        }
    }
}
