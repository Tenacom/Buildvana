// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Services.Solution;

/// <summary>
/// Represents a project that <see cref="SolutionDriverProject.Create"/> puts in a driver project.
/// </summary>
/// <param name="ProjectPath">The full path of the project file.</param>
/// <param name="TargetFramework">The value of the <c>TargetFramework</c> property to give the project, or
/// <see langword="null"/> to give it none. Pass <see langword="null"/> for a project that does not multi-target.
/// MSBuild otherwise builds it twice when another project references it.</param>
internal sealed record SolutionDriverItem(string ProjectPath, string? TargetFramework = null);
