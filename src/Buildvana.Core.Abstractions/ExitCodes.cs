// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Core;

/// <summary>
/// Defines the exit codes returned by Buildvana.
/// </summary>
/// <remarks>
/// <para>Each exit code has the same meaning in every command. A command returns one of these exit codes, or throws a
/// <see cref="BuildFailedException"/> that carries one.</para>
/// </remarks>
public static class ExitCodes
{
    /// <summary>
    /// The exit code of a run that completed the requested work.
    /// </summary>
    public const int Success = 0;

    /// <summary>
    /// The exit code of a failed run without a more specific exit code.
    /// </summary>
    /// <remarks>
    /// <para>A command run with <c>--check</c>, such as <c>bv dependencies update --check</c>, returns this exit code
    /// when it finds a change to make.</para>
    /// <para>A run also fails with this exit code when a file cannot be read or written, or when a configuration file
    /// is not valid. A file produced by an invoked program other than Buildvana SDK is the exception, as
    /// <see cref="ExternalProgramFailed"/> states.</para>
    /// </remarks>
    public const int Failure = 1;

    /// <summary>
    /// The exit code of an invocation refused before the command ran: an unknown command, subcommand, or
    /// option; an argument too many or too few; an option value that does not parse.
    /// </summary>
    public const int Usage = 2;

    /// <summary>
    /// The exit code of a run stopped by a program Buildvana invoked: a child process that failed, or one
    /// that succeeded and produced output Buildvana cannot use. Warnings say which program, and nothing
    /// after it runs.
    /// </summary>
    /// <remarks>
    /// <para>A file written by Buildvana SDK is the exception, as <see cref="BuildvanaSdkFailed"/> and
    /// <see cref="Failure"/> state.</para>
    /// <para>The child's own exit code is not returned in its place. It says what a program Buildvana does
    /// not own makes of a failure, which collides with the meanings stated here, and the message reports it
    /// anyway.</para>
    /// </remarks>
    public const int ExternalProgramFailed = 3;

    /// <summary>
    /// The exit code of a run stopped by unusable content in a file written by Buildvana SDK.
    /// </summary>
    public const int BuildvanaSdkFailed = 4;

    /// <summary>
    /// The exit code of a run terminated with Ctrl-C: 128 + SIGINT (2), the POSIX convention for a process
    /// terminated by a signal.
    /// </summary>
    public const int Cancelled = 130;
}
