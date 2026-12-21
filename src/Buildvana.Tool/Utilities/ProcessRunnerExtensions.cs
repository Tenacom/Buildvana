// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Louis.Processes;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Provides extension methods for the <see cref="IProcessRunner"/> interface.
/// </summary>
internal static class ProcessRunnerExtensions
{
    /// <param name="this">The runner that starts the child process.</param>
    extension(IProcessRunner @this)
    {
        /// <summary>
        /// Asynchronously runs a child process and waits for it to exit.
        /// </summary>
        /// <param name="executable">The name or the path of the program to run.</param>
        /// <param name="arguments">The arguments of the program.</param>
        /// <param name="options">The options of the run, or <see langword="null"/> to use the default value of every option.</param>
        /// <param name="cancellationToken">A <see cref="CancellationToken"/> that, when signaled, ends the run.</param>
        /// <returns>A <see cref="Task{TResult}"/> whose result describes the outcome of the run.</returns>
        /// <exception cref="BuildFailedException">
        /// <para>The process exited with a code other than 0, and <see cref="ProcessRunOptions.ThrowOnNonZeroExitCode"/> is
        /// <see langword="true"/>. The exception has the exit code <see cref="ExitCodes.ExternalProgramFailed"/>, and its message
        /// shows the exit code of the process, its command line, and the first and the last lines of its standard output and
        /// its standard error.</para>
        /// <para>- or -</para>
        /// <para>The program could not start. The exception has the exit code <see cref="ExitCodes.Failure"/>.</para>
        /// </exception>
        /// <exception cref="System.OperationCanceledException"><paramref name="cancellationToken"/> was signaled before the run
        /// ended.</exception>
        /// <remarks>
        /// <para>Every other exception of <see cref="IProcessRunner.RunAsync"/> reaches the caller unchanged.</para>
        /// </remarks>
        public async Task<ProcessResult> RunOrFailBuildAsync(
            string executable,
            IEnumerable<string> arguments,
            ProcessRunOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await @this.RunAsync(executable, arguments, options, cancellationToken).ConfigureAwait(false);
            }
            catch (ProcessFailedException e)
            {
                throw new BuildFailedException(ExitCodes.ExternalProgramFailed, ProcessFailureMessage.Format(executable, e.Result), e);
            }
            catch (Win32Exception e)
            {
                throw new BuildFailedException($"Failed to start '{executable}': {e.Message}", e);
            }
        }
    }
}
