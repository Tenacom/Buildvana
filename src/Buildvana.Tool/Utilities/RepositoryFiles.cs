// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.HomeDirectory;
using Buildvana.Core.IO;
using Buildvana.Tool.Infrastructure;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Finds the files of a repository, for the commands that read or rewrite them.
/// </summary>
/// <remarks>
/// <para>The finder leaves out the files ignored by Git, and the build and dependency directories, such as
/// <c>bin</c> and <c>node_modules</c>. It also leaves out each subdirectory that holds a home marker, such as a
/// Git submodule.</para>
/// </remarks>
internal static class RepositoryFiles
{
    // The finder applies these patterns on top of the .gitignore files. The first two are the outputs of bv, at
    // the home directory alone. The others are build and dependency directories, at any depth. The finder skips
    // `.git` by itself.
    private static readonly string[] ExclusionPatterns = [
        "/" + CommonPaths.AllArtifacts + "/",
        "/" + CommonPaths.Scratch + "/",
        "bin/",
        "obj/",
        "node_modules/",
    ];

    /// <summary>
    /// Creates a finder of the files of a repository.
    /// </summary>
    /// <param name="home">The provider of the home directory to walk.</param>
    /// <returns>The finder.</returns>
    public static FileFinder CreateFinder(IHomeDirectoryProvider home)
    {
        Guard.IsNotNull(home);
        return new FileFinder(home.HomeDirectory, ExclusionPatterns, isExcludedDirectory: HomeDirectoryDiscovery.ContainsMarker);
    }
}
