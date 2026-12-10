// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Restates a version text with a new version, and keeps the whitespace around it.
/// </summary>
internal static class VersionTextWriter
{
    /// <summary>
    /// Restates a version text with a target version.
    /// </summary>
    /// <param name="versionText">The version text, as stated in the file, whitespace included.</param>
    /// <param name="target">The target version.</param>
    /// <returns>The text to write in place of <paramref name="versionText"/>, or <see langword="null"/> if
    /// <paramref name="versionText"/> is not a version or already states the target version.</returns>
    /// <remarks>
    /// <para>The text to write keeps the whitespace around the version. It states the target version in
    /// normalized form.</para>
    /// </remarks>
    public static string? Restate(string versionText, NuGetVersion target)
    {
        var start = 0;
        while (start < versionText.Length && char.IsWhiteSpace(versionText[start]))
        {
            start++;
        }

        var end = versionText.Length;
        while (end > start && char.IsWhiteSpace(versionText[end - 1]))
        {
            end--;
        }

        var core = versionText[start..end];
        if (!NuGetVersion.TryParse(core, out var current) || VersionComparer.VersionRelease.Equals(current, target))
        {
            return null;
        }

        return versionText[..start] + target.ToNormalizedString() + versionText[end..];
    }
}
