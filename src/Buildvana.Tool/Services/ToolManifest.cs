// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Buildvana.Core;
using Buildvana.Core.Json;
using CommunityToolkit.Diagnostics;
using Louis.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Services;

/// <summary>
/// Reads and locates the tool manifests of a repository.
/// </summary>
/// <remarks>
/// <para>bv fails on a tool manifest under a <c>.config</c> directory. The .NET CLI reads and writes such a
/// file, and bv would miss the changes in it.</para>
/// </remarks>
internal static class ToolManifest
{
    /// <summary>
    /// Represents the file name of a tool manifest.
    /// </summary>
    /// <remarks>
    /// <para>The value is also the path of the tool manifest of the home directory, relative to the home
    /// directory.</para>
    /// </remarks>
    public const string FileName = "dotnet-tools.json";

    /// <summary>
    /// Represents the path of a tool manifest under <c>.config</c>, relative to the home directory.
    /// </summary>
    public const string LegacyRelativePath = ".config/" + FileName;

    /// <summary>
    /// Represents the package id of bv, which is also the name of its tool command.
    /// </summary>
    public const string BvPackageId = BuildvanaFamily.ToolPackageId;

    /// <summary>
    /// Reads the bv entry of the tool manifest of a home directory.
    /// </summary>
    /// <remarks>
    /// <para>The method reads no tool manifest of a parent directory, unlike the .NET CLI. Pass
    /// <c>--tool-manifest</c> to the .NET CLI, so that it reads the same file.</para>
    /// <para>The method matches the package id without regard to case, as the .NET CLI does.</para>
    /// </remarks>
    /// <param name="jsonHelper">The JSON helper that reads the tool manifest.</param>
    /// <param name="homeDirectory">The home directory.</param>
    /// <returns>The bv entry of the tool manifest. <see cref="BvManifestEntry.HasEntry"/> is also
    /// <see langword="false"/> when the home directory has no tool manifest.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The tool manifest could not be read or parsed.</para>
    /// <para>- or -</para>
    /// <para>The home directory holds a tool manifest under <c>.config</c>.</para>
    /// </exception>
    public static BvManifestEntry ReadBvEntry(IJsonHelper jsonHelper, string homeDirectory)
    {
        Param.NotNull(jsonHelper);
        Param.NotNullOrEmpty(homeDirectory);

        EnsureNoLegacyManifest(homeDirectory);
        var path = Path.Combine(homeDirectory, FileName);
        if (!File.Exists(path))
        {
            return new BvManifestEntry(HasEntry: false, VersionText: null, Version: null);
        }

        var manifest = jsonHelper.LoadObject(path);
        var toolNode = manifest["tools"] is JsonObject tools ? FindBvEntry(tools) : null;
        if (toolNode is not JsonObject toolEntry)
        {
            return new BvManifestEntry(HasEntry: false, VersionText: null, Version: null);
        }

        string? versionText = null;
        _ = toolEntry["version"] is JsonValue versionValue && versionValue.TryGetValue(out versionText);
        var version = NuGetVersion.TryParse(versionText, out var parsed) ? parsed : null;
        return new BvManifestEntry(HasEntry: true, versionText, version);
    }

    /// <summary>
    /// Ensures that the home directory holds no tool manifest under <c>.config</c>.
    /// </summary>
    /// <param name="homeDirectory">The home directory to check.</param>
    /// <exception cref="BuildFailedException">The home directory holds a tool manifest at
    /// <see cref="LegacyRelativePath"/>.</exception>
    public static void EnsureNoLegacyManifest(string homeDirectory)
    {
        Param.NotNullOrEmpty(homeDirectory);
        if (File.Exists(Path.Combine(homeDirectory, LegacyRelativePath)))
        {
            throw LegacyManifestError(homeDirectory, [LegacyRelativePath]);
        }
    }

