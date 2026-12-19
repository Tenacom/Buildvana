// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.IO;
using Buildvana.Runtime;
using Buildvana.Tool.Infrastructure;
using Buildvana.Tool.Services;
using Buildvana.Tool.Services.Hooks;
using Buildvana.Tool.Services.Solution;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Build;

/// <summary>
/// The ordered build pipeline (<c>Clean → Restore → Build → Test → Pack</c>). Owns the body of each
/// <see cref="BuildStep"/> and exposes step-level execution: a single step, a prefix from <see cref="BuildStep.Clean"/>,
/// or an arbitrary contiguous range.
/// </summary>
internal sealed class BuildPipeline
{
    private readonly SolutionContext _solution;
    private readonly SolutionInfoReader _solutionInfo;
    private readonly DotNetService _dotnet;
    private readonly IReporter _reporter;
    private readonly HookRunner _hookRunner;
    private readonly BuildvanaConfig _config;

    /// <summary>
    /// Initializes a new instance of the <see cref="BuildPipeline"/> class.
    /// </summary>
    public BuildPipeline(
        SolutionContext solution,
        SolutionInfoReader solutionInfo,
        DotNetService dotnet,
        IReporter reporter,
        HookRunner hookRunner,
        BuildvanaConfig config)
    {
        Guard.IsNotNull(solution);
        Guard.IsNotNull(solutionInfo);
        Guard.IsNotNull(dotnet);
        Guard.IsNotNull(reporter);
        Guard.IsNotNull(hookRunner);
        Guard.IsNotNull(config);
        _solution = solution;
        _solutionInfo = solutionInfo;
        _dotnet = dotnet;
        _reporter = reporter;
        _hookRunner = hookRunner;
        _config = config;
    }

    /// <summary>
    /// Runs the pipeline from <see cref="BuildStep.Clean"/> through <paramref name="last"/>, inclusive.
    /// </summary>
    /// <param name="last">The last step to run.</param>
    /// <param name="configuration">The MSBuild configuration to build, or <see langword="null"/> for the
    /// resolved default (<c>dotnet.configuration</c>); ignored by <see cref="BuildStep.Clean"/> and
    /// <see cref="BuildStep.Restore"/>.</param>
    /// <param name="targetFrameworks">The target frameworks to build and test, or <see langword="null"/> or an
    /// empty collection for every target framework. Only <see cref="BuildStep.Build"/> and
    /// <see cref="BuildStep.Test"/> read it. With a target framework, <see cref="BuildStep.Build"/> builds every
    /// project not reached by Buildvana SDK for all its target frameworks.</param>
    /// <param name="cancellationToken">A token to observe while running the pipeline. When signalled, the
    /// pipeline stops launching further steps and the running <c>dotnet</c> child process is terminated.</param>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    /// <remarks>
    /// <para>The <see cref="BuildStep.Clean"/> step wipes <see cref="CleanAreas.Default"/>.</para>
    /// </remarks>
    public Task RunThroughAsync(
        BuildStep last,
        string? configuration = null,
        IReadOnlyCollection<string>? targetFrameworks = null,
        CancellationToken cancellationToken = default)
        => RunRangeAsync(BuildStep.Clean, last, configuration, targetFrameworks, cancellationToken);

