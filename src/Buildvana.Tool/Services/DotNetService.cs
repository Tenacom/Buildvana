// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Diagnostics;
using Buildvana.Core.IO;
using Buildvana.Runtime;
using Buildvana.Tool.Infrastructure;
using Buildvana.Tool.Infrastructure.Delegation;
using Buildvana.Tool.Services.Dependencies;
using Buildvana.Tool.Services.Platforms;
using Buildvana.Tool.Services.Solution;
using Buildvana.Tool.Services.Versioning;
using Buildvana.Tool.Utilities;
using Louis.Diagnostics;
using Louis.Processes;

namespace Buildvana.Tool.Services;

/// <summary>
/// Provides shortcut methods for .NET SDK operations.
/// </summary>
internal sealed partial class DotNetService : IFileBasedAppRunner, IDependencyRestorer
{
    // The Testing module of Buildvana SDK reads it.
    private const string TestTargetFrameworksProperty = "BV_TestTargetFrameworks";

    private readonly IReporter _reporter;
    private readonly IProcessRunner _processRunner;

    // Resolved on first use, which is the NuGet push alone. Constructing the version service opens the Git
    // repository. A build does not need the version service, because Buildvana SDK computes the version itself.
    private readonly Lazy<VersionService> _version;
    private readonly BuildvanaConfig _config;

    /// <summary>
    /// Initializes a new instance of the <see cref="DotNetService"/> class.
    /// </summary>
    public DotNetService(
        IReporter reporter,
        IProcessRunner processRunner,
        CIPlatform platform,
        Lazy<VersionService> version,
        BuildvanaConfig config)
    {
        Param.NotNull(platform);
        _reporter = Param.NotNull(reporter);
        _processRunner = Param.NotNull(processRunner);
        ContinuousIntegrationBuild = platform.IsCI;
        _version = Param.NotNull(version);
        _config = Param.NotNull(config);
    }

    /// <summary>
    /// Gets or sets the value of the <c>ContinuousIntegrationBuild</c> property that the restore, the build,
    /// the test run, and the pack pass to MSBuild.
    /// </summary>
    /// <value>Initially, the <see cref="CIPlatform.IsCI"/> value of the platform <c>bv</c> runs on.</value>
    /// <remarks>
    /// <para><c>bv release</c> sets it to <see langword="true"/> on every platform, because release artifacts
    /// are deterministic by definition.</para>
    /// </remarks>
    public bool ContinuousIntegrationBuild { get; set; }

