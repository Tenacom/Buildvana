// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Runtime;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Build;

/// <summary>
/// Represents the builds of a solution selected by a set of requested target frameworks.
/// </summary>
internal sealed class BuildSelection
{
    private BuildSelection(
        IReadOnlyList<FrameworkBuild> builds,
        IReadOnlyList<string> unreachedProjects,
        IReadOnlyList<string> unmatchedProjects,
        IReadOnlyList<string> unmatchedFrameworks)
    {
        Builds = builds;
        UnreachedProjects = unreachedProjects;
        UnmatchedProjects = unmatchedProjects;
        UnmatchedFrameworks = unmatchedFrameworks;
    }

    /// <summary>
    /// Gets the builds to run, in the order of the projects and of their target frameworks.
    /// </summary>
    public IReadOnlyList<FrameworkBuild> Builds { get; }

    /// <summary>
    /// Gets the absolute paths of the project files not reached by Buildvana SDK, in the order of the projects.
    /// </summary>
    public IReadOnlyList<string> UnreachedProjects { get; }

    /// <summary>
    /// Gets the absolute paths of the project files that target none of the requested target frameworks, in the
    /// order of the projects.
    /// </summary>
    /// <remarks>
    /// <para>The list holds no project of <see cref="UnreachedProjects"/>, whose target frameworks are unknown.</para>
    /// </remarks>
    public IReadOnlyList<string> UnmatchedProjects { get; }

    /// <summary>
    /// Gets the requested target frameworks that no project targets, each once, in the order of the request.
    /// </summary>
    /// <remarks>
    /// <para>A project of <see cref="UnreachedProjects"/> counts as targeting no framework.</para>
    /// </remarks>
    public IReadOnlyList<string> UnmatchedFrameworks { get; }

    /// <summary>
    /// Selects the builds of the requested target frameworks among the projects of a solution.
    /// </summary>
    /// <param name="solution">The projects of the solution, as evaluated by MSBuild.</param>
    /// <param name="requestedFrameworks">The target frameworks to build, compared without regard to case. An empty
    /// collection selects no build.</param>
    /// <returns>The builds to run, with the projects and the requested target frameworks left without a
    /// build.</returns>
    public static BuildSelection Create(SolutionInfo solution, IReadOnlyCollection<string> requestedFrameworks)
    {
        Guard.IsNotNull(solution);
        Guard.IsNotNull(requestedFrameworks);
        var requested = new HashSet<string>(requestedFrameworks, StringComparer.OrdinalIgnoreCase);
        var targeted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<FrameworkBuild> builds = [];
        List<string> unreached = [];
        List<string> unmatched = [];
        foreach (var project in solution.Projects)
        {
            if (project.IsMultiTargeting is not { } isMultiTargeting)
            {
                unreached.Add(project.ProjectFile);
                continue;
            }

            var count = builds.Count;
            foreach (var targetFramework in project.TargetFrameworks.Select(static info => info.TargetFramework))
            {
                _ = targeted.Add(targetFramework);
                if (requested.Contains(targetFramework))
                {
                    builds.Add(new(project.ProjectFile, targetFramework, isMultiTargeting));
                }
            }

            if (builds.Count == count)
            {
                unmatched.Add(project.ProjectFile);
            }
        }

        IReadOnlyList<string> unmatchedFrameworks = [
            .. requestedFrameworks
                .Where(framework => !targeted.Contains(framework))
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];

        return new(builds, unreached, unmatched, unmatchedFrameworks);
    }
}
