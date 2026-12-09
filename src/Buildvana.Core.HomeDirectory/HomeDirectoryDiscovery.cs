// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.IO;
using Buildvana.Core.Configuration;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Core.HomeDirectory;

/// <summary>
/// Finds the home directory: the nearest directory, from a start directory upward, that holds a home marker.
/// </summary>
/// <remarks>
/// <para>A home marker is a file at one of these paths, relative to the directory it marks:</para>
/// <list type="bullet">
/// <item><description><c>buildvana.jsonc</c>;</description></item>
/// <item><description><c>.git</c>, as in a Git worktree or submodule;</description></item>
/// <item><description><c>.git/HEAD</c>, as in a regular Git repository.</description></item>
/// </list>
/// <para>Buildvana SDK finds its home directory by the same rules, in <c>src/Buildvana.Sdk/Sdk/Sdk.props</c>.
/// A change to this class needs the same change in that file.</para>
/// </remarks>
public static class HomeDirectoryDiscovery
{
    /// <summary>
    /// Walks up from <paramref name="startDirectory"/> (inclusive), looking for the nearest directory
    /// that contains a home marker.
    /// </summary>
    /// <param name="startDirectory">The directory from which to begin the search. Resolved against the current process's
    /// working directory if relative.</param>
    /// <param name="homeDirectory">When this method returns <see langword="true"/>, the absolute path of the discovered
    /// home directory, with a trailing directory separator; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if a home directory was discovered; otherwise, <see langword="false"/>.</returns>
    public static bool TryDiscover(string startDirectory, [MaybeNullWhen(false)] out string homeDirectory)
    {
        Guard.IsNotNullOrEmpty(startDirectory);

        var current = Path.GetFullPath(startDirectory);
        while (current is not null)
        {
            if (ContainsMarker(current))
            {
                homeDirectory = NormalizeDirectory(current);
                return true;
            }

            current = Path.GetDirectoryName(current);
        }

        homeDirectory = null;
        return false;
    }

    /// <summary>
    /// Determines whether a directory contains a home marker, and is therefore a home directory.
    /// </summary>
    /// <param name="directory">The directory to test. Resolved against the current process's working directory
    /// if relative.</param>
    /// <returns><see langword="true"/> if <paramref name="directory"/> contains a home marker;
    /// otherwise, <see langword="false"/>.</returns>
    /// <remarks>
    /// <para>A walk of a home directory calls this method on each subdirectory, so that it leaves alone the files
    /// of a nested home directory, such as a Git submodule.</para>
    /// </remarks>
    public static bool ContainsMarker(string directory)
    {
        Guard.IsNotNullOrEmpty(directory);

        var hasConfigFile = File.Exists(Path.Combine(directory, BuildvanaJsonConfig.FileName));

        // A regular repository has a .git directory containing HEAD; a worktree or submodule has a .git file.
        var hasGitMarker = File.Exists(Path.Combine(directory, ".git", "HEAD"))
            || File.Exists(Path.Combine(directory, ".git"));

        return hasConfigFile || hasGitMarker;
    }

    private static string NormalizeDirectory(string path)
    {
        var full = Path.GetFullPath(path);
        return full.EndsWith(Path.DirectorySeparatorChar) ? full : full + Path.DirectorySeparatorChar;
    }
}
