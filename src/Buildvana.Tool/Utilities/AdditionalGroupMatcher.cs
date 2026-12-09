// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using Buildvana.Runtime;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Matches the files of a repository against its additional package groups.
/// </summary>
/// <remarks>
/// <para>A group matches a file when the <see cref="AdditionalPackagesConfig.Files"/> pattern of the group
/// selects the path of the file.</para>
/// <para>Several groups may match one file. The file then belongs to the first of them, in the order of
/// <paramref name="groups"/>.</para>
/// </remarks>
/// <param name="groups">The additional package groups, in the order of the configuration.</param>
internal sealed class AdditionalGroupMatcher(IReadOnlyList<AdditionalPackagesConfig> groups)
{
    private readonly AdditionalGroupMatch[] _groups = [
        .. groups.Select(static group => new AdditionalGroupMatch(group, PathPatternSet.Parse([group.Files]))),
    ];

    /// <summary>
    /// Finds the additional package group of a file.
    /// </summary>
    /// <param name="relativePath">The path of the file, relative to the home directory, with forward slashes.</param>
    /// <returns>The first group that matches the file, with the set of files selected by its pattern, or
    /// <see langword="null"/> if no group matches the file.</returns>
    public AdditionalGroupMatch? Match(string relativePath)
    {
        Guard.IsNotNull(relativePath);
        return _groups.FirstOrDefault(group => group.Files.Contains(relativePath));
    }
}
