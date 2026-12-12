// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using Buildvana.Core;
using Buildvana.Tool.Commands;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.CommandLine;

/// <summary>
/// Splits a raw <c>bv</c> command line into its parts (see <see cref="ParsedCommandLine"/>). The pipeline is:
/// find the first <c>--</c> (every token after it is a forwarded argument); strip globals and <c>--help</c>/<c>-h</c>
/// from the tokens before it; then classify the residue — the first non-option token is the command, the
/// non-option tokens immediately following it are positionals, and everything else is left for the command to parse.
/// </summary>
/// <remarks>
/// <para>An operand written after an option therefore starts out among the option tokens. Which options take a
/// value is declared on the dispatched command's settings type, which is not known here, so
/// <see cref="Buildvana.Tool.Infrastructure.Execution.CommandArgumentValidator"/> completes the split once the
/// command is resolved.</para>
/// </remarks>
internal static class CliArgSplitter
{
    /// <summary>
    /// Splits the given raw arguments.
    /// </summary>
    /// <param name="args">The raw command-line arguments, as received by <c>Main</c>.</param>
    /// <returns>The structured <see cref="ParsedCommandLine"/>.</returns>
    /// <exception cref="BuildFailedException">A value-bearing global was given with no following value.</exception>
    public static ParsedCommandLine Split(IReadOnlyList<string> args)
    {
        Guard.IsNotNull(args);

        var (working, forwarded) = SplitOnSeparator(args);

        var reader = new CliOptionReader(working);
        var verbosity = reader.ReadValue("--verbosity", "-v");
        var color = reader.ReadFlag("--color");
        var noColor = reader.ReadFlag("--no-color");
        var nologo = reader.ReadFlag("--nologo");
        var skipSdkCheck = reader.ReadFlag("--skip-sdk-check");
        var skipDelegation = reader.ReadFlag("--skip-delegation");
        var version = reader.ReadFlag("--version");
        var helpRequested = reader.ReadFlag("--help", "-h");
        var globals = new GlobalSettings(verbosity, color, noColor, nologo, skipSdkCheck, skipDelegation, version);

        var (command, positionals, optionTokens) = Classify(reader.Remaining);
        return new ParsedCommandLine(globals, helpRequested, command, positionals, optionTokens, forwarded);
    }

    /// <summary>
    /// Tells whether a token has the shape of an option, that is, whether it starts with <c>'-'</c>.
    /// </summary>
    /// <param name="token">The token to examine.</param>
    /// <returns><see langword="true"/> if the token starts with <c>'-'</c>; otherwise, <see langword="false"/>.</returns>
    public static bool IsOption(string token)
    {
        Guard.IsNotNull(token);
        return token.StartsWith('-');
    }

    private static (IReadOnlyList<string> Working, IReadOnlyList<string> Forwarded) SplitOnSeparator(IReadOnlyList<string> args)
    {
        var separatorIndex = -1;
        for (var i = 0; i < args.Count; i++)
        {
            if (string.Equals(args[i], "--", StringComparison.Ordinal))
            {
                separatorIndex = i;
                break;
            }
        }

        if (separatorIndex < 0)
        {
            return ([..args], []);
        }

        var working = new List<string>(separatorIndex);
        for (var i = 0; i < separatorIndex; i++)
        {
            working.Add(args[i]);
        }

        var forwarded = new List<string>(args.Count - separatorIndex - 1);
        for (var i = separatorIndex + 1; i < args.Count; i++)
        {
            forwarded.Add(args[i]);
        }

        return (working, forwarded);
    }

    private static (string? Command, IReadOnlyList<string> Positionals, IReadOnlyList<string> OptionTokens) Classify(IReadOnlyList<string> residue)
    {
        var commandIndex = -1;
        for (var i = 0; i < residue.Count; i++)
        {
            if (!IsOption(residue[i]))
            {
                commandIndex = i;
                break;
            }
        }

        if (commandIndex < 0)
        {
            return (null, [], [..residue]);
        }

        var positionalEnd = commandIndex + 1;
        while (positionalEnd < residue.Count && !IsOption(residue[positionalEnd]))
        {
            positionalEnd++;
        }

        var positionals = new List<string>(positionalEnd - commandIndex - 1);
        for (var i = commandIndex + 1; i < positionalEnd; i++)
        {
            positionals.Add(residue[i]);
        }

        var optionTokens = new List<string>();
        for (var i = 0; i < commandIndex; i++)
        {
            optionTokens.Add(residue[i]);
        }

        for (var i = positionalEnd; i < residue.Count; i++)
        {
            optionTokens.Add(residue[i]);
        }

        return (residue[commandIndex], positionals, optionTokens);
    }
}
