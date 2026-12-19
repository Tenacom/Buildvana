// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.ComponentModel;
using Buildvana.Core;
using Buildvana.Tool.Build;
using Buildvana.Tool.CommandLine;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Commands;

/// <summary>
/// Represents the arguments of <c>bv clean</c>. This class cannot be inherited.
/// </summary>
internal sealed class CleanSettings
{
    /// <summary>
    /// Gets the areas to wipe.
    /// </summary>
    /// <value>The areas to wipe, <see cref="CleanAreas.Default"/> unless an initializer sets them.</value>
    [BvArgument("[AREA...]")]
    [Description("""
        Areas to wipe. 'default' when none is given:
          - [bold]build[/]: bin and obj of every project of the solution.
          - [bold]artifacts[/]: artifacts in the home directory.
          - [bold]scratch[/], [bold]temp[/]: .buildvana-temp in the home directory.
          - [bold]test[/], [bold]tests[/]: TestResults in the home directory.
          - [bold]hooks[/]: the build cache of every hook.
          - [bold]vs[/]: .vs in the home directory.
          - [bold]resharper[/], [bold]rs[/]: _ReSharper.Caches in the home directory.
          - [bold]default[/]: build, artifacts, scratch, test, and hooks.
          - [bold]all[/]: default, vs, and resharper.
        """)]
    public CleanAreas Areas { get; init; } = CleanAreas.Default;

    /// <summary>
    /// Parses the positional tokens of <c>bv clean</c>.
    /// </summary>
    /// <param name="positionals">The positional tokens of the command, each the name of an area in any case.</param>
    /// <returns>
    /// The arguments. With no token, <see cref="Areas"/> is <see cref="CleanAreas.Default"/>. Otherwise, <see cref="Areas"/> holds
    /// every area that a token names.
    /// </returns>
    /// <exception cref="BuildFailedException">A token is not the name of an area. The exception carries the exit code
    /// <see cref="ExitCodes.Usage"/>.</exception>
    public static CleanSettings Parse(IReadOnlyList<string> positionals)
    {
        Guard.IsNotNull(positionals);
        if (positionals.Count == 0)
        {
            return new CleanSettings();
        }

        var areas = CleanAreas.None;
        foreach (var name in positionals)
        {
            if (!CleanAreaNames.TryParse(name, out var named))
            {
                throw new BuildFailedException(
                    ExitCodes.Usage,
                    $"Unknown area '{name}' for command 'clean'. Accepted areas: {string.Join(", ", CleanAreaNames.Names)}.");
            }

            areas |= named;
        }

        return new CleanSettings { Areas = areas };
    }
}
