// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using Buildvana.Core;
using Buildvana.Tool.Commands;
using Louis.Diagnostics;

namespace Buildvana.Tool.CommandLine;

/// <summary>
/// Provides methods that split a raw <c>bv</c> command line into its parts.
/// </summary>
internal static class CliArgSplitter
{
    /// <summary>
    /// Splits a raw <c>bv</c> command line into its parts.
    /// </summary>
    /// <param name="args">The arguments of the command line, as <c>Main</c> receives them.</param>
    /// <returns>The command line, split into its parts.</returns>
    /// <exception cref="BuildFailedException">The last token before <c>--</c> is <c>-v</c> or <c>--verbosity</c>, with no
    /// value after it.</exception>
    public static ParsedCommandLine Split(IReadOnlyList<string> args)
    {
        Param.NotNull(args);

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
    /// Determines whether a token has the form of an option.
    /// </summary>
    /// <param name="token">The token to examine.</param>
    /// <returns><see langword="true"/> if <paramref name="token"/> starts with <c>-</c>; otherwise, <see langword="false"/>.</returns>
    public static bool IsOption(string token)
    {
        Param.NotNull(token);
        return token.StartsWith('-');
    }

    private static (IReadOnlyList<string> Working, IReadOnlyList<string> Forwarded) SplitOnSeparator(
        IReadOnlyList<string> args)
    {
        var separatorIndex = -1;
        for (var i = 0; i < args.Count; i++)
        {
            if (!string.Equals(args[i], "--", StringComparison.Ordinal))
            {
                continue;
            }

            separatorIndex = i;
            break;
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

    private static (string? Command, IReadOnlyList<string> Positionals, IReadOnlyList<string> OptionTokens) Classify(
        IReadOnlyList<string> residue)
    {
        var commandIndex = -1;
        for (var i = 0; i < residue.Count; i++)
        {
            if (IsOption(residue[i]))
            {
                continue;
            }

            commandIndex = i;
            break;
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
