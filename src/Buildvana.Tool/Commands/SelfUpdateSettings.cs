// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.ComponentModel;
using Buildvana.Core;
using Buildvana.Tool.CommandLine;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Commands;

/// <summary>
/// Represents the options of <c>bv self-update</c>.
/// </summary>
internal sealed class SelfUpdateSettings
{
    /// <summary>
    /// Gets a value indicating whether the update may lower a Buildvana version that is above the target version.
    /// </summary>
    [BvOption("--force")]
    [Description("Update the repository's Buildvana versions even when they are newer than the target version (downgrade).")]
    public bool Force { get; init; }

    /// <summary>
    /// Gets a value indicating whether the target version is the latest version on the package sources,
    /// prereleases included.
    /// </summary>
    [BvOption("--preview")]
    [Description("Update to the latest version on the package sources, prereleases included.")]
    public bool Preview { get; init; }

    /// <summary>
    /// Gets a value indicating whether the target version is the version of the local bv.
    /// </summary>
    [BvOption("--repair")]
    [Description("Update the repository to the bv version that the tool manifest states, without asking the package sources.")]
    public bool Repair { get; init; }

    /// <summary>
    /// Gets the text of the <c>--to</c> option, or <see langword="null"/> when the option is not given.
    /// </summary>
    [BvOption("--to <VERSION>")]
    [Description("Update the repository to this version, without asking the package sources.")]
    public string? To { get; init; }

    /// <summary>
    /// Parses the option tokens of <c>bv self-update</c>.
    /// </summary>
    /// <remarks>
    /// <para>The method ignores a token that names no option of the command.</para>
    /// </remarks>
    /// <param name="options">The option tokens of the command.</param>
    /// <returns>The options.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The last option token is <c>--to</c>, with no value after it.</para>
    /// <para>- or -</para>
    /// <para>More than one of <c>--preview</c>, <c>--repair</c>, and <c>--to</c> is given.</para>
    /// </exception>
    public static SelfUpdateSettings Parse(IReadOnlyList<string> options)
    {
        Guard.IsNotNull(options);
        var reader = new CliOptionReader(options);
        var settings = new SelfUpdateSettings {
            Force = reader.ReadFlag("--force"),
            Preview = reader.ReadFlag("--preview"),
            Repair = reader.ReadFlag("--repair"),
            To = reader.ReadValue("--to"),
        };

        Validate(settings);
        return settings;
    }

    /// <summary>
    /// Parses the text of the <c>--to</c> option as a version.
    /// </summary>
    /// <returns>The version, or <see langword="null"/> when the option is not given.</returns>
    /// <exception cref="BuildFailedException">The text of <c>--to</c> is not a valid version.</exception>
    public NuGetVersion? ResolveTo()
    {
        if (To is null)
        {
            return null;
        }

        return NuGetVersion.TryParse(To, out var version)
            ? version
            : throw new BuildFailedException(
                ExitCodes.Usage,
                $"Invalid value '{To}' for --to. Expected a version, e.g. 2.1.0 or 2.1.0-preview.");
    }

    private static void Validate(SelfUpdateSettings settings)
    {
        var given = new List<string>(3);
        if (settings.Preview)
        {
            given.Add("--preview");
        }

        if (settings.Repair)
        {
            given.Add("--repair");
        }

        if (settings.To is not null)
        {
            given.Add("--to");
        }

        if (given.Count < 2)
        {
            return;
        }

        var names = given.Count == 2 ? $"{given[0]} and {given[1]}" : $"{given[0]}, {given[1]}, and {given[2]}";
        throw new BuildFailedException(ExitCodes.Usage, $"{names} each name the target version, so they do not go together.");
    }
}
