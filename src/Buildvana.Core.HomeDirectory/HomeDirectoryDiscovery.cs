// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.IO;
using Buildvana.Core.Configuration;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Core.HomeDirectory;

/// <summary>
/// Canonical implementation of the Buildvana "home directory" discovery algorithm:
/// the nearest directory, starting at a given directory and walking upward, that contains any home marker —
/// a <c>buildvana.json</c> or <c>buildvana.jsonc</c> configuration file, a <c>.git</c> file
/// (worktree or submodule), or a <c>.git/HEAD</c> file (regular repository).
/// </summary>
/// <remarks>
/// <para>The search stops at the first directory (the start directory included) that contains any marker;
/// every marker sits in the directory it marks, so nothing under a subdirectory — the <c>.buildvana</c>
/// directory included — takes part in discovery. Whether a configuration file is actually present at the
/// discovered directory — and which one — is determined separately by <c>BuildvanaJsonConfigProvider</c>.</para>
/// <para>This algorithm mirrors the discovery performed by the Buildvana SDK in
/// <c>src/Buildvana.Sdk/Sdk/Sdk.props</c>. Any change made here MUST be applied to that file as well.</para>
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

        var hasConfigFile = File.Exists(Path.Combine(directory, BuildvanaJsonConfig.JsonFileName))
            || File.Exists(Path.Combine(directory, BuildvanaJsonConfig.JsoncFileName));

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
