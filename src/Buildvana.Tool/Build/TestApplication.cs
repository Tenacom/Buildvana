// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Build;

/// <summary>
/// Describes a test application: a target framework of a project, for which <c>IsTestingPlatformApplication</c> evaluates to <c>true</c>.
/// </summary>
/// <param name="ProjectFile">The absolute path of the project file.</param>
/// <param name="TargetFramework">The target framework, as the project states it, such as <c>net10.0</c>.</param>
/// <param name="RequiredOperatingSystem">The operating system needed to run the application, <c>Windows</c> or <c>macOS</c>,
/// or <see langword="null"/> when <c>bv test</c> runs the application on any host.</param>
/// <param name="SkipReason">The reason why <c>bv test</c> does not run the tests of the application,
/// or <see langword="null"/> when <c>bv test</c> runs them.</param>
internal sealed record TestApplication(
    string ProjectFile,
    string TargetFramework,
    string? RequiredOperatingSystem,
    TestSkipReason? SkipReason);
