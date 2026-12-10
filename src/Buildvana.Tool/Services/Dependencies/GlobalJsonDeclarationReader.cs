// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using Buildvana.Core;
using Buildvana.Core.HomeDirectory;
using Buildvana.Core.Json;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Reads the .NET SDK baseline and the MSBuild project SDKs stated in <c>global.json</c>.
/// </summary>
/// <remarks>
/// <para>A missing file, section, or member gives no version declaration, and no error. A member whose value
/// is not a string gives none either.</para>
/// </remarks>
internal sealed class GlobalJsonDeclarationReader(IHomeDirectoryProvider home, IJsonHelper jsonHelper)
{
    /// <summary>
    /// The path of <c>global.json</c>, relative to the home directory.
    /// </summary>
    public const string RelativePath = "global.json";

    private const string SdkSectionName = "sdk";
    private const string VersionMemberName = "version";
    private const string AllowPrereleaseMemberName = "allowPrerelease";
    private const string MsBuildSdksSectionName = "msbuild-sdks";

    /// <summary>
    /// Reads the version declarations of <c>global.json</c>.
    /// </summary>
    /// <returns>The version declarations of the file, or an instance without any if the file does not
    /// exist.</returns>
    /// <exception cref="BuildFailedException">The file exists, and could not be read or parsed.</exception>
    public GlobalJsonDeclarations Read()
    {
        var path = home.GetFullPath(RelativePath);
        if (!File.Exists(path))
        {
            return new GlobalJsonDeclarations(null, []);
        }

        var root = jsonHelper.LoadObject(path);
        return new GlobalJsonDeclarations(ReadNetSdk(root), ReadSdks(root));
    }

    private static NetSdkBaseline? ReadNetSdk(JsonObject root)
    {
        if (root[SdkSectionName] is not JsonObject sdk || ReadString(sdk, VersionMemberName) is not { } version)
        {
            return null;
        }

        return NetSdkBaseline.Create(version, ReadBoolean(sdk, AllowPrereleaseMemberName));
    }

    private static List<VersionDeclaration> ReadSdks(JsonObject root)
    {
        if (root[MsBuildSdksSectionName] is not JsonObject sdks)
        {
            return [];
        }

        var declarations = new List<VersionDeclaration>();
        foreach (var (id, node) in sdks)
        {
            if (node is JsonValue value && value.TryGetValue<string>(out var version) && !BuildvanaFamily.Contains(id))
            {
                declarations.Add(VersionDeclaration.Create(DependencyScope.Sdks, id, version, RelativePath));
            }
        }

        return declarations;
    }

    private static string? ReadString(JsonObject parent, string name)
        => parent[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static bool? ReadBoolean(JsonObject parent, string name)
        => parent[name] is JsonValue value && value.TryGetValue<bool>(out var flag) ? flag : null;
}
