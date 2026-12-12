// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Core;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.CommandLine;

/// <summary>
/// Reads named options out of a flat token list. Each <c>ReadXxx</c> call pulls the matching tokens out of the
/// working set, so after a command has read every option it recognizes, <see cref="Remaining"/> holds whatever
/// was not consumed — empty for a clean parse, non-empty when the user passed something the command does not
/// understand.
/// </summary>
/// <remarks>
/// <para>Matching is case-insensitive across long and short names.</para>
/// <para>Value options accept both the inline <c>--name=value</c> form and the space-separated <c>--name value</c> form.</para>
/// <para>Blank and all-whitespace values are rejected.</para>
/// <para>A value option may appear more than once. <see cref="ReadValue"/> and <see cref="ReadBoolValue"/> return
/// the last value, and <see cref="ReadValues"/> returns every value.</para>
/// </remarks>
internal sealed class CliOptionReader
{
    private readonly List<string> _tokens;
    private readonly List<int> _indices;

    /// <summary>
    /// Initializes a new instance of the <see cref="CliOptionReader"/> class over a copy of the given tokens.
    /// </summary>
    /// <param name="tokens">The tokens to read from.</param>
    public CliOptionReader(IReadOnlyList<string> tokens)
    {
        Guard.IsNotNull(tokens);
        _tokens = [..tokens];
        _indices = [..Enumerable.Range(0, tokens.Count)];
    }

    /// <summary>
    /// Gets the tokens not yet consumed by a <c>ReadXxx</c> call, in their original order.
    /// </summary>
    public IReadOnlyList<string> Remaining => _tokens;

    /// <summary>
    /// Gets the positions, in the token list given to the constructor, of the tokens <see cref="Remaining"/>
    /// holds, in ascending order.
    /// </summary>
    public IReadOnlyList<int> RemainingIndices => _indices;

    /// <summary>
    /// Reads a boolean flag, removing every occurrence from the working set.
    /// </summary>
    /// <param name="longName">The long name, including the leading <c>"--"</c>.</param>
    /// <param name="shortName">The short name, including the leading <c>'-'</c>, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if the flag was present; otherwise, <see langword="false"/>.</returns>
    public bool ReadFlag(string longName, string? shortName = null)
    {
        Guard.IsNotNullOrEmpty(longName);
        var found = false;
        var i = 0;
        while (i < _tokens.Count)
        {
            if (MatchesExact(_tokens[i], longName, shortName))
            {
                found = true;
                RemoveAt(i);
                continue;
            }

            i++;
        }

        return found;
    }

    /// <summary>
    /// Reads a value option and interprets it as a boolean, removing every occurrence (and the consumed value
    /// for the space-separated form) from the working set.
    /// </summary>
    /// <param name="longName">The long name, including the leading <c>"--"</c>.</param>
    /// <param name="shortName">The short name, including the leading <c>'-'</c>, or <see langword="null"/>.</param>
    /// <returns>The parsed value of the last occurrence of the option, or <see langword="null"/> if it was
    /// absent.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The option was given in space-separated form with no following value.</para>
    /// <para>- or -</para>
    /// <para>The value of the option is blank.</para>
    /// <para>- or -</para>
    /// <para>The value of the option is neither <c>true</c> nor <c>false</c>.</para>
    /// </exception>
    public bool? ReadBoolValue(string longName, string? shortName = null)
    {
        var raw = ReadValue(longName, shortName);
        return raw is null ? null
            : bool.TryParse(raw, out var value) ? value
            : throw new BuildFailedException(ExitCodes.Usage, $"Invalid value '{raw}' for {longName}. Expected 'true' or 'false'.");
    }

    /// <summary>
    /// Reads a value option, removing every occurrence (and the consumed value for the space-separated form)
    /// from the working set.
    /// </summary>
    /// <param name="longName">The long name, including the leading <c>"--"</c>.</param>
    /// <param name="shortName">The short name, including the leading <c>'-'</c>, or <see langword="null"/>.</param>
    /// <returns>The last value supplied for the option, or <see langword="null"/> if it was absent.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The option was given in space-separated form with no following value.</para>
    /// <para>- or -</para>
    /// <para>The value of the option is blank.</para>
    /// </exception>
    public string? ReadValue(string longName, string? shortName = null)
        => ReadValues(longName, shortName) is [.., var last] ? last : null;

    /// <summary>
    /// Reads every value of a value option, and removes each occurrence and its value from the working set.
    /// </summary>
    /// <param name="longName">The long name, including the leading <c>"--"</c>.</param>
    /// <param name="shortName">The short name, including the leading <c>'-'</c>, or <see langword="null"/>.</param>
    /// <returns>The values of the option under either name, in command-line order, or an empty list if the option
    /// is absent.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>An occurrence in space-separated form has no token after it.</para>
    /// <para>- or -</para>
    /// <para>An occurrence has a blank value.</para>
    /// </exception>
    public IReadOnlyList<string> ReadValues(string longName, string? shortName = null)
    {
        Guard.IsNotNullOrEmpty(longName);
        List<string> values = [];
        var i = 0;
        while (i < _tokens.Count)
        {
            var token = _tokens[i];
            if (MatchesExact(token, longName, shortName))
            {
                if (i + 1 >= _tokens.Count)
                {
                    throw new BuildFailedException(ExitCodes.Usage, $"Option '{token}' requires a value.");
                }

                values.Add(ReadTokenValue(token, _tokens[i + 1]));
                RemoveRange(i, 2);
                continue;
            }

            if (TryMatchInline(token, longName, shortName, out var inlineValue))
            {
                values.Add(ReadTokenValue(token, inlineValue));
                RemoveAt(i);
                continue;
            }

            i++;
        }

        return values;
    }

    private static bool MatchesExact(string token, string longName, string? shortName)
    {
        var isLong = string.Equals(token, longName, StringComparison.OrdinalIgnoreCase);
        var isShort = shortName is not null && string.Equals(token, shortName, StringComparison.OrdinalIgnoreCase);
        return isLong || isShort;
    }

    private static string ReadTokenValue(string token, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        // `-c=` and `-c ""` fail exactly like a trailing `-c` with nothing after it.
        var separatorIndex = token.IndexOf('=', StringComparison.Ordinal);
        var name = separatorIndex < 0 ? token : token[..separatorIndex];
        throw new BuildFailedException(ExitCodes.Usage, $"Option '{name}' requires a value.");
    }

    private static bool TryMatchInline(string token, string longName, string? shortName, out string value)
    {
        var longPrefix = longName + "=";
        if (token.StartsWith(longPrefix, StringComparison.OrdinalIgnoreCase))
        {
            value = token[longPrefix.Length..];
            return true;
        }

        if (shortName is not null)
        {
            var shortPrefix = shortName + "=";
            if (token.StartsWith(shortPrefix, StringComparison.OrdinalIgnoreCase))
            {
                value = token[shortPrefix.Length..];
                return true;
            }
        }

        value = string.Empty;
        return false;
    }

    private void RemoveAt(int index)
    {
        _tokens.RemoveAt(index);
        _indices.RemoveAt(index);
    }

    private void RemoveRange(int index, int count)
    {
        _tokens.RemoveRange(index, count);
        _indices.RemoveRange(index, count);
    }
}
