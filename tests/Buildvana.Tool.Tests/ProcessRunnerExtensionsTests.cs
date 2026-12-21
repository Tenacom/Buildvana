// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using Buildvana.Core;
using Buildvana.Core.Testing;
using Buildvana.Tool.Utilities;
using Louis.Processes;

internal sealed class ProcessRunnerExtensionsTests
{
    [Test]
    public async Task RunOrFailBuildAsync_ReturnsTheResultOfTheRun()
    {
        var runner = new FakeProcessRunner {
            OnRun = static (executable, _) => new ProcessResult(executable, 0, "out", string.Empty, TimeSpan.Zero),
        };

        var result = await runner.RunOrFailBuildAsync("tool", ["a"]).ConfigureAwait(false);

        await Assert.That(result.StandardOutput).IsEqualTo("out");
    }

    // The exception has the exit code of Buildvana for a failed child. The exit code of the child stays in the message.
    [Test]
    public async Task RunOrFailBuildAsync_WhenTheChildFails_StatesThatAnExternalProgramFailed()
    {
        var runner = new ProcessRunner();
        var (executable, args) = ShellCommand("exit 9", "exit 9");

        var exception = await Assert.That(async () => await runner.RunOrFailBuildAsync(executable, args).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");

        await Assert.That(exception.ExitCode).IsEqualTo(ExitCodes.ExternalProgramFailed);
        await Assert.That(exception.Message).Contains("exited with code 9");
    }

    [Test]
    public async Task RunOrFailBuildAsync_WhenTheCallerAcceptsAnyExitCode_ReturnsTheExitCode()
    {
        var runner = new ProcessRunner();
        var (executable, args) = ShellCommand("exit 9", "exit 9");
        var options = new ProcessRunOptions { ThrowOnNonZeroExitCode = false };

        var result = await runner.RunOrFailBuildAsync(executable, args, options).ConfigureAwait(false);

        await Assert.That(result.ExitCode).IsEqualTo(9);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task RunOrFailBuildAsync_WithAMissingExecutable_FailsTheBuild(bool inheritStandardStreams)
    {
        var runner = new ProcessRunner();
        var options = new ProcessRunOptions { InheritStandardStreams = inheritStandardStreams };

        await Assert.That(() => runner.RunOrFailBuildAsync("bv-test-no-such-executable", [], options))
            .Throws<BuildFailedException>()
            .WithMessageContaining("bv-test-no-such-executable", StringComparison.Ordinal);
    }

    [Test]
    public async Task RunOrFailBuildAsync_WhenTheRunIsCanceled_ThrowsOperationCanceledException()
    {
        var runner = new FakeProcessRunner();
        var canceled = new CancellationToken(canceled: true);

        await Assert.That(() => runner.RunOrFailBuildAsync("tool", [], cancellationToken: canceled))
            .Throws<OperationCanceledException>();
        await Assert.That(runner.Runs).IsEmpty();
    }

    private static (string Executable, string[] Args) ShellCommand(string windows, string posix)
        => OperatingSystem.IsWindows()
            ? ("cmd.exe", ["/d", "/c", windows])
            : ("/bin/sh", ["-c", posix]);
}
