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

    private TestSelection(IReadOnlyList<TestApplication> applications, IReadOnlyList<string> unmatchedFrameworks)
    {
        Applications = applications;
        UnmatchedFrameworks = unmatchedFrameworks;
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
    /// Gets the requested target frameworks matched by no test application, in the order of the request.
    /// </summary>
    /// <remarks>
    /// <para>The returned list does not take into account test applications skipped because of their
    /// incompatibility with the host. A selected framework that is only targeted by one or more such applications
    /// does not appear in the list.</para>
    /// <para>The returned list is deduplicated.</para>
    /// </remarks>
    public IReadOnlyList<string> UnmatchedFrameworks { get; }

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
    /// <remarks>
    /// <para>A test application unable to run on the host gets <see cref="TestSkipReason.UnsupportedHost"/> as its
    /// skip reason, even when <paramref name="requestedFrameworks"/> leaves out its target framework.</para>
    /// </remarks>
    /// <param name="solution">The model of the solution.</param>
    /// <param name="isHostOperatingSystem">A function that determines whether the host runs an operating system,
    /// such as <see cref="OperatingSystem.IsOSPlatform"/>. Its argument is <c>Windows</c> or <c>macOS</c>.</param>
    /// <param name="requestedFrameworks">The target frameworks to select, case insensitive,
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

        var targeted = new HashSet<string>(
            applications.Select(static application => application.TargetFramework),
            StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<string> unmatched = [
            .. requestedFrameworks
                .Where(framework => !targeted.Contains(framework))
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];

        return new(applications, unmatched);
    }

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
