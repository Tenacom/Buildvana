// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using Buildvana.Tool.Commands;

namespace Buildvana.Tool.CommandLine;

/// <summary>
/// Represents a raw <c>bv</c> command line, split into its parts.
/// </summary>
/// <param name="Globals">The global options other than <c>--help</c>, read from the tokens before <c>--</c>.</param>
/// <param name="HelpRequested">A value indicating whether <c>--help</c> or <c>-h</c> occurs before <c>--</c>.</param>
/// <param name="Command">The first token before <c>--</c> that is neither an option nor the value of a global option, or
/// <see langword="null"/> if there is no such token.</param>
/// <param name="Positionals">The tokens after the command, up to <c>--</c> or to the next option other than a global
/// option. They start with the name of the subcommand, when the command line gives one.</param>
/// <param name="OptionTokens">The other tokens before <c>--</c>, in command-line order, without global options and their
/// values. They include each positional token written after an option.</param>
/// <param name="Forwarded">The forwarded arguments: every token after the first <c>--</c>, as typed.</param>
internal sealed record ParsedCommandLine(
    GlobalSettings Globals,
    bool HelpRequested,
    string? Command,
    IReadOnlyList<string> Positionals,
    IReadOnlyList<string> OptionTokens,
    IReadOnlyList<string> Forwarded);
