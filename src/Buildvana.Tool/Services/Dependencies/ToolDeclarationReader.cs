// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Text.Json.Nodes;
using Buildvana.Core;
using Buildvana.Core.HomeDirectory;
using Buildvana.Core.Json;
using Buildvana.Tool.Utilities;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Reads the version declarations of the .NET local tools, from every tool manifest in the home directory and
/// its subdirectories.
/// </summary>
/// <remarks>
/// <para>The tool manifest of the home directory gives no version declaration for a Buildvana package. A tool
/// manifest in a subdirectory gives one for each entry with a version, a <c>bv</c> entry included.</para>
/// </remarks>
internal sealed class ToolDeclarationReader(IHomeDirectoryProvider home, IJsonHelper jsonHelper)
{
    private const string ToolsSectionName = "tools";
    private const string VersionMemberName = "version";

    /// <summary>
    /// Reads the version declarations of the .NET local tools.
    /// </summary>
    /// <returns>One version declaration per tool. The tool manifests come in the order of
    /// <see cref="RepositoryFiles"/>, and the entries of each in file order.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>A tool manifest could not be read or parsed.</para>
    /// <para>- or -</para>
    /// <para>A tool manifest is in a <c>.config</c> directory.</para>
    /// </exception>
    public IReadOnlyList<VersionDeclaration> Read()
    {
        var manifestPaths = new List<string>();
        var legacyPaths = new List<string>();
        foreach (var relativePath in RepositoryFiles.CreateFinder(home).GetFiles())
        {
            if (ToolManifest.IsLegacyManifestPath(relativePath))
            {
                legacyPaths.Add(relativePath);
            }
            else if (ToolManifest.IsManifestPath(relativePath))
            {
                manifestPaths.Add(relativePath);
            }
        }

        // A tool manifest under .config fails the read before any tool manifest is parsed.
        // Otherwise, a repository with both problems would see the parse error alone.
        if (legacyPaths.Count > 0)
        {
            throw ToolManifest.LegacyManifestError(home.HomeDirectory, legacyPaths);
        }

        var declarations = new List<VersionDeclaration>();
        foreach (var relativePath in manifestPaths)
        {
            ReadManifest(relativePath, declarations);
        }

        return declarations;
    }

    private void ReadManifest(string relativePath, List<VersionDeclaration> declarations)
    {
        if (jsonHelper.LoadObject(home.GetFullPath(relativePath))[ToolsSectionName] is not JsonObject tools)
        {
            return;
        }

        var isHomeManifest = relativePath == ToolManifest.FileName;
        foreach (var (id, node) in tools)
        {
            if (isHomeManifest && BuildvanaFamily.Contains(id))
            {
                continue;
            }

            // The dotnet CLI decides what an entry of another shape means, so bv skips the entry.
            if (node is JsonObject entry
                && entry[VersionMemberName] is JsonValue value
                && value.TryGetValue<string>(out var version))
            {
                declarations.Add(VersionDeclaration.Create(DependencyScope.Tools, id, version, relativePath));
            }
        }
    }
}
