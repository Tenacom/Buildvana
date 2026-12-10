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
/// Writes the MSBuild project SDK pins a run moves.
/// </summary>
/// <remarks>
/// <para>The scope spans two kinds of file: the <c>msbuild-sdks</c> section of <c>global.json</c>, whose
/// entries are string values, and the <c>#:sdk</c> directives of file-based apps. Each is spliced in place,
/// so nothing outside a version changes.</para>
/// </remarks>
internal sealed class SdkPinWriter(IHomeDirectoryProvider home, IJsonHelper jsonHelper, IReporter reporter)
{
    private const string MsBuildSdksSectionName = "msbuild-sdks";

    /// <summary>
    /// Writes the pins that move.
    /// </summary>
    /// <param name="resolutions">What the run made of the project SDK pins. Only the ones that move are written.</param>
    /// <exception cref="BuildFailedException">A file could not be read or written, or no longer states a pin
    /// the run moves.</exception>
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

    // An editor says whether it wrote anything, and a writer that ignored the answer would report a run it
    // did not make. The file was read moments ago, so a refusal means it changed under us.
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
