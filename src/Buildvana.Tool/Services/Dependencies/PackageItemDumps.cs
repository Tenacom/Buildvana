// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using Buildvana.Core.Dependencies;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Provides methods that read package item dumps.
/// </summary>
internal static class PackageItemDumps
{
    /// <summary>
    /// Pairs each package item dump with the path of its project assets file.
    /// </summary>
    /// <param name="evaluations">The package item dumps, one per evaluation.</param>
    /// <returns>The package item dumps with a <see cref="PackageItemDump.ProjectAssetsFile"/>, each with the path,
    /// in the order given.</returns>
    public static IEnumerable<(PackageItemDump Evaluation, string AssetsFilePath)> WithAssetsFile(
        IEnumerable<PackageItemDump> evaluations)
    {
        foreach (var evaluation in evaluations)
        {
            if (evaluation.ProjectAssetsFile is { Length: > 0 } assetsFilePath)
            {
                yield return (evaluation, assetsFilePath);
            }
        }
    }
}
