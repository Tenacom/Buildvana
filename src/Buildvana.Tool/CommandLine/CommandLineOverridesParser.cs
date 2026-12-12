// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core;
using Buildvana.Core.Configuration;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.CommandLine;

/// <summary>
/// Parses the configuration overrides out of a run's command-line parameters: the one mapping from
/// command-line flags to <see cref="CommandLineOverrides"/>.
/// </summary>
/// <remarks>
/// <para>Reading is generic rather than per-command: by the time overrides are composed,
/// <c>CommandArgumentValidator</c> has already rejected any of these flags on a command that does not
/// declare them, so a token can only be present when the executed command accepts it.</para>
/// </remarks>
internal static class CommandLineOverridesParser
{
    /// <summary>
    /// Parses the configuration overrides from a command's option tokens.
    /// </summary>
    /// <param name="parameters">The command-line parameters of the run.</param>
    /// <returns>The parsed overrides.</returns>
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
