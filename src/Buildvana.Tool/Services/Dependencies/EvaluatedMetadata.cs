// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Reads evaluated MSBuild metadata without the whitespace added by the layout of a file.
/// </summary>
internal static class EvaluatedMetadata
{
    /// <summary>
    /// Reads the value of an evaluated metadatum, with the whitespace around it removed.
    /// </summary>
    /// <param name="value">The evaluated value.</param>
    /// <returns>The value, or <see langword="null"/> if it is empty or holds whitespace alone.</returns>
    public static string? Stated(string? value)
    {
        var trimmed = value?.Trim();
        return trimmed is { Length: > 0 } ? trimmed : null;
    }
}
