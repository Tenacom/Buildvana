// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Core;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.CommandLine;

/// <summary>
/// Reads options out of a list of tokens, and removes each token it reads.
/// </summary>
/// <remarks>
/// <para>The name of an option matches in any casing. The value of an option may follow its name in the same token,
/// as in <c>--name=value</c>, or in the next token, as in <c>--name value</c>.</para>
/// </remarks>
internal sealed class CliOptionReader
{
    private readonly List<string> _tokens;
    private readonly List<int> _indices;

    /// <summary>
    /// Initializes a new instance of the <see cref="CliOptionReader"/> class with the specified tokens.
    /// </summary>
    /// <param name="tokens">The tokens to read options from. The reader removes tokens from a copy, and leaves the list
    /// unchanged.</param>
    public CliOptionReader(IReadOnlyList<string> tokens)
    {
        Guard.IsNotNull(tokens);
        _tokens = [..tokens];
        _indices = [..Enumerable.Range(0, tokens.Count)];
    }

    /// <summary>
    /// Gets the tokens not read yet, in their original order.
    /// </summary>
    public IReadOnlyList<string> Remaining => _tokens;

    /// <summary>
    /// Gets the position of each token of <see cref="Remaining"/> in the list passed to the constructor, in ascending order.
    /// </summary>
    public IReadOnlyList<int> RemainingIndices => _indices;

    /// <summary>
    /// Reads an option that takes no value, and removes each of its occurrences from <see cref="Remaining"/>.
    /// </summary>
    /// <param name="longName">The long name of the option, with its leading <c>--</c>.</param>
    /// <param name="shortName">The short name of the option, with its leading <c>-</c>, or <see langword="null"/> when the
    /// option has none.</param>
    /// <returns><see langword="true"/> if the option occurs at least once; otherwise, <see langword="false"/>.</returns>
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
    /// Reads an option that takes a Boolean value, and removes each occurrence and its value from <see cref="Remaining"/>.
    /// </summary>
    /// <param name="longName">The long name of the option, with its leading <c>--</c>.</param>
    /// <param name="shortName">The short name of the option, with its leading <c>-</c>, or <see langword="null"/> when the
    /// option has none.</param>
    /// <returns>The last value of the option, or <see langword="null"/> if the option is absent.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The last token is the option, with no value after it.</para>
    /// <para>- or -</para>
    /// <para>The last value of the option is neither <c>true</c> nor <c>false</c>.</para>
    /// </exception>
    public bool? ReadBoolValue(string longName, string? shortName = null)
    {
        var raw = ReadValue(longName, shortName);
        return raw is null ? null
            : bool.TryParse(raw, out var value) ? value
            : throw new BuildFailedException(ExitCodes.Usage, $"Invalid value '{raw}' for {longName}. Expected 'true' or 'false'.");
    }

    /// <summary>
    /// Reads an option that takes a value, and removes each occurrence and its value from <see cref="Remaining"/>.
    /// </summary>
    /// <param name="longName">The long name of the option, with its leading <c>--</c>.</param>
    /// <param name="shortName">The short name of the option, with its leading <c>-</c>, or <see langword="null"/> when the
    /// option has none.</param>
    /// <returns>The last value of the option as given, even when blank, or <see langword="null"/> if the option is
    /// absent.</returns>
    /// <exception cref="BuildFailedException">The last token is the option, with no value after it.</exception>
    public string? ReadValue(string longName, string? shortName = null)
        => ReadValues(longName, shortName) is [.., var last] ? last : null;

    /// <summary>
    /// Reads every value of an option that takes a value, and removes each occurrence and its value from
    /// <see cref="Remaining"/>.
    /// </summary>
    /// <param name="longName">The long name of the option, with its leading <c>--</c>.</param>
    /// <param name="shortName">The short name of the option, with its leading <c>-</c>, or <see langword="null"/> when the
    /// option has none.</param>
    /// <returns>The values of the option as given, even when blank, in command-line order. The list is empty if the
    /// option is absent.</returns>
    /// <exception cref="BuildFailedException">The last token is the option, with no value after it.</exception>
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

                values.Add(_tokens[i + 1]);
                RemoveRange(i, 2);
                continue;
            }

            if (TryMatchInline(token, longName, shortName, out var inlineValue))
            {
                values.Add(inlineValue);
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
