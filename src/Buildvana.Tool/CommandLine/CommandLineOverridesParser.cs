// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core;
using Buildvana.Core.Configuration;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.CommandLine;

/// <summary>
/// Provides a method that reads the configuration overrides stated on a <c>bv</c> command line.
/// </summary>
internal static class CommandLineOverridesParser
{
    /// <summary>
    /// Reads the configuration overrides out of the option tokens and the forwarded arguments of a command.
    /// </summary>
    /// <param name="parameters">The tokens of the command line for its command.</param>
    /// <returns>The configuration overrides stated in <paramref name="parameters"/>.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The last option token, or the last forwarded argument, is <c>-c</c> or <c>--configuration</c>, with no value
    /// after it.</para>
    /// <para>- or -</para>
    /// <para>The last value of <c>-c</c> or <c>--configuration</c> is blank, among the option tokens or among the forwarded
    /// arguments.</para>
    /// <para>- or -</para>
    /// <para>The last option token is <c>--check-public-api</c>, <c>--dogfood</c>, or <c>--allow-unknown-host</c>, with no
    /// value after it.</para>
    /// <para>- or -</para>
    /// <para>The last value of <c>--check-public-api</c>, <c>--dogfood</c>, or <c>--allow-unknown-host</c> is neither
    /// <c>true</c> nor <c>false</c>.</para>
    /// </exception>
    public static CommandLineOverrides Parse(CommandParameters parameters)
    {
        Guard.IsNotNull(parameters);
        var reader = new CliOptionReader(parameters.Options);

        // -c among the forwarded arguments belongs to bv: it decides the build, and `dotnet restore` rejects it.
        // Reading it outside the `??` below keeps it from dotnet, even when the option tokens give a configuration.
        var forwardedReader = new CliOptionReader(parameters.Forwarded);
        var forwardedConfiguration = ReadConfiguration(forwardedReader);
        return new CommandLineOverrides {
            Configuration = ReadConfiguration(reader) ?? forwardedConfiguration,
            CheckPublicApi = reader.ReadBoolValue("--check-public-api"),
            Dogfood = reader.ReadBoolValue("--dogfood"),
            AllowUnknownHost = reader.ReadBoolValue("--allow-unknown-host"),
            ForwardedArgs = forwardedReader.Remaining is { Count: > 0 } remaining ? remaining : null,
        };
    }

    private static string? ReadConfiguration(CliOptionReader reader)
    {
        var configuration = reader.ReadValue("--configuration", "-c");
        return configuration is null || !string.IsNullOrWhiteSpace(configuration)
            ? configuration
            : throw new BuildFailedException(
                ExitCodes.Usage,
                $"Invalid value '{configuration}' for --configuration. Expected the name of a configuration, such as 'Release'.");
    }
}
