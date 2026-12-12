// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;

namespace Buildvana.Tool.CommandLine;

/// <summary>
/// DI singleton holding the non-global command-line tokens for the dispatched command: the options it should
/// parse, its positional parameters, and the tokens given after the <c>--</c> separator. <see cref="CliArgSplitter"/>
/// splits the command line, and <see cref="Buildvana.Tool.Infrastructure.Execution.CommandArgumentValidator"/>
/// tells the command's options from its positionals, which takes the command's own declarations.
/// </summary>
/// <param name="Options">The option tokens to parse: the non-global, non-positional tokens before <c>--</c>, then
/// each option read by the command among its forwarded arguments. Empty when none were given.</param>
/// <param name="Positionals">The positional tokens for the command to bind: those left over after command
/// resolution, plus every operand written after an option. Empty when none were given.</param>
/// <param name="Forwarded">The forwarded arguments, as typed, less the options read by the command among them.
/// Empty when none were given.</param>
internal sealed record CommandParameters(
    IReadOnlyList<string> Options,
    IReadOnlyList<string> Positionals,
    // ReSharper disable once NotAccessedPositionalProperty.Global -- false positive: Forwarded is read by CommandLineOverridesParser
    IReadOnlyList<string> Forwarded);
