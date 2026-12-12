// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.ProjectEvaluation;
using Buildvana.Runtime;
using Buildvana.Tool.Infrastructure;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Solution;

/// <summary>
/// Reads the model of the solution's projects, as MSBuild evaluates the projects in a build configuration.
/// </summary>
internal sealed class SolutionInfoReader(
    ISolutionContextFactory solutions,
    SolutionTargetRunner runner,
    IReporter reporter)
{
    private static readonly SolutionTarget<ProjectEvaluationDump> Target = new(
        Name: "BV_DumpProjectEvaluation",
        OutputDirectory: CommonPaths.ProjectEvaluationDump,
        OutputDirectoryProperty: "BV_ProjectEvaluationDumpDirectory",
        ContentDescription: "project evaluation",
        TypeInfo: ProjectEvaluationDumpJsonContext.Default.ProjectEvaluationDump);

    // MSBuild compares configurations case-insensitively, but the output paths keep the case they are given,
    // and a case-sensitive file system tells them apart.
    private readonly Dictionary<string, SolutionInfo> _models = new(StringComparer.Ordinal);

    /// <summary>
    /// Returns the model of the solution's projects in the given build configuration.
    /// </summary>
    /// <param name="configuration">The build configuration to evaluate the projects in.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the spawned process.</param>
    /// <returns>A <see cref="Task{TResult}"/> representing the ongoing operation, whose result is the model of the
    /// solution's projects.</returns>
    /// <exception cref="BuildFailedException">The solution file could not be parsed, the evaluation failed, or a
    /// file could not be read.</exception>
    /// <remarks>
    /// <para>Only the first call for a configuration causes an evaluation of the projects.
    /// Subsequent calls for the same configuration get the same result, without further evaluations.</para>
    /// </remarks>
    public async Task<SolutionInfo> ReadAsync(string configuration, CancellationToken cancellationToken = default)
    {
        Guard.IsNotNullOrEmpty(configuration);
        if (_models.TryGetValue(configuration, out var model))
        {
            return model;
        }

        model = await EvaluateAsync(configuration, cancellationToken).ConfigureAwait(false);
        _models[configuration] = model;
        return model;
    }

    /// <summary>
    /// Builds the model of a solution's projects from the files written by the project evaluation target.
    /// </summary>
    /// <param name="solutionFile">The full path of the solution file, or <see langword="null"/> when there is
    /// none.</param>
    /// <param name="configuration">The build configuration the projects were evaluated in.</param>
    /// <param name="projectPaths">The full paths of the solution's projects, in solution order.</param>
    /// <param name="dumps">The content of each file the target wrote, in any order.</param>
    /// <returns>The model, with one entry per project path.</returns>
    /// <remarks>
    /// <para>A project the Buildvana SDK does not reach writes no file. Its entry states the path of the
    /// project file, and <see langword="null"/> for every evaluated fact.</para>
    /// </remarks>
    internal static SolutionInfo Describe(
        string? solutionFile,
        string configuration,
        IReadOnlyList<string> projectPaths,
        IReadOnlyList<ProjectEvaluationDump> dumps)
    {
        var dumpsByPath = new Dictionary<string, ProjectEvaluationDump>(StringComparer.OrdinalIgnoreCase);
        foreach (var dump in dumps)
        {
            _ = dumpsByPath.TryAdd(dump.ProjectFullPath, dump);
        }

        return new() {
            SolutionFile = solutionFile,
            Configuration = configuration,
            Projects = [
                .. projectPaths.Select(path => dumpsByPath.TryGetValue(path, out var dump) ? Evaluated(path, dump) : NotEvaluated(path)),
            ],
        };
    }

    private static ProjectInfo Evaluated(string path, ProjectEvaluationDump dump)
        => new() {
            ProjectFile = path,
            IsMultiTargeting = dump.IsMultiTargeting,
            IsPackable = dump.IsPackable,
            PackAsTool = dump.PackAsTool,
            PackageId = dump.PackageId,
            TargetFrameworks = [
                .. dump.TargetFrameworks.Select(static targetFramework => new TargetFrameworkInfo {
                    TargetFramework = targetFramework.TargetFramework,
                    TargetFrameworkIdentifier = targetFramework.TargetFrameworkIdentifier,
                    TargetPlatformIdentifier = targetFramework.TargetPlatformIdentifier,
                    TargetPath = targetFramework.TargetPath,
                    DocumentationFile = targetFramework.DocumentationFile,
                    OutputType = targetFramework.OutputType,
                    IsTestProject = targetFramework.IsTestProject,
                    IsTestingPlatformApplication = targetFramework.IsTestingPlatformApplication,
                }),
            ],
        };

    private static ProjectInfo NotEvaluated(string path)
        => new() {
            ProjectFile = path,
            IsMultiTargeting = null,
            IsPackable = null,
            PackAsTool = null,
            PackageId = null,
            TargetFrameworks = [],
        };

    private async Task<SolutionInfo> EvaluateAsync(string configuration, CancellationToken cancellationToken)
    {
        if (solutions.TryCreate() is not { } solution)
        {
            reporter.Info("No solution file found: hooks get no projects.");
            return Describe(solutionFile: null, configuration, projectPaths: [], dumps: []);
        }

        var projectPaths = solution.ProjectPaths;
        if (projectPaths.Count == 0)
        {
            return Describe(solution.SolutionPath, configuration, projectPaths, dumps: []);
        }

        reporter.Info($"Evaluating the solution's projects in configuration {configuration}...");
        var properties = new Dictionary<string, string> { ["Configuration"] = configuration };
        var dumps = await runner.RunAsync(Target, solution, properties, cancellationToken).ConfigureAwait(false);

        if (dumps.Count == 0)
        {
            reporter.Warning(
                "No project of the solution answered the project evaluation, so bv test finds no test projects, "
                + "and hooks get no evaluated facts. "
                + "Buildvana SDK may reach none of the projects.");
        }

        return Describe(solution.SolutionPath, configuration, projectPaths, dumps);
    }
}
