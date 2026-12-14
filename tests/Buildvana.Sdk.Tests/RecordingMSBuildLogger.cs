// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.Build.Framework;

// Collects the errors of a build, so that a failing target test says what MSBuild complained about
// instead of only that the build failed.
internal sealed class RecordingMSBuildLogger : ILogger
{
    private readonly List<BuildErrorEventArgs> _errorEvents = [];

    public LoggerVerbosity Verbosity { get; set; } = LoggerVerbosity.Quiet;

    public string? Parameters { get; set; }

    public IReadOnlyList<string> Errors => [.. _errorEvents.Select(e => $"{e.Code}: {e.Message}")];

    public IReadOnlyList<BuildErrorEventArgs> ErrorEvents => _errorEvents;

    public void Initialize(IEventSource eventSource)
        => eventSource.ErrorRaised += (_, e) => _errorEvents.Add(e);

    public void Shutdown()
    {
    }
}