    /// <summary>
    /// Asynchronously restores all NuGet packages for the solution.
    /// </summary>
    /// <param name="solution">The solution to restore.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the spawned <c>dotnet</c> child process.</param>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    public Task RestoreSolutionAsync(SolutionContext solution, CancellationToken cancellationToken = default)
    {
        Param.NotNull(solution);
        _reporter.Info("Restoring NuGet packages for solution...");
        string[] args = [
            "restore",
            solution.SolutionPath,
            "--disable-parallel",
            "-nologo",
        ];

        return RunDotNetAsync(
            args,
            invocation: _config.DotNet.Restore,
            trailingArgs: [ContinuousIntegrationBuildArg(asMSBuildPassthrough: true)],
            appendVerbosity: true,
            outputStreaming: OutputStreaming.Unconditional,
            outputEncoding: DotNetMuxer.MSBuildOutputEncoding,
            cancellationToken: cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<int> RestoreAsync(
        SolutionContext solution,
        bool suppressTransitiveOverrides,
        bool disableWarningsAsErrors,
        CancellationToken cancellationToken = default)
    {
        Param.NotNull(solution);
        _reporter.Info("Restoring NuGet packages to read the dependency graph...");
        string[] args = [
            "restore",
            solution.SolutionPath,
            "--disable-parallel",

            // A restore that finds nothing to do replays the audit results cached with the last one, and the
            // whole point of this restore is the audit's verdict on the graph as it stands now.
            "--force",
            "-nologo",
        ];

        // The properties go last, where neither a configured nor a forwarded argument can countermand them.
        // NuGet promotes a warning through TreatWarningsAsErrors or through WarningsAsErrors, so turning off
        // one of the two is not enough.
        string[] trailingArgs = [
            .. suppressTransitiveOverrides ? [$"-p:{TransitiveOverrides.SuppressionProperty}=true"] : Array.Empty<string>(),
            .. disableWarningsAsErrors ? ["-p:TreatWarningsAsErrors=false", "-p:WarningsAsErrors="] : Array.Empty<string>(),
        ];

        var result = await RunDotNetAsync(
            args,
            invocation: _config.DotNet.Restore,
            trailingArgs: trailingArgs,
            appendVerbosity: true,
            outputStreaming: OutputStreaming.AtVerbosity(Verbosity.Detailed),
            outputEncoding: DotNetMuxer.MSBuildOutputEncoding,
            throwOnNonZero: false,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        return result.ExitCode;
    }

    /// <summary>
    /// Asynchronously builds all projects in the solution.
    /// </summary>
    /// <param name="solution">The solution to build.</param>
    /// <param name="configuration">The MSBuild configuration to build.</param>
    /// <param name="restore"><see langword="true"/> to restore NuGet packages before building, <see langword="false"/> otherwise.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the spawned <c>dotnet</c> child process.</param>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    public Task BuildSolutionAsync(
        SolutionContext solution,
        string configuration,
        bool restore,
        CancellationToken cancellationToken = default)
    {
        Param.NotNull(solution);
        Param.NotNullOrEmpty(configuration);
        _reporter.Info($"Building solution (restore = {restore})...");
        string[] args = [
            "build",
            solution.SolutionPath,
            "-nologo",
            $"-p:Configuration={configuration}",
            .. restore ? Array.Empty<string>() : ["--no-restore"],
        ];

        return RunDotNetAsync(
            args,
            invocation: _config.DotNet.Build,
            trailingArgs: [ContinuousIntegrationBuildArg(asMSBuildPassthrough: true)],
            appendVerbosity: true,
            outputStreaming: OutputStreaming.Unconditional,
            outputEncoding: DotNetMuxer.MSBuildOutputEncoding,
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Asynchronously builds the given projects of a solution, without restoring NuGet packages.
    /// </summary>
    /// <remarks>
    /// <para>Each project gets the same global properties as in a build of the solution.</para>
    /// </remarks>
    /// <param name="solution">The solution that holds the projects.</param>
    /// <param name="projects">The projects to build.</param>
    /// <param name="configuration">The MSBuild configuration to build.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the spawned <c>dotnet</c> child process.</param>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The driver project could not be written to <see cref="CommonPaths.BuildDriverProject"/>.</para>
    /// <para>- or -</para>
    /// <para><c>dotnet build</c> exited with a nonzero exit code.</para>
    /// </exception>
    public Task BuildProjectsAsync(
        SolutionContext solution,
        IReadOnlyList<SolutionDriverItem> projects,
        string configuration,
        CancellationToken cancellationToken = default)
    {
        Param.NotNull(solution);
        Param.NotNull(projects);
        Param.NotNullOrEmpty(configuration);
        _reporter.Info("Building the selected target frameworks...");
        var driverPath = solution.ResolvePath(CommonPaths.BuildDriverProject);
        WriteDriverProject(driverPath, SolutionDriverProject.Create(projects, "Build"));

        // The driver project has no Restore target, so the build cannot restore.
        string[] args = [
            "build",
            driverPath,
            "-nologo",
            $"-target:{SolutionDriverProject.TargetName}",
            $"-p:Configuration={configuration}",
            "--no-restore",
            .. solution.SolutionBuildProperties.Select(static pair => $"-p:{pair.Key}={pair.Value}"),
        ];

        return RunDotNetAsync(
            args,
            invocation: _config.DotNet.Build,
            trailingArgs: [ContinuousIntegrationBuildArg(asMSBuildPassthrough: true)],
            appendVerbosity: true,
            outputStreaming: OutputStreaming.Unconditional,
            outputEncoding: DotNetMuxer.MSBuildOutputEncoding,
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Asynchronously runs the tests of the solution with <c>dotnet test</c>.
    /// </summary>
    /// <param name="solution">The solution to test.</param>
    /// <param name="configuration">The MSBuild configuration to build.</param>
    /// <param name="restore"><see langword="true"/> to restore NuGet packages before testing; otherwise, <see langword="false"/>.</param>
    /// <param name="build"><see langword="true"/> to build the solution before testing; otherwise, <see langword="false"/>.</param>
    /// <param name="targetFrameworks">The target frameworks to test,
    /// or <see langword="null"/> to test every target framework.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the spawned <c>dotnet</c> child process.</param>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    /// <remarks>
    /// <para>An empty list of target frameworks has the same effect as <see langword="null"/>.
    /// A project that Buildvana SDK does not reach ignores the list, and runs the tests of every target framework.</para>
    /// </remarks>
    public Task TestSolutionAsync(
        SolutionContext solution,
        string configuration,
        bool restore,
        bool build,
        IReadOnlyList<string>? targetFrameworks,
        CancellationToken cancellationToken = default)
    {
        Param.NotNull(solution);
        Param.NotNullOrEmpty(configuration);
        _reporter.Info($"Running tests (restore = {restore}, build = {build})...");

        // `dotnet test` consumes --verbosity itself; the configuration and ContinuousIntegrationBuild are
        // passed as MSBuild properties using the `--property:` form, which is what `dotnet test` understands
        // (the `-p:` form is not supported here).
        string[] args = [
            "test",
            solution.SolutionPath,
            $"--property:Configuration={configuration}",
            .. restore ? Array.Empty<string>() : ["--no-restore"],
            .. build ? Array.Empty<string>() : ["--no-build"],
            "--results-directory",
            CommonPaths.TestResults,
            "--output",
            _reporter.IsVerbosityAtLeast(Verbosity.Detailed) ? "Detailed" : "Normal",
        ];

        // The property goes last, so that a forwarded argument cannot run a test application the host cannot run.
        // MSBuild splits a property argument at a semicolon, so the list separator is escaped.
        string[] trailingArgs = [
            ContinuousIntegrationBuildArg(asMSBuildPassthrough: false),
            .. targetFrameworks is null
                ? Array.Empty<string>()
                : [$"--property:{TestTargetFrameworksProperty}={string.Join("%3B", targetFrameworks)}"],
        ];

        // `dotnet test` writes the test results with the encoding of the console.
        return RunDotNetAsync(
            args,
            invocation: _config.DotNet.Test,
            trailingArgs: trailingArgs,
            appendVerbosity: true,
            outputStreaming: OutputStreaming.Unconditional,
            outputEncoding: null,
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Asynchronously runs the Pack target on the solution. This usually produces NuGet packages, but
    /// Buildvana SDK may hijack the target to produce, for example, setup executables.
    /// </summary>
    /// <param name="solution">The solution to pack.</param>
    /// <param name="configuration">The MSBuild configuration to build.</param>
    /// <param name="restore"><see langword="true"/> to restore NuGet packages before packing, <see langword="false"/> otherwise.</param>
    /// <param name="build"><see langword="true"/> to build the solution before packing, <see langword="false"/> otherwise.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the spawned <c>dotnet</c> child process.</param>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    public Task PackSolutionAsync(
        SolutionContext solution,
        string configuration,
        bool restore,
        bool build,
        CancellationToken cancellationToken = default)
    {
        Param.NotNull(solution);
        Param.NotNullOrEmpty(configuration);
        _reporter.Info($"Packing solution (restore = {restore}, build = {build})...");
        string[] args = [
            "pack",
            solution.SolutionPath,
            "-nologo",
            $"-p:Configuration={configuration}",
            .. restore ? Array.Empty<string>() : ["--no-restore"],
            .. build ? Array.Empty<string>() : ["--no-build"],
        ];

        return RunDotNetAsync(
            args,
            invocation: _config.DotNet.Pack,
            trailingArgs: [ContinuousIntegrationBuildArg(asMSBuildPassthrough: true)],
            appendVerbosity: true,
            outputStreaming: OutputStreaming.Unconditional,
            outputEncoding: DotNetMuxer.MSBuildOutputEncoding,
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Asynchronously pushes all produced NuGet packages to the appropriate NuGet server.
    /// </summary>
    /// <param name="artifactsPath">The path of the directory containing the produced <c>*.nupkg</c> files.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the spawned <c>dotnet</c> child process.</param>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    public async Task NuGetPushAllAsync(string artifactsPath, CancellationToken cancellationToken = default)
    {
        Param.NotNullOrEmpty(artifactsPath);
        var packages = UserDirectory.EnumerateFiles(artifactsPath, "*.nupkg").ToArray();
        if (packages.Length == 0)
        {
            _reporter.Detail("No .nupkg files to push.");
            return;
        }

        var feed = ResolvePushFeed(_config.NuGet.Feeds, _version.Value.IsPrerelease);
        var apiKey = RuntimeAccess.Translate(feed.GetApiKey);

        foreach (var path in packages)
        {
            _reporter.Detail($"Pushing {path} to {feed.Source}...");
            string[] args = [

                // `dotnet nuget` has no verbosity option; use the global diagnostics flag when diagnostic output is enabled.
                .. _reporter.IsVerbosityAtLeast(Verbosity.Diagnostic) ? ["-d"] : Array.Empty<string>(),
                "nuget",
                "push",
                path,
                "--source",
                feed.Source,
                "--api-key",
                apiKey,
                "--skip-duplicate",
            ];

            // `dotnet nuget push` writes with the encoding of the console.
            await RunDotNetAsync(
                args,
                invocation: _config.DotNet.NugetPush,
                trailingArgs: [],
                appendVerbosity: false,
                outputStreaming: OutputStreaming.AtVerbosity(Verbosity.Normal),
                outputEncoding: null,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        _reporter.Notice($"Pushed {packages.Length} packages to {feed.Source}.");
    }

    /// <inheritdoc/>
    public Task<ProcessResult> RunFileBasedAppAsync(
        string path,
        IReadOnlyDictionary<string, string?>? environment = null,
        string? workingDirectory = null,
        bool throwOnNonZero = true,
        CancellationToken cancellationToken = default)
    {
        Param.NotNullOrEmpty(path);

        // No configured invocation tiers here: their arguments target solution-level dotnet commands,
        // and `dotnet run` would forward them to the app instead of consuming them.
        // No OutputEncoding either: `dotnet run` and the app write with the encoding of the console,
        // which is not UTF-8 when DOTNET_CLI_CONSOLE_USE_DEFAULT_ENCODING is 1.
        var options = new ProcessRunOptions {
            Environment = ChildEnvironment(environment),
            WorkingDirectory = workingDirectory,
            OnStandardOutputLine = x => _reporter.ChildOutput(x, null),
            OnStandardErrorLine = x => _reporter.ChildError(x, null),
            ThrowOnNonZeroExitCode = throwOnNonZero,
        };
        return _processRunner.RunOrFailBuildAsync(DotNetMuxer.Path, ["run", "--file", path], options, cancellationToken);
    }

    /// <summary>
    /// Picks the NuGet push feed for a version from the resolved <c>nuget.feeds</c> section: the
    /// <c>prerelease</c> channel for prerelease versions, the <c>release</c> channel otherwise. The
    /// configuration factory has already folded a missing prerelease feed onto the release feed, so a
    /// <see langword="null"/> channel means no feed is configured at all.
    /// </summary>
    /// <param name="feeds">The resolved push feeds.</param>
    /// <param name="isPrerelease">Whether the version being pushed is a prerelease.</param>
    /// <returns>The feed to push to.</returns>
    /// <exception cref="BuildFailedException">No applicable feed is configured.</exception>
    internal static NuGetFeedConfig ResolvePushFeed(NuGetFeedsConfig feeds, bool isPrerelease)
    {
        Param.NotNull(feeds);
        return (isPrerelease ? feeds.Prerelease : feeds.Release)
            ?? BuildFailedException.ThrowNew<NuGetFeedConfig>(
                "No NuGet feed is configured. "
                + "Set 'nuget.feeds.release' (and optionally 'nuget.feeds.prerelease') in buildvana.jsonc.");
    }

    /// <summary>
    /// Folds the base arguments, the resolved invocation configuration, and the trailing arguments into the
    /// final argument list for a <c>dotnet</c> invocation.
    /// </summary>
    /// <param name="args">The base arguments constructed by the calling method.</param>
    /// <param name="invocation">The resolved invocation configuration; its arguments (<c>dotnet.all</c>, the
    /// per-command section, and any forwarded command-line arguments, already folded in that order by the
    /// configuration factory) are appended after <paramref name="args"/>.</param>
    /// <param name="trailingArgs">Arguments appended after everything else, so that neither configured nor
    /// forwarded arguments can countermand them.</param>
    /// <returns>The final argument list.</returns>
    internal static string[] MergeInvocation(
        IReadOnlyList<string> args,
        DotNetInvocationConfig invocation,
        IReadOnlyList<string> trailingArgs)
        => [.. args, .. invocation.Args, .. trailingArgs];

    /// <summary>
    /// Computes the environment for a child process: the given variables layered over the removal of the
    /// delegation marker.
    /// </summary>
    /// <remarks>
    /// <see cref="DelegationService.DelegatedEnvVar"/> means "this process is the delegation target", which is
    /// only true for the delegated bv itself. Inherited any further, the marker would make a bv reached through
    /// a child process — a hook shelling out to a globally-installed bv, say — skip delegation and
    /// silently run in place at whatever version it happens to be. Every child bv spawns therefore gets the
    /// marker removed (a <see langword="null"/> value removes the variable), while explicitly configured
    /// values, layered on top, still win.
    /// </remarks>
    /// <param name="environment">The variables the invocation wants to set, or <see langword="null"/> for none.</param>
    /// <returns>The environment to pass to the child process.</returns>
    internal static Dictionary<string, string?> ChildEnvironment(IReadOnlyDictionary<string, string?>? environment)
    {
        var result = new Dictionary<string, string?>(StringComparer.Ordinal) { [DelegationService.DelegatedEnvVar] = null };
        if (environment is null)
        {
            return result;
        }

        foreach (var (key, value) in environment)
        {
            result[key] = value;
        }

        return result;
    }

    private static void WriteDriverProject(string path, string content)
    {
        try
        {
            var directory = Path.GetDirectoryName(path);
            Debug.Assert(directory is not null, "GetDirectoryName returns null only for a root, and a file path is not one.");
            _ = Directory.CreateDirectory(directory);
            File.WriteAllText(path, content);
        }
        catch (Exception e) when (e.IsIORelatedException)
        {
            BuildFailedException.ThrowNew($"Could not write '{path}': {e.Message}", e);
        }
    }

    /// <summary>
    /// Return a parameter string that reflects whether we're running in CI.
    /// </summary>
    /// <param name="asMSBuildPassthrough"><see langword="true"/> to use the MSBuild passthrough form (<c>-p:</c>),
    /// <see langword="false"/> to use the standard form (<c>--property:</c>).</param>
    /// <returns>A string representing the ContinuousIntegrationBuild property setting parameter for the <c>dotnet</c> command.</returns>
    private string ContinuousIntegrationBuildArg(bool asMSBuildPassthrough)
    {
        var prefix = asMSBuildPassthrough ? "-p:" : "--property:";
        return $"{prefix}ContinuousIntegrationBuild={(ContinuousIntegrationBuild ? "true" : "false")}";
    }

    /// <summary>
    /// Runs a <c>dotnet</c> command, forwarding the output to the reporter according to the current verbosity.
    /// </summary>
    /// <param name="args">The base arguments to pass to <c>dotnet</c>, constructed by the calling method.</param>
    /// <param name="invocation">The resolved invocation configuration: its arguments are appended after
    /// <paramref name="args"/>, and its environment variables are applied to the child process.</param>
    /// <param name="trailingArgs">Arguments appended after everything else, so they cannot be overridden by
    /// configured or forwarded arguments (e.g. the <c>ContinuousIntegrationBuild</c> property).</param>
    /// <param name="appendVerbosity"><see langword="true"/> to append a <c>--verbosity</c> argument reflecting the
    /// current verbosity; <see langword="false"/> for commands that do not accept it (e.g. <c>dotnet nuget push</c>)
    /// or already carry it.</param>
    /// <param name="outputStreaming">The output streaming configuration for the <c>dotnet</c> invocation.</param>
    /// <param name="outputEncoding">The encoding that decodes the output of the command,
    /// or <see langword="null"/> to use the encoding of the console.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the spawned <c>dotnet</c> child process.</param>
    /// <returns>A <see cref="Task{ProcessResult}"/> representing the ongoing operation, with a result
    /// describing child process outcome.</returns>
    private Task<ProcessResult> RunDotNetAsync(
        IReadOnlyList<string> args,
        DotNetInvocationConfig invocation,
        IReadOnlyList<string> trailingArgs,
        bool appendVerbosity,
        OutputStreaming outputStreaming,
        Encoding? outputEncoding,
        bool throwOnNonZero = true,
        CancellationToken cancellationToken = default)
    {
        var finalArgs = MergeInvocation(args, invocation, trailingArgs);
        var options = new ProcessRunOptions {
            Environment = ChildEnvironment(invocation.Env),
            OutputEncoding = outputEncoding,
            OnStandardOutputLine = x => _reporter.ChildOutput(x, outputStreaming.Verbosity),
            OnStandardErrorLine = x => _reporter.ChildError(x, outputStreaming.Verbosity),
            ThrowOnNonZeroExitCode = throwOnNonZero,
        };
        return _processRunner.RunOrFailBuildAsync(
            DotNetMuxer.Path,
            appendVerbosity ? finalArgs.Append($"--verbosity={_reporter.Verbosity}") : finalArgs,
            options,
            cancellationToken);
    }
}
