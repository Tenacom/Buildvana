// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Louis.Processes;

namespace Buildvana.Core.Testing;

/// <summary>
/// Represents a process runner for tests, which records each run and starts no process. This class cannot be inherited.
/// </summary>
/// <remarks>
/// <para>A run with an exit code other than 0 fails with a <see cref="ProcessFailedException"/>
/// when <see cref="ProcessRunOptions.ThrowOnNonZeroExitCode"/> is <see langword="true"/>, as the run of a real process does.</para>
/// <para>An instance does not support two runs at the same time.</para>
/// </remarks>
public sealed class FakeProcessRunner : IProcessRunner
{
    private readonly List<(string Executable, IReadOnlyList<string> Args, string? WorkingDirectory, Encoding? OutputEncoding)>
        _runs = [];

    private readonly List<InheritedStdioRun> _inheritedStdioRuns = [];

    /// <summary>
    /// Gets the runs in capture mode, in the order of the calls to <see cref="RunAsync"/>.
    /// </summary>
    /// <value>
    /// One item per run whose options have <see cref="ProcessRunOptions.InheritStandardStreams"/> set to <see langword="false"/>.
    /// </value>
    public IReadOnlyList<(string Executable, IReadOnlyList<string> Args, string? WorkingDirectory, Encoding? OutputEncoding)> Runs => _runs;

    /// <summary>
    /// Gets the runs in inherited mode, in the order of the calls to <see cref="RunAsync"/>.
    /// </summary>
    /// <value>
    /// One item per run whose options have <see cref="ProcessRunOptions.InheritStandardStreams"/> set to <see langword="true"/>.
    /// </value>
    public IReadOnlyList<InheritedStdioRun> InheritedStdioRuns => _inheritedStdioRuns;

    /// <summary>
    /// Gets the callback that gives the outcome of each run in capture mode.
    /// </summary>
    /// <value>
    /// A function of the executable and the arguments of a run, which returns the outcome of the run as it is;
    /// or <see langword="null"/> for runs that exit with code 0 and write nothing. The default is <see langword="null"/>.
    /// </value>
    /// <remarks>
    /// <para>Before the run ends, each line of the standard output of the outcome reaches
    /// <see cref="ProcessRunOptions.OnStandardOutputLine"/>, and each line of its standard error reaches
    /// <see cref="ProcessRunOptions.OnStandardErrorLine"/>.</para>
    /// <para>An empty line reaches neither callback.</para>
    /// </remarks>
    public Func<string, IReadOnlyList<string>, ProcessResult>? OnRun { get; init; }

    /// <summary>
    /// Gets the callback that gives the exit code of each run in inherited mode.
    /// </summary>
    /// <value>
    /// A function of the executable and the arguments of a run, which returns the exit code of the run;
    /// or <see langword="null"/> for runs that exit with code 0. The default is <see langword="null"/>.
    /// </value>
    public Func<string, IReadOnlyList<string>, int>? OnRunWithInheritedStdio { get; init; }

    /// <inheritdoc/>
    public Task<ProcessResult> RunAsync(
        string executable,
        IEnumerable<string> arguments,
        ProcessRunOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled<ProcessResult>(cancellationToken);
        }

        options ??= new ProcessRunOptions();
        IReadOnlyList<string> argumentList = [.. arguments];
        var result = options.InheritStandardStreams
            ? RunInherited(executable, argumentList, options)
            : RunCaptured(executable, argumentList, options);

        return result.ExitCode != 0 && options.ThrowOnNonZeroExitCode
            ? Task.FromException<ProcessResult>(new ProcessFailedException(result))
            : Task.FromResult(result);
    }

    private static ProcessResult CreateResult(string executable, IReadOnlyList<string> arguments, int exitCode)
        => new(CommandLineFormatter.Format(executable, arguments), exitCode, string.Empty, string.Empty, TimeSpan.Zero);

    private static void InvokePerLine(string text, Action<string>? callback)
    {
        if (callback is null || text.Length == 0)
        {
            return;
        }

        foreach (var line in text.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            callback(line);
        }
    }

    private ProcessResult RunInherited(string executable, IReadOnlyList<string> arguments, ProcessRunOptions options)
    {
        _inheritedStdioRuns.Add(new InheritedStdioRun(executable, arguments, options.Environment, options.WorkingDirectory));
        return CreateResult(executable, arguments, OnRunWithInheritedStdio?.Invoke(executable, arguments) ?? 0);
    }

    private ProcessResult RunCaptured(string executable, IReadOnlyList<string> arguments, ProcessRunOptions options)
    {
        _runs.Add((executable, arguments, options.WorkingDirectory, options.OutputEncoding));
        var result = OnRun?.Invoke(executable, arguments) ?? CreateResult(executable, arguments, 0);

        // A process writes its output before it exits, so the lines reach the callbacks before RunAsync fails.
        InvokePerLine(result.StandardOutput, options.OnStandardOutputLine);
        InvokePerLine(result.StandardError, options.OnStandardErrorLine);
        return result;
    }
}
