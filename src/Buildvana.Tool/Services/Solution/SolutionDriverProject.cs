// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security;
using System.Text;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Solution;

/// <summary>
/// Creates the text of a driver project, an MSBuild project that runs one target on chosen projects of a solution.
/// </summary>
/// <remarks>
/// <para>A driver project takes the place of the solution file in two cases. A target of Buildvana SDK cannot run
/// on the solution file, because MSBuild requires every project of a solution to define the target. A build of
/// some target frameworks alone cannot run on it either, because a build of the solution builds every target
/// framework of each project.</para>
/// <para>The driver project asks for the target with <c>SkipNonexistentTargets</c>, so a project without the
/// target contributes nothing instead of ending the run.</para>
/// <para>One invocation of MSBuild runs the target on every project, in parallel, in one process. One
/// <c>dotnet msbuild</c> per project would load MSBuild and the .NET SDK once per project.</para>
/// </remarks>
internal static class SolutionDriverProject
{
    /// <summary>
    /// The name of the target <c>bv</c> asks the driver project for.
    /// </summary>
    public const string TargetName = "BV_RunSolutionTarget";

    // The characters MSBuild reads as syntax rather than as text. A path may hold any of them: parentheses
    // are ordinary in `Program Files (x86)`, and a semicolon would otherwise split one path into two items.
    private const string SpecialCharacters = "%$@;*?'()";

    /// <summary>
    /// Creates the text of a driver project that runs a target on the given projects.
    /// </summary>
    /// <param name="projects">The projects to run the target on.</param>
    /// <param name="projectTargetName">The name of the target to run on each project. The driver project skips a
    /// project that does not define the target.</param>
    /// <returns>The text of the driver project.</returns>
    public static string Create(IReadOnlyList<SolutionDriverItem> projects, string projectTargetName)
    {
        Guard.IsNotNull(projects);
        Guard.IsNotNullOrEmpty(projectTargetName);
        var items = string.Join("\n", projects.Select(static project => FormatItem(project)));

        return $"""
                <Project>

                  <ItemGroup>
                {items}
                  </ItemGroup>

                  <Target Name="{TargetName}">
                    <MSBuild Projects="@(BV_SolutionProject)"
                             Targets="{projectTargetName}"
                             BuildInParallel="true"
                             SkipNonexistentTargets="true" />
                  </Target>

                </Project>

                """;
    }

    private static string FormatItem(SolutionDriverItem project)
    {
        var include = Escape(project.ProjectPath);
        return project.TargetFramework is { } targetFramework
            ? $"""    <BV_SolutionProject Include="{include}" AdditionalProperties="TargetFramework={Escape(targetFramework)}" />"""
            : $"""    <BV_SolutionProject Include="{include}" />""";
    }

    // A value goes into the driver project through two layers, and each has its own escaping: MSBuild's,
    // which turns a syntax character into a %XX sequence it reads back as text, and XML's.
    private static string Escape(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            _ = SpecialCharacters.Contains(c, StringComparison.Ordinal)
                ? builder.Append('%').Append(((int)c).ToString("X2", CultureInfo.InvariantCulture))
                : builder.Append(c);
        }

        return SecurityElement.Escape(builder.ToString());
    }
}
