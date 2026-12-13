// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;

namespace Buildvana.Tool.CommandLine;

/// <summary>
/// Represents the tokens of a command line for its command, checked against the options and arguments declared by the
/// command.
/// </summary>
/// <param name="Options">The tokens of the options of the command, with their values, in command-line order. Each
/// occurrence after <c>--</c> of an option read by the command among its forwarded arguments comes last.</param>
/// <param name="Positionals">The positional tokens of the command line, in command-line order, without the names of the
/// command and its subcommand.</param>
/// <param name="Forwarded">The forwarded arguments, as typed, without the options read by the command among them.</param>
internal sealed record CommandParameters(
    IReadOnlyList<string> Options,
    IReadOnlyList<string> Positionals,
    // ReSharper disable once NotAccessedPositionalProperty.Global -- false positive: Forwarded is read by CommandLineOverridesParser
    IReadOnlyList<string> Forwarded);
