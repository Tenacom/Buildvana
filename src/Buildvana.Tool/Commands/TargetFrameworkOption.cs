// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using Buildvana.Core;
using Buildvana.Tool.CommandLine;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Commands;

/// <summary>
/// Reads the target frameworks given with <c>-f</c> or <c>--framework</c>.
/// </summary>
internal static class TargetFrameworkOption
{
    /// <summary>
    /// Reads every value of <c>-f</c> and <c>--framework</c>, and removes each occurrence from a reader.
    /// </summary>
    /// <param name="reader">The reader of the option tokens.</param>
    /// <returns>The target frameworks, in command-line order, or an empty list when the option is absent.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The last token in <paramref name="reader"/> is <c>-f</c> or <c>--framework</c>, with no value after it.</para>
    /// <para>- or -</para>
    /// <para>An occurrence of <c>-f</c> or <c>--framework</c> has a blank value.</para>
    /// </exception>
    public static IReadOnlyList<string> Read(CliOptionReader reader)
    {
        Guard.IsNotNull(reader);
        var frameworks = reader.ReadValues("--framework", "-f");
        if (frameworks.FirstOrDefault(string.IsNullOrWhiteSpace) is { } blank)
        {
            throw new BuildFailedException(
                ExitCodes.Usage,
                $"Invalid value '{blank}' for --framework. Expected a target framework, such as 'net10.0'.");
        }

        return frameworks;
    }
}
