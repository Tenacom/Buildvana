// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Runtime;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Build;

/// <summary>
/// Lists the test applications of a solution, and selects those to run.
/// </summary>
internal sealed class TestSelection
{
    private const string WindowsOperatingSystem = "Windows";
    private const string MacOSOperatingSystem = "macOS";

    private TestSelection(IReadOnlyList<TestApplication> applications)
    {
        Applications = applications;
        HasTestsToRun = applications.Any(static application => application.SkipReason is null);
        TargetFrameworkFilter = applications.Any(static application => application.SkipReason is not null)
            ? [
                .. applications
                    .Where(static application => application.SkipReason is null)
                    .Select(static application => application.TargetFramework)
                    .Distinct(StringComparer.OrdinalIgnoreCase),
            ]
            : null;
    }

    /// <summary>
    /// Gets every test application of the solution, skipped or not, in the order of the projects and of their target frameworks.
    /// </summary>
    public IReadOnlyList<TestApplication> Applications { get; }

    /// <summary>
    /// Gets a value indicating whether at least one test application is not skipped.
    /// </summary>
    public bool HasTestsToRun { get; }

    /// <summary>
    /// Gets the target frameworks of the test applications to run, or <see langword="null"/> when no test application is skipped.
    /// </summary>
    /// <remarks>
    /// <para>The list is empty when <see cref="HasTestsToRun"/> is <see langword="false"/>.</para>
    /// </remarks>
    public IReadOnlyList<string>? TargetFrameworkFilter { get; }

    /// <summary>
    /// Creates a <see cref="TestSelection"/> from the evaluated projects of a solution.
    /// </summary>
    /// <param name="solution">The model of the solution.</param>
    /// <param name="isHostOperatingSystem">A function that determines whether the host runs an operating system,
    /// such as <see cref="OperatingSystem.IsOSPlatform"/>. Its argument is <c>Windows</c> or <c>macOS</c>.</param>
    /// <param name="requestedFrameworks">The target frameworks to select, compared without regard to case,
    /// or an empty collection to select every target framework.</param>
    /// <returns>A selection of the test applications of <paramref name="solution"/>.</returns>
    public static TestSelection Create(
        SolutionInfo solution,
        Func<string, bool> isHostOperatingSystem,
        IReadOnlyCollection<string> requestedFrameworks)
    {
        Guard.IsNotNull(solution);
        Guard.IsNotNull(isHostOperatingSystem);
        Guard.IsNotNull(requestedFrameworks);
        var requested = new HashSet<string>(requestedFrameworks, StringComparer.OrdinalIgnoreCase);
        List<TestApplication> applications = [];
        foreach (var project in solution.Projects)
        {
            foreach (var targetFramework in project.TargetFrameworks)
            {
                if (!targetFramework.IsTestingPlatformApplication)
                {
                    continue;
                }

                var operatingSystem = GetRequiredOperatingSystem(targetFramework);
                var skipReason = operatingSystem is not null && !isHostOperatingSystem(operatingSystem) ? TestSkipReason.UnsupportedHost
                    : requested.Count > 0 && !requested.Contains(targetFramework.TargetFramework) ? TestSkipReason.NotRequested
                    : (TestSkipReason?)null;

                applications.Add(new(project.ProjectFile, targetFramework.TargetFramework, operatingSystem, skipReason));
            }
        }

        return new(applications);
    }

    // A platform not listed here goes to `dotnet test`, which runs the test application through the run command
    // of the platform's workload.
    // TargetPlatformIdentifier is Windows for every target framework before .NET 5, netstandard2.0 included,
    // so the platform alone does not tell a test application that needs Windows.
    private static string? GetRequiredOperatingSystem(TargetFrameworkInfo targetFramework)
        => targetFramework.TargetFrameworkIdentifier switch {
            ".NETFramework" => WindowsOperatingSystem,
            ".NETCoreApp" => targetFramework.TargetPlatformIdentifier?.ToUpperInvariant() switch {
                "WINDOWS" => WindowsOperatingSystem,
                "MACOS" or "MACCATALYST" or "IOS" or "TVOS" => MacOSOperatingSystem,
                _ => null,
            },
            _ => null,
        };
}
