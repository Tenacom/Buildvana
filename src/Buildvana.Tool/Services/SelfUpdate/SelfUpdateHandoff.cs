// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.HomeDirectory;
using Buildvana.Core.Process;
using Buildvana.Tool.Utilities;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.SelfUpdate;

/// <summary>
/// Hands the rest of a <c>bv self-update</c> run off to the target version.
/// </summary>
internal sealed class SelfUpdateHandoff
{
    /// <summary>
    /// Represents the name of the environment variable set for a handed-off run.
    /// </summary>
    /// <remarks>
    /// <para>The value is the version of bv stated in the tool manifest before the handoff. The value is an empty
    /// string when the tool manifest had no bv entry.</para>
    /// </remarks>
    public const string FromEnvVar = "BV_SELF_UPDATE_FROM";

    private const string NologoOption = "--nologo";

    private readonly IReporter _reporter;
    private readonly IHomeDirectoryProvider _home;
    private readonly IProcessRunner _processRunner;
    private readonly IReadOnlyList<string> _globalOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="SelfUpdateHandoff"/> class.
    /// </summary>
    /// <param name="reporter">The reporter to log to.</param>
    /// <param name="home">The provider of the home directory, where the handed-off run starts.</param>
    /// <param name="processRunner">The process runner that runs the target version.</param>
    /// <param name="globalOptions">The global options of the running bv, as command-line tokens, to pass to the
    /// handed-off run.</param>
    public SelfUpdateHandoff(
        IReporter reporter,
        IHomeDirectoryProvider home,
        IProcessRunner processRunner,
        IReadOnlyList<string> globalOptions)
    {
        Guard.IsNotNull(reporter);
        Guard.IsNotNull(home);
        Guard.IsNotNull(processRunner);
        Guard.IsNotNull(globalOptions);
        _reporter = reporter;
        _home = home;
        _processRunner = processRunner;
        _globalOptions = globalOptions;
    }

    /// <summary>
    /// Asynchronously runs <c>bv self-update</c> with the target version of bv, in the home directory.
    /// </summary>
    /// <remarks>
    /// <para>The tool manifest must have bv at the target version already, because <c>dotnet tool run</c> runs
    /// the local bv.</para>
    /// </remarks>
    /// <param name="target">The target version.</param>
    /// <param name="force"><see langword="true"/> to pass <c>--force</c> to the handed-off run; otherwise,
    /// <see langword="false"/>.</param>
    /// <param name="previousVersion">The version of bv stated in the tool manifest before the running bv moved it,
    /// or <see langword="null"/> when the tool manifest had no bv entry.</param>
    /// <param name="cancellationToken">A token that, when signalled, kills the handed-off run.</param>
    /// <returns>A task that represents the asynchronous operation. The task result is the exit code of the
    /// handed-off run.</returns>
    /// <exception cref="BuildFailedException">The handed-off run could not be started.</exception>
    public Task<int> RunAsync(
        NuGetVersion target,
        bool force,
        NuGetVersion? previousVersion,
        CancellationToken cancellationToken)
    {
        Guard.IsNotNull(target);
        var targetText = target.ToNormalizedString();
        _reporter.Notice($"Handing off to {ToolManifest.BvPackageId} {targetText}.");

        // The running bv has printed the logo already, so the handed-off run always gets --nologo.
        // Of the options of `self-update`, it gets --to and --force alone. A target version that predates the
        // other options then accepts the command line. The handed-off run gets its own version with --to, so
        // it does not hand off again.
        var hasNologo = _globalOptions.Any(static token => string.Equals(token, NologoOption, StringComparison.OrdinalIgnoreCase));
        IEnumerable<string> globalOptions = hasNologo ? _globalOptions : [.. _globalOptions, NologoOption];
        IEnumerable<string> options = force ? ["--to", targetText, "--force"] : ["--to", targetText];
        return _processRunner.RunWithInheritedStdioAsync(
            DotNetMuxer.Path,
            ["tool", "run", ToolManifest.BvPackageId, "--", .. globalOptions, "self-update", .. options],
            environment: new Dictionary<string, string?> { [FromEnvVar] = previousVersion?.ToNormalizedString() ?? string.Empty },
            workingDirectory: _home.HomeDirectory,
            cancellationToken: cancellationToken);
    }
}