    /// <summary>
    /// Determines whether a path names a tool manifest, at any depth.
    /// </summary>
    /// <remarks>
    /// <para>The method also returns <see langword="true"/> for a tool manifest under <c>.config</c>. Call
    /// <see cref="IsLegacyManifestPath"/> to tell the two apart.</para>
    /// </remarks>
    /// <param name="relativePath">The path, relative to the home directory, with <c>/</c> as the separator.</param>
    /// <returns><see langword="true"/> if the file name is <c>dotnet-tools.json</c>; otherwise,
    /// <see langword="false"/>.</returns>
    public static bool IsManifestPath(string relativePath)
    {
        Param.NotNull(relativePath);
        return relativePath == FileName || relativePath.EndsWith("/" + FileName, StringComparison.Ordinal);
    }

    /// <summary>
    /// Determines whether a path names a tool manifest under a <c>.config</c> directory, at any depth.
    /// </summary>
    /// <param name="relativePath">The path, relative to the home directory, with <c>/</c> as the separator.</param>
    /// <returns><see langword="true"/> if the path ends with <see cref="LegacyRelativePath"/>; otherwise,
    /// <see langword="false"/>.</returns>
    public static bool IsLegacyManifestPath(string relativePath)
    {
        Param.NotNull(relativePath);
        return relativePath == LegacyRelativePath
            || relativePath.EndsWith("/" + LegacyRelativePath, StringComparison.Ordinal);
    }

    /// <summary>
    /// Creates the exception that reports tool manifests under <c>.config</c> directories.
    /// </summary>
    /// <param name="homeDirectory">The home directory.</param>
    /// <param name="relativePaths">The paths of one or more tool manifests, relative to the home directory, with
    /// <c>/</c> as the separator.</param>
    /// <returns>The exception, with a message that names the fix for each file.</returns>
    public static BuildFailedException LegacyManifestError(string homeDirectory, IReadOnlyList<string> relativePaths)
    {
        Param.NotNullOrEmpty(homeDirectory);
        Guard.IsNotEmpty(relativePaths);
        if (relativePaths.Count > 1)
        {
            var fixes = string.Join("; ", relativePaths.Select(path => FixFor(homeDirectory, path)));
            return new BuildFailedException(
                $"Tool manifests are at {string.Join(", ", relativePaths)}, where bv does not read them. Fix each: {fixes}");
        }

        var legacyPath = relativePaths[0];
        var movedPath = MovedPathOf(legacyPath);
        return ExistsIn(homeDirectory, movedPath)
            ? new BuildFailedException(
                $"A tool manifest is at {legacyPath}, where bv does not read it, and another is at {movedPath}. "
                + $"Merge the tools of {legacyPath} into {movedPath}, then delete {legacyPath}.")
            : new BuildFailedException(
                $"The tool manifest is at {legacyPath}, where bv does not read it. "
                + $"Move it up one level: git mv {legacyPath} {movedPath}");
    }

    private static JsonNode? FindBvEntry(JsonObject tools)
    {
        foreach (var (name, node) in tools)
        {
            if (string.Equals(name, BvPackageId, StringComparison.OrdinalIgnoreCase))
            {
                return node;
            }
        }

        return null;
    }

    // The fix for one manifest, as a phrase of a list.
    private static string FixFor(string homeDirectory, string legacyPath)
    {
        var movedPath = MovedPathOf(legacyPath);
        return ExistsIn(homeDirectory, movedPath)
            ? $"merge the tools of {legacyPath} into {movedPath}, then delete {legacyPath}"
            : $"git mv {legacyPath} {movedPath}";
    }

    // ".config/dotnet-tools.json" becomes "dotnet-tools.json", and "docs/.config/dotnet-tools.json" becomes
    // "docs/dotnet-tools.json".
    private static string MovedPathOf(string legacyPath)
        => legacyPath[..^LegacyRelativePath.Length] + FileName;

    private static bool ExistsIn(string homeDirectory, string relativePath)
        => File.Exists(Path.Combine(homeDirectory, relativePath));
}
