// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Reads the version text of a version declaration, as NuGet reads it.
/// </summary>
internal static class VersionTextReader
{
    /// <summary>
    /// Determines whether a version text states a pin, and reads the version.
    /// </summary>
    /// <param name="text">The version text.</param>
    /// <param name="version">When this method returns, the version, if the text states a pin; otherwise,
    /// <see langword="null"/>.</param>
    /// <returns><see cref="VersionManagement.Managed"/>, <see cref="VersionManagement.BracketExactVersion"/>,
    /// <see cref="VersionManagement.VersionRange"/>, <see cref="VersionManagement.FloatingVersion"/>, or
    /// <see cref="VersionManagement.UnreadableVersion"/>.</returns>
    public static VersionManagement Read(string? text, out NuGetVersion? version)
    {
        version = null;
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return VersionManagement.UnreadableVersion;
        }

        // An exact version also parses as a range, with the version as its minimum.
        if (NuGetVersion.TryParse(trimmed, out var parsed))
        {
            version = parsed;
            return VersionManagement.Managed;
        }

        if (!VersionRange.TryParse(trimmed, out var range))
        {
            return VersionManagement.UnreadableVersion;
        }

        return range.IsFloating ? VersionManagement.FloatingVersion
            : IsBracketExact(range) ? VersionManagement.BracketExactVersion
            : VersionManagement.VersionRange;
    }

    // `[13.0.4]` states one version by naming it as both ends of a closed range.
    private static bool IsBracketExact(VersionRange range)
        => range is { HasLowerAndUpperBounds: true, IsMinInclusive: true, IsMaxInclusive: true }
            && VersionComparer.VersionRelease.Equals(range.MinVersion, range.MaxVersion);
}
