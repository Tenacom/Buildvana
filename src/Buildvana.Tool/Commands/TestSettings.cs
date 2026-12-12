// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.ComponentModel;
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
    /// Gets the target frameworks to build and test, in command-line order, or an empty list to build and test
    /// every target framework.
    /// </summary>
    [BvOption("-f|--framework <FRAMEWORK>", ReadFromForwardedArguments = true)]
    [Description("Build and test this target framework alone. Repeat the option to name more than one.")]
    public IReadOnlyList<string> Frameworks { get; init; } = [];

    /// <summary>
    /// Reads the options of <c>bv test</c> out of the option tokens of its command line.
    /// </summary>
    /// <remarks>
    /// <para>The method ignores a token that names no option of the command.</para>
    /// </remarks>
    /// <param name="options">The option tokens of the command.</param>
    /// <returns>The options.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The last token of <paramref name="options"/> is <c>-f</c> or <c>--framework</c>, with no value after it.</para>
    /// <para>- or -</para>
    /// <para>An occurrence of <c>-f</c> or <c>--framework</c> has a blank value.</para>
    /// </exception>
    public static TestSettings Parse(IReadOnlyList<string> options)
    {
        Guard.IsNotNull(options);
        var reader = new CliOptionReader(options);
        return new TestSettings {
            Frameworks = TargetFrameworkOption.Read(reader),
        };
    }
}
