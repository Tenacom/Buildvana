// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using NuGet.Common;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents one log entry of a project assets file.
/// </summary>
/// <param name="Code">The NuGet code of the entry.</param>
/// <param name="Level">The level of the entry.</param>
/// <param name="LibraryId">The id of the library concerned by the entry, or an empty string for none.</param>
/// <param name="Message">The message of the entry.</param>
/// <param name="TargetGraphs">The names of the target graphs concerned by the entry, in the form given by
/// <see cref="ProjectAssetsReader"/>. The list is empty for an entry about the whole project.</param>
/// <remarks>
/// <para>An entry at the error level may have an audit code. NuGet logs an audit code as an error in a project
/// that treats warnings as errors.</para>
/// </remarks>
internal sealed record AssetsLogEntry(
    NuGetLogCode Code,
    LogLevel Level,
    string LibraryId,
    string Message,
    IReadOnlyList<string> TargetGraphs)
{
    /// <summary>
    /// Gets a value indicating whether the entry is an audit finding, with a code from NU1901 to NU1904.
    /// </summary>
    public bool IsAuditFinding
        => Code is NuGetLogCode.NU1901 or NuGetLogCode.NU1902 or NuGetLogCode.NU1903 or NuGetLogCode.NU1904;

    /// <summary>
    /// Gets a value indicating whether the entry has an audit code, from NU1900 to NU1905.
    /// </summary>
    public bool IsAuditCode
        => Code is >= NuGetLogCode.NU1900 and <= NuGetLogCode.NU1905;
}
