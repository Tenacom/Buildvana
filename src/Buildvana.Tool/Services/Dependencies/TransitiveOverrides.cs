// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.IO;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Provides the names of the transitive override files, and of the MSBuild property that suppresses them.
/// </summary>
internal static class TransitiveOverrides
{
    /// <summary>
    /// The name of the MSBuild property that leaves the transitive override files out of an evaluation.
    /// </summary>
    /// <remarks>
    /// <para>The <c>Dependencies</c> module of Buildvana SDK reads the property.
    /// <c>docs/04-sdk/03-internal-use-properties.md</c> documents it.</para>
    /// </remarks>
    public const string SuppressionProperty = "BV_SuppressTransitiveOverrides";

    /// <summary>
    /// The name of the transitive override file in the home directory, for the projects with central package
    /// management.
    /// </summary>
    public const string CentralFileName = "Directory.TransitiveOverrides.props";

    /// <summary>
    /// The text after the project name in the name of the transitive override file of a project.
    /// </summary>
    /// <remarks>
    /// <para>The project name is the name of the project file without its extension.</para>
    /// </remarks>
    public const string ProjectFileSuffix = ".TransitiveOverrides.props";

    /// <summary>
    /// Gets the full path of the transitive override file of a project.
    /// </summary>
    /// <param name="projectFullPath">The full path of the project.</param>
    /// <returns>The full path of the file, whether or not it exists.</returns>
    public static string ProjectFilePath(string projectFullPath)
    {
        Guard.IsNotNullOrEmpty(projectFullPath);
        var directory = Path.GetDirectoryName(projectFullPath) ?? string.Empty;
        return Path.Combine(directory, Path.GetFileNameWithoutExtension(projectFullPath) + ProjectFileSuffix);
    }
}
