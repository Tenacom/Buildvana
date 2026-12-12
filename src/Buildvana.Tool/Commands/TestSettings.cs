// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Buildvana.Core;
using Buildvana.Tool.CommandLine;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Commands;

/// <summary>
/// Represents the options of <c>bv test</c>.
/// </summary>
internal sealed class TestSettings
{
    /// <summary>
    /// Gets the target frameworks whose tests to run, in command-line order, or an empty list to run the tests of
    /// every target framework.
    /// </summary>
    [BvOption("-f|--framework <FRAMEWORK>")]
    [Description("Run the tests of this target framework alone. Repeat the option to name more than one.")]
    public IReadOnlyList<string> Frameworks { get; init; } = [];

    /// <summary>
    /// Reads the options of <c>bv test</c> out of the option tokens of its command line.
    /// </summary>
    /// <remarks>
    /// <para>The method ignores a token that names no option of the command.</para>
    /// </remarks>
    /// <param name="options">The option tokens before <c>--</c>.</param>
    /// <returns>The options.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>An occurrence of <c>-f</c> or <c>--framework</c> has no value.</para>
    /// <para>- or -</para>
    /// <para>An occurrence of <c>-f</c> or <c>--framework</c> has a blank value.</para>
    /// </exception>
    public static TestSettings Parse(IReadOnlyList<string> options)
    {
        Guard.IsNotNull(options);
        var reader = new CliOptionReader(options);
        var frameworks = reader.ReadValues("--framework", "-f");
        if (frameworks.FirstOrDefault(string.IsNullOrWhiteSpace) is { } blank)
        {
            throw new BuildFailedException(
                ExitCodes.Usage,
                $"Invalid value '{blank}' for --framework. Expected a target framework, such as 'net10.0'.");
        }

        return new TestSettings {
            Frameworks = frameworks,
        };
    }
}
