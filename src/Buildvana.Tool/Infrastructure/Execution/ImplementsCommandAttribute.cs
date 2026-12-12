// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Buildvana.Tool.Infrastructure.Execution;

/// <summary>
/// Declares the <c>bv</c> command implemented by the decorated class.
/// </summary>
/// <remarks>
/// <para>The attribute alone registers the class as a command, because <see cref="CommandRegistry"/> finds the
/// decorated classes by reflection. The attribute does not set the order of the commands in the help.</para>
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
internal sealed class ImplementsCommandAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ImplementsCommandAttribute"/> class from an alias list.
    /// </summary>
    /// <param name="aliases">
    /// One or more <c>'|'</c>-separated aliases, each a space-separated path as typed on the command line
    /// (e.g. <c>"build"</c>, <c>"version advance"</c>, <c>"version show | version"</c>). Excess whitespace is
    /// ignored and segments are normalized to lowercase. The first alias is the canonical path, used in help
    /// and error messages; the others are dispatch-only shortcuts.
    /// </param>
    /// <param name="forwardsArguments">
    /// <see langword="true"/> to forward the arguments after <c>--</c> to <c>dotnet</c>; otherwise,
    /// <see langword="false"/>. The options of <paramref name="settingsType"/> go before <c>--</c> either way. On a
    /// command that forwards arguments, an option that sets
    /// <see cref="Buildvana.Tool.CommandLine.BvOptionAttribute.ReadFromForwardedArguments"/> may also go after it.
    /// </param>
    /// <param name="settingsType">
    /// The command's <c>*Settings</c> type, whose <see cref="Buildvana.Tool.CommandLine.BvOptionAttribute"/>- and
    /// <see cref="Buildvana.Tool.CommandLine.BvArgumentAttribute"/>-decorated properties the help renderer
    /// enumerates; <see langword="null"/> for commands with no options or arguments of their own.
    /// </param>
    /// <param name="usesSdk">
    /// <see langword="true"/> if the command uses Buildvana SDK at the version that <c>global.json</c> states, and
    /// must therefore pass the SDK version check before running; otherwise, <see langword="false"/>. A command
    /// uses it when it runs MSBuild targets on the projects of the solution, or when its outcome depends on that
    /// version in another way.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="aliases"/> is empty or contains an empty alias.</exception>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Lowercase is the display form of command names, not a comparison normalization.")]
    public ImplementsCommandAttribute(
        string aliases,
        bool forwardsArguments = false,
        Type? settingsType = null,
        bool usesSdk = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(aliases);
        var paths = new List<IReadOnlyList<string>>();
        foreach (var alias in aliases.Split('|'))
        {
            var segments = alias.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (segments.Length == 0)
            {
                throw new ArgumentException($"Alias list '{aliases}' contains an empty alias.", nameof(aliases));
            }

            paths.Add([..segments.Select(static s => s.ToLowerInvariant())]);
        }

        Aliases = aliases;
        AliasPaths = paths;
        ForwardsArguments = forwardsArguments;
        SettingsType = settingsType;
        UsesSdk = usesSdk;
    }

    /// <summary>
    /// Gets the original alias list the attribute was constructed from.
    /// </summary>
    public string Aliases { get; }

    /// <summary>
    /// Gets the paths the command is invoked under, each as a list of segments. The first path is canonical.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<string>> AliasPaths { get; }

    /// <summary>
    /// Gets a value indicating whether the command forwards the arguments after <c>--</c> to <c>dotnet</c>.
    /// </summary>
    public bool ForwardsArguments { get; }

    /// <summary>
    /// Gets the command's <c>*Settings</c> type, or <see langword="null"/> if it has no options or arguments of its own.
    /// </summary>
    public Type? SettingsType { get; }

    /// <summary>
    /// Gets a value indicating whether the command uses Buildvana SDK at the version that <c>global.json</c>
    /// states, and must therefore pass the SDK version check before running.
    /// </summary>
    public bool UsesSdk { get; }
}
