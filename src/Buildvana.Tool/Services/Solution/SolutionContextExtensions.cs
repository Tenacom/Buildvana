// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using CommunityToolkit.Diagnostics;
using Microsoft.VisualStudio.SolutionPersistence.Model;

namespace Buildvana.Tool.Services.Solution;

/// <summary>
/// Provides extension methods for <see cref="SolutionContext"/> instances.
/// </summary>
#pragma warning disable CA1034 // Nested types should not be visible — false positive on C# 14 extension blocks; fixed in .NET 11, backport to .NET 10 requested in https://github.com/dotnet/sdk/issues/53984
#pragma warning disable CA1708 // Identifiers should differ by more than case — false positive on classes with C# 14 extension blocks; fixed in .NET 11, https://github.com/dotnet/sdk/issues/51716
internal static class SolutionContextExtensions
{
    extension(SolutionContext @this)
    {
        /// <summary>
        /// Gets the absolute path of the directory containing the solution file.
        /// </summary>
        public string SolutionDirectory
        {
            get
            {
                var directory = Path.GetDirectoryName(@this.SolutionPath);
                Debug.Assert(directory is not null, "GetDirectoryName returns null only for a root, and a file path is not one.");
                return directory;
            }
        }

        /// <summary>
        /// Gets the absolute paths of the solution's project files, in the order the solution file states them.
        /// </summary>
        public IReadOnlyList<string> ProjectPaths => [.. @this.Model.SolutionProjects.Select(@this.ResolveProjectPath)];

        /// <summary>
        /// Gets the global properties given to every project by a build of the solution, such as <c>SolutionDir</c>.
        /// </summary>
        /// <remarks>
        /// <para>Give these properties to an MSBuild invocation that builds or evaluates projects of the solution
        /// without the solution file. Each project then resolves the same paths as in a build of the solution.</para>
        /// </remarks>
        public IReadOnlyDictionary<string, string> SolutionBuildProperties
        {
            get
            {
                // A project may derive its output paths from these properties, as in `$(SolutionDir)bin/`.
                // Names and values follow AddGlobalProperties in MSBuild's SolutionProjectGenerator, where
                // SolutionDir ends with a directory separator.
                var directory = @this.SolutionDirectory;
                return new Dictionary<string, string>(StringComparer.Ordinal) {
                    ["SolutionDir"] = Path.EndsInDirectorySeparator(directory) ? directory : $"{directory}{Path.DirectorySeparatorChar}",
                    ["SolutionExt"] = Path.GetExtension(@this.SolutionPath),
                    ["SolutionFileName"] = Path.GetFileName(@this.SolutionPath),
                    ["SolutionName"] = Path.GetFileNameWithoutExtension(@this.SolutionPath),
                    ["SolutionPath"] = @this.SolutionPath,
                };
            }
        }

        /// <summary>
        /// Resolves a path that is relative to <see cref="SolutionDirectory"/> into an absolute path,
        /// normalizing path separators so values stored with <c>\</c> (e.g. paths read from a <c>.sln</c>)
        /// resolve correctly on Unix.
        /// </summary>
        /// <param name="relativePath">The path to resolve. Absolute paths are returned as-is, modulo full-path normalization.</param>
        /// <returns>The absolute path.</returns>
        public string ResolvePath(string relativePath)
        {
            Guard.IsNotNull(relativePath);
            var normalized = relativePath
                .Replace('\\', Path.DirectorySeparatorChar)
                .Replace('/', Path.DirectorySeparatorChar);
            return Path.GetFullPath(Path.Combine(@this.SolutionDirectory, normalized));
        }

        /// <summary>
        /// Resolves the absolute path of the project file represented by <paramref name="project"/>.
        /// </summary>
        /// <param name="project">The project whose file path should be resolved.</param>
        /// <returns>The absolute path of <paramref name="project"/>'s project file.</returns>
        public string ResolveProjectPath(SolutionProjectModel project)
        {
            Guard.IsNotNull(project);
            return @this.ResolvePath(project.FilePath);
        }
    }
}
