// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.HomeDirectory;
using Buildvana.Core.Json;
using Buildvana.Tool.Utilities;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Writes the new versions of MSBuild project SDKs, in <c>global.json</c> and in file-based apps.
/// </summary>
internal sealed class SdkPinWriter(IHomeDirectoryProvider home, IJsonHelper jsonHelper, IReporter reporter)
{
    private const string MsBuildSdksSectionName = "msbuild-sdks";

    /// <summary>
    /// Writes the target version of each MSBuild project SDK pin that moves.
    /// </summary>
    /// <param name="resolutions">The resolutions of the version declarations of the MSBuild project SDKs.</param>
    /// <exception cref="BuildFailedException">
    /// <para>A file could not be read or written.</para>
    /// <para>- or -</para>
    /// <para>A file no longer states any of the pins that move in it.</para>
    /// </exception>
    public void Write(IReadOnlyList<VersionResolution> resolutions)
    {
        Guard.IsNotNull(resolutions);
        foreach (var file in DeclarationWriting.Moving(resolutions).GroupBy(static move => move.Pin.DeclaringFile))
        {
            var path = home.GetFullPath(file.Key);
            if (string.Equals(file.Key, GlobalJsonDeclarationReader.RelativePath, StringComparison.Ordinal))
            {
                WriteGlobalJson(path, [.. file]);
            }
            else
            {
                var targets = DeclarationWriting.TargetsOf(file);
                var rewritten = AppDirectiveEditor.RewriteVersions(
                    path,
                    (directive, versionText) => DeclarationWriting.Restate(targets, itemType: null, directive.Id, versionText));

                EnsureWritten(rewritten, path);
            }

            reporter.Detail($"Stated the new versions in {file.Key}.");
        }
    }

    // The run read each version declaration from this file.
    // When an editor writes nothing, the file changed after that read.
    private static void EnsureWritten(bool written, string path)
        => BuildFailedException.ThrowIfNot(written, $"{path} no longer states a project SDK version this run moves.");

    private void WriteGlobalJson(string path, IReadOnlyList<PinMove> moves)
    {
        var targets = new Dictionary<string, NuGetVersion>(StringComparer.OrdinalIgnoreCase);
        foreach (var move in moves)
        {
            targets[move.Pin.Id] = move.Target;
        }

        var rewritten = jsonHelper.RewriteStringValues(
            path,
            (propertyPath, currentValue) => propertyPath is [MsBuildSdksSectionName, var id] && targets.TryGetValue(id, out var target)
                ? VersionTextWriter.Restate(currentValue, target)
                : null);

        EnsureWritten(rewritten, path);
    }
}
