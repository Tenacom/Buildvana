// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Buildvana.Core;
using Buildvana.Tool.CommandLine;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Infrastructure.Execution;

/// <summary>
/// Checks the command line of a command against the options and arguments the command declares.
/// </summary>
internal static class CommandArgumentValidator
{
    /// <summary>
    /// Validates the parsed command line against the dispatched command's argument rules, and binds its tokens.
    /// </summary>
    /// <param name="command">The command being dispatched.</param>
    /// <param name="parsed">The parsed command line.</param>
    /// <param name="positionals">The positional tokens left over after command resolution.</param>
    /// <returns>The tokens the command receives: its options, its positionals, and the forwarded tokens.</returns>
    /// <exception cref="BuildFailedException">An argument is not valid for the command.</exception>
    public static CommandParameters Validate(
        CommandRegistration command,
        ParsedCommandLine parsed,
        IReadOnlyList<string> positionals)
    {
        Guard.IsNotNull(command);
        Guard.IsNotNull(parsed);
        Guard.IsNotNull(positionals);
        if (parsed.Forwarded.Count > 0 && !command.ForwardsArguments)
        {
            throw new BuildFailedException(
                ExitCodes.Usage,
                $"Command '{command.Name}' does not forward arguments; remove the '--' separator and everything after it.");
        }

        var arguments = DeclaredArguments(command);
        var reader = new CliOptionReader(parsed.OptionTokens);
        ConsumeDeclaredOptions(reader, command);
        var strays = reader.Remaining;
        var bound = BindPositionals(command, arguments, positionals, strays);
        for (var i = bound.Count; i < arguments.Count; i++)
        {
            if (arguments[i].Required)
            {
                throw new BuildFailedException(
                    ExitCodes.Usage,
                    $"Missing required argument <{arguments[i].Name}> for command '{command.Name}'.");
            }
        }

        return new CommandParameters(WithoutStrays(parsed.OptionTokens, reader.RemainingIndices), bound, parsed.Forwarded);
    }

    private static IReadOnlyList<BvArgumentAttribute> DeclaredArguments(CommandRegistration command)
    {
        if (command.SettingsType is null)
        {
            return [];
        }

        return [
            .. command.SettingsType
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Select(static p => p.GetCustomAttribute<BvArgumentAttribute>())
                .OfType<BvArgumentAttribute>(),
        ];
    }

    private static void ConsumeDeclaredOptions(CliOptionReader reader, CommandRegistration command)
    {
        foreach (var option in DeclaredOptions(command))
        {
            foreach (var name in option.LongNames.Concat(option.ShortNames))
            {
                if (option.ValueName is null)
                {
                    _ = reader.ReadFlag(name);
                }
                else
                {
                    _ = reader.ReadValue(name);
                }
            }
        }
    }

    private static IEnumerable<BvOptionAttribute> DeclaredOptions(CommandRegistration command)
    {
        if (command.SettingsType is null)
        {
            return [];
        }

        return command.SettingsType
            .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(static p => p.GetCustomAttribute<BvOptionAttribute>())
            .OfType<BvOptionAttribute>();
    }

    // A stray is a token no declared option consumed: either an operand written after an option, or an option
    // the command does not declare. Strays are examined in command-line order, and so is the positional the
    // command walk left, which precedes every stray. A botched command line therefore names its first
    // offending token, whichever of the two kinds it is: `bv clean junk --bogus` names `junk`, and
    // `bv clean --bogus junk` names `--bogus`.
    private static List<string> BindPositionals(
        CommandRegistration command,
        IReadOnlyList<BvArgumentAttribute> arguments,
        IReadOnlyList<string> positionals,
        IReadOnlyList<string> strays)
    {
        var bounded = arguments is not [.., { Variadic: true }];
        if (bounded && positionals.Count > arguments.Count)
        {
            throw UnexpectedArgument(positionals[arguments.Count], command);
        }

        var bound = new List<string>(positionals);
        foreach (var stray in strays)
        {
            if (CliArgSplitter.IsOption(stray))
            {
                throw UsageError($"Unknown option '{stray}' for command '{command.Name}'.", stray, command);
            }

            if (bounded && bound.Count == arguments.Count)
            {
                throw UnexpectedArgument(stray, command);
            }

            bound.Add(stray);
        }

        return bound;
    }

    private static BuildFailedException UnexpectedArgument(string token, CommandRegistration command)
        => UsageError($"Unexpected argument '{token}' for command '{command.Name}'.", token, command);

    // A command that forwards arguments suggests forwarding the token, because a user who writes a `dotnet`
    // option before `--` most likely meant it for `dotnet`.
    private static BuildFailedException UsageError(string message, string token, CommandRegistration command)
    {
        var fullMessage = command.ForwardsArguments
            ? $"{message} Forward arguments to dotnet after '--', e.g. 'bv {command.Name} -- {token}'."
            : message;
        return new(ExitCodes.Usage, fullMessage);
    }

    // The option tokens the command receives: the given tokens minus the strays, which by this point are all
    // operands. A stray goes by its position in the token list, because the same text can be both a stray and
    // the value a declared option consumed: in `--to V --check V` the first `V` belongs to `--to`, and dropping
    // it instead of the second would leave `--to --check V` for the command's own `Parse` to misread.
    private static IReadOnlyList<string> WithoutStrays(IReadOnlyList<string> tokens, IReadOnlyList<int> strayIndices)
    {
        if (strayIndices.Count == 0)
        {
            return tokens;
        }

        var result = new List<string>(tokens.Count - strayIndices.Count);
        var strayIndex = 0;
        for (var i = 0; i < tokens.Count; i++)
        {
            if (strayIndex < strayIndices.Count && strayIndices[strayIndex] == i)
            {
                strayIndex++;
                continue;
            }

            result.Add(tokens[i]);
        }

        return result;
    }
}
