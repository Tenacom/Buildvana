// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Tool.Services.Solution;

namespace Buildvana.Tool.Build;

/// <summary>
/// Describes the build of one target framework of a project.
/// </summary>
/// <param name="ProjectFile">The absolute path of the project file.</param>
/// <param name="TargetFramework">The target framework, as stated in the project, such as <c>net10.0</c>.</param>
/// <param name="IsMultiTargeting"><see langword="true"/> if the project builds through an outer build, with one
/// inner build per target framework; otherwise, <see langword="false"/>.</param>
internal sealed record FrameworkBuild(string ProjectFile, string TargetFramework, bool IsMultiTargeting)
{
    /// <summary>
    /// Creates the item of a driver project that builds this target framework of the project.
    /// </summary>
    /// <returns>The item of the driver project.</returns>
    public SolutionDriverItem ToDriverItem()
    {
        // A project reference to a project that does not multi-target removes the TargetFramework property.
        // With the property, the driver would make MSBuild build such a project twice, once per set of
        // global properties.
        return new(ProjectFile, IsMultiTargeting ? TargetFramework : null);
    }
}