    /// <summary>
    /// Runs the pipeline from <paramref name="first"/> through <paramref name="last"/>, inclusive.
    /// </summary>
    /// <param name="first">The first step to run.</param>
    /// <param name="last">The last step to run.</param>
    /// <param name="configuration">The MSBuild configuration to build, or <see langword="null"/> for the
    /// resolved default (<c>dotnet.configuration</c>); ignored by <see cref="BuildStep.Clean"/> and
    /// <see cref="BuildStep.Restore"/>.</param>
    /// <param name="targetFrameworks">The target frameworks to build and test, or <see langword="null"/> or an
    /// empty collection for every target framework. Only <see cref="BuildStep.Build"/> and
    /// <see cref="BuildStep.Test"/> read it. With a target framework, <see cref="BuildStep.Build"/> builds every
    /// project not reached by Buildvana SDK for all its target frameworks.</param>
    /// <param name="cancellationToken">A token to observe while running the pipeline. When signalled, the
    /// pipeline stops launching further steps and the running <c>dotnet</c> child process is terminated.</param>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    /// <remarks>
    /// <para>The <see cref="BuildStep.Clean"/> step wipes <see cref="CleanAreas.Default"/>.</para>
    /// </remarks>
    public async Task RunRangeAsync(
        BuildStep first,
        BuildStep last,
        string? configuration = null,
        IReadOnlyCollection<string>? targetFrameworks = null,
        CancellationToken cancellationToken = default)
    {
        Guard.IsLessThanOrEqualTo((int)first, (int)last, nameof(first));
        for (var step = first; step <= last; step++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await RunAsync(step, configuration, targetFrameworks, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Runs a single pipeline step.
    /// </summary>
    /// <param name="step">The step to run.</param>
    /// <param name="configuration">The MSBuild configuration to build, or <see langword="null"/> for the
    /// resolved default (<c>dotnet.configuration</c>); ignored by <see cref="BuildStep.Clean"/> and
    /// <see cref="BuildStep.Restore"/>.</param>
    /// <param name="targetFrameworks">The target frameworks to build and test, or <see langword="null"/> or an
    /// empty collection for every target framework. Only <see cref="BuildStep.Build"/> and
    /// <see cref="BuildStep.Test"/> read it. With a target framework, <see cref="BuildStep.Build"/> builds every
    /// project not reached by Buildvana SDK for all its target frameworks.</param>
    /// <param name="cancellationToken">A token to observe while running the step. When signalled, the
    /// running <c>dotnet</c> child process is terminated.</param>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    /// <remarks>
    /// <para>The <see cref="BuildStep.Clean"/> step wipes <see cref="CleanAreas.Default"/>.</para>
    /// </remarks>
    public async Task RunAsync(
        BuildStep step,
        string? configuration = null,
        IReadOnlyCollection<string>? targetFrameworks = null,
        CancellationToken cancellationToken = default)
    {
        // The pipeline resolves the default itself, so that a caller with nothing to say about the
        // configuration does not have to inject the resolved configuration just to repeat it; only
        // `bv release` states one explicitly (release.configuration).
        configuration ??= _config.DotNet.Configuration;
        Guard.IsNotNullOrEmpty(configuration);
        await RunStepAsync(
            step,
            () => step switch {
                BuildStep.Clean => WipeAsync(CleanAreas.Default, cancellationToken),
                BuildStep.Restore => RestoreAsync(cancellationToken),
                BuildStep.Build => BuildAsync(configuration, targetFrameworks ?? [], cancellationToken),
                BuildStep.Test => TestAsync(configuration, targetFrameworks ?? [], cancellationToken),
                BuildStep.Pack => PackAsync(configuration, cancellationToken),
                _ => ThrowHelper.ThrowArgumentOutOfRangeException<Task>(nameof(step), step, "Unknown build step."),
            }).ConfigureAwait(false);
    }

    /// <summary>
    /// Asynchronously runs the <see cref="BuildStep.Clean"/> step on the specified areas.
    /// </summary>
    /// <param name="areas">The areas to wipe.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">
    /// <para>A directory of an area could not be deleted.</para>
    /// <para>- or -</para>
    /// <para><paramref name="areas"/> includes <see cref="CleanAreas.Hooks"/>, and the hooks could not be listed.</para>
    /// </exception>
    /// <exception cref="OperationCanceledException">The cancellation token was canceled.</exception>
    public Task CleanAsync(CleanAreas areas, CancellationToken cancellationToken = default)
        => RunStepAsync(BuildStep.Clean, () => WipeAsync(areas, cancellationToken));

    private async Task RunStepAsync(BuildStep step, Func<Task> run)
    {
        using var activity = _reporter.BeginActivity(step.ToString());
        await run().ConfigureAwait(false);
        activity.Complete();
    }

    private Task WipeAsync(CleanAreas areas, CancellationToken cancellationToken)
    {
        if (areas.HasFlag(CleanAreas.Build))
        {
            foreach (var project in _solution.Model.SolutionProjects)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var projectDirectory = Path.GetDirectoryName(_solution.ResolveProjectPath(project));
                Debug.Assert(projectDirectory is not null, "GetDirectoryName returns null only for a root, and a file path is not one.");
                UserDirectory.DeleteIfExists(Path.Combine(projectDirectory, "bin"), _reporter);
                UserDirectory.DeleteIfExists(Path.Combine(projectDirectory, "obj"), _reporter);
            }
        }

        WipeHomeSubdirectory(areas, CleanAreas.Artifacts, CommonPaths.AllArtifacts);
        WipeHomeSubdirectory(areas, CleanAreas.Scratch, CommonPaths.Scratch);
        WipeHomeSubdirectory(areas, CleanAreas.Test, CommonPaths.TestResults);
        if (areas.HasFlag(CleanAreas.Hooks))
        {
            _hookRunner.CleanBuildCaches(cancellationToken);
        }

        WipeHomeSubdirectory(areas, CleanAreas.VisualStudio, ".vs");
        WipeHomeSubdirectory(areas, CleanAreas.ReSharper, "_ReSharper.Caches");
        return Task.CompletedTask;
    }

    private void WipeHomeSubdirectory(CleanAreas areas, CleanAreas area, string path)
    {
        if (areas.HasFlag(area))
        {
            UserDirectory.DeleteIfExists(_solution.ResolvePath(path), _reporter);
        }
    }

    private Task RestoreAsync(CancellationToken cancellationToken)
        => _dotnet.RestoreSolutionAsync(_solution, cancellationToken);

    private async Task BuildAsync(
        string configuration,
        IReadOnlyCollection<string> targetFrameworks,
        CancellationToken cancellationToken)
    {
        if (targetFrameworks.Count == 0)
        {
            await _dotnet.BuildSolutionAsync(_solution, configuration, restore: false, cancellationToken).ConfigureAwait(false);
            return;
        }

        var solutionInfo = await _solutionInfo.ReadAsync(configuration, cancellationToken).ConfigureAwait(false);
        var selection = BuildSelection.Create(solutionInfo, targetFrameworks);
        ReportBuildSelection(selection);
        if (selection.Builds.Count == 0 && selection.UnreachedProjects.Count == 0)
        {
            _reporter.Notice("No project targets a framework that --framework names, so nothing is built.");
            return;
        }

        // `dotnet test` runs a test project that Buildvana SDK does not reach in every target framework,
        // so such a project builds in full.
        await _dotnet.BuildProjectsAsync(
            _solution,
            [
                .. selection.Builds.Select(static build => build.ToDriverItem()),
                .. selection.UnreachedProjects.Select(static projectFile => new SolutionDriverItem(projectFile)),
            ],
            configuration,
            cancellationToken).ConfigureAwait(false);
    }

    private void ReportBuildSelection(BuildSelection selection)
    {
        foreach (var build in selection.Builds)
        {
            _reporter.Detail($"Building {Path.GetFileName(build.ProjectFile)} for {build.TargetFramework}.");
        }

        foreach (var projectFile in selection.UnmatchedProjects)
        {
            var project = Path.GetFileName(projectFile);
            _reporter.Info($"Skipping the build of {project}: --framework names none of its target frameworks.");
        }

        foreach (var projectFile in selection.UnreachedProjects)
        {
            var project = Path.GetFileName(projectFile);
            _reporter.Notice(
                $"Building {project} for every target framework: Buildvana SDK does not reach it, so its target frameworks are unknown.");
        }

        foreach (var targetFramework in selection.UnmatchedFrameworks)
        {
            _reporter.Notice($"No project targets {targetFramework}.");
        }
    }

    private async Task TestAsync(
        string configuration,
        IReadOnlyCollection<string> targetFrameworks,
        CancellationToken cancellationToken)
    {
        var solutionInfo = await _solutionInfo.ReadAsync(configuration, cancellationToken).ConfigureAwait(false);
        var selection = TestSelection.Create(solutionInfo, OperatingSystem.IsOSPlatform, targetFrameworks);
        if (selection.Applications.Count == 0)
        {
            _reporter.Notice("No test projects found, skipping tests.");
            return;
        }

        foreach (var application in selection.Applications)
        {
            ReportSelection(application);
        }

        foreach (var targetFramework in selection.UnmatchedFrameworks)
        {
            _reporter.Notice($"No test project targets {targetFramework}.");
        }

        if (!selection.HasTestsToRun)
        {
            _reporter.Notice("Every test application was skipped, so no tests run.");
            return;
        }

        await _dotnet.TestSolutionAsync(
            _solution,
            configuration,
            restore: false,
            build: false,
            selection.TargetFrameworkFilter,
            cancellationToken).ConfigureAwait(false);
    }

    private void ReportSelection(TestApplication application)
    {
        var project = Path.GetFileName(application.ProjectFile);
        var targetFramework = application.TargetFramework;
        switch (application.SkipReason)
        {
            case null:
                _reporter.Detail($"Running the {targetFramework} tests of {project}.");
                break;
            case TestSkipReason.UnsupportedHost:
                _reporter.Notice(
                    $"Skipping the {targetFramework} tests of {project}: they run on {application.RequiredOperatingSystem} alone.");
                break;
            case TestSkipReason.NotRequested:
                _reporter.Info($"Skipping the {targetFramework} tests of {project}: --framework does not name {targetFramework}.");
                break;
            default:
                ThrowHelper.ThrowArgumentOutOfRangeException(nameof(application), application.SkipReason, "Unknown skip reason.");
                break;
        }
    }

    private Task PackAsync(string configuration, CancellationToken cancellationToken)
        => _dotnet.PackSolutionAsync(_solution, configuration, restore: false, build: false, cancellationToken);
}
