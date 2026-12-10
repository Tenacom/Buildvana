// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Threading.Tasks;
using Buildvana.Core.ConsoleOutput;
using CommunityToolkit.Diagnostics;
using NuGet.Common;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Writes the messages of the NuGet client libraries through an <see cref="IReporter"/>.
/// </summary>
/// <remarks>
/// <para>Errors and warnings keep their level. A debug message becomes <see cref="MessageLevel.Trace"/>, and any
/// other message becomes <see cref="MessageLevel.Detail"/>.</para>
/// </remarks>
internal sealed class NuGetReporterLogger(IReporter reporter) : ILogger
{
    /// <inheritdoc/>
    public void LogDebug(string data) => Log(LogLevel.Debug, data);

    /// <inheritdoc/>
    public void LogVerbose(string data) => Log(LogLevel.Verbose, data);

    /// <inheritdoc/>
    public void LogInformation(string data) => Log(LogLevel.Information, data);

    /// <inheritdoc/>
    public void LogMinimal(string data) => Log(LogLevel.Minimal, data);

    /// <inheritdoc/>
    public void LogWarning(string data) => Log(LogLevel.Warning, data);

    /// <inheritdoc/>
    public void LogError(string data) => Log(LogLevel.Error, data);

    /// <inheritdoc/>
    public void LogInformationSummary(string data) => Log(LogLevel.Information, data);

    /// <inheritdoc/>
    public void Log(LogLevel level, string data) => reporter.Report(LevelOf(level), data);

    /// <inheritdoc/>
    public void Log(ILogMessage message)
    {
        Guard.IsNotNull(message);
        Log(message.Level, message.Message);
    }

    /// <inheritdoc/>
    public Task LogAsync(LogLevel level, string data)
    {
        Log(level, data);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task LogAsync(ILogMessage message)
    {
        Log(message);
        return Task.CompletedTask;
    }

    private static MessageLevel LevelOf(LogLevel level)
        => level switch {
            LogLevel.Error => MessageLevel.Error,
            LogLevel.Warning => MessageLevel.Warning,
            LogLevel.Debug => MessageLevel.Trace,
            _ => MessageLevel.Detail,
        };
}
