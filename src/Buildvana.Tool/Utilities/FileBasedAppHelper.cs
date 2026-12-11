// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Provides helpers for dealing with file-based apps (standalone C# files executed via <c>dotnet run</c>).
/// </summary>
internal static class FileBasedAppHelper
{
    /// <summary>
    /// Computes the path of the directory where the .NET SDK stores the build artifacts of a file-based app.
    /// </summary>
    /// <param name="path">The path of the app's C# file. May be relative; resolved against the current directory.</param>
    /// <returns>The full path of the app's artifacts directory, or <see langword="null"/> when the machine has
    /// no cache root for file-based apps (see remarks). The directory may or may not exist, because the .NET SDK
    /// creates it only the first time the app is built.</returns>
    /// <remarks>
    /// <para>This method replicates the .NET SDK's own computation (<c>VirtualProjectBuilder.GetArtifactsPath</c>):
    /// a subdirectory of the user's temporary directory (on Windows) or local application data directory (elsewhere),
    /// named <c>dotnet/runfile/{name}-{hash}</c>, where <c>{name}</c> is the app's file name without extension and
    /// <c>{hash}</c> is the SHA-256 of the app file's full path, uppercased invariantly to normalize casing.</para>
    /// <para>On non-Windows machines, the local application data directory resolves to an empty string when it
    /// does not exist (e.g. a fresh container where <c>~/.local/share</c> was never created). The .NET SDK fails
    /// every build of a file-based app in that state, so no cache can exist. Where the .NET SDK throws, this method
    /// returns <see langword="null"/> instead. A caller can then treat the condition as "nothing has ever been
    /// cached".</para>
    /// <para>The method computes the path itself. An evaluation of the virtual project of the app, with
    /// <c>dotnet build --getProperty:ArtifactsPath</c>, would import Buildvana SDK wherever the
    /// <c>Directory.Build.props</c> of a repository does. A caller such as <c>bv clean</c> must work also when
    /// Buildvana SDK cannot be restored at the version that the repository states, or when the repository is
    /// broken in another way.</para>
    /// </remarks>
    public static string? GetArtifactsDirectory(string path)
    {
        Guard.IsNotNullOrEmpty(path);
        var root = OperatingSystem.IsWindows()
            ? Path.GetTempPath()
            : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (root.Length == 0)
        {
            return null;
        }

        var fullPath = Path.GetFullPath(path);
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(fullPath.ToUpperInvariant())));
        return Path.Join(root, "dotnet", "runfile", $"{Path.GetFileNameWithoutExtension(fullPath)}-{hash}");
    }
}
