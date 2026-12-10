// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Specifies whether a version declaration is a pin, and the reason for an unmanaged version.
/// </summary>
/// <remarks>
/// <para>No value is an error. An unmanaged version stays as its file states it.</para>
/// </remarks>
internal enum VersionManagement
{
    /// <summary>The version declaration is a pin.</summary>
    Managed,

    /// <summary>
    /// The version declaration states an exact version match in bracket notation, such as <c>[13.0.4]</c>.
    /// </summary>
    BracketExactVersion,

    /// <summary>The version declaration states a version range, such as <c>[1.0,2.0)</c>.</summary>
    VersionRange,

    /// <summary>The version declaration states a floating version, such as <c>1.*</c>.</summary>
    FloatingVersion,

    /// <summary>NuGet reads the version text as neither a version nor a version range.</summary>
    UnreadableVersion,

    /// <summary>The MSBuild item has <c>VersionOverride</c> metadata.</summary>
    VersionOverride,

    /// <summary>
    /// The declaring file states the version with an MSBuild expression of the form <c>$(...)</c>,
    /// <c>@(...)</c>, or <c>%(...)</c>.
    /// </summary>
    IndirectVersion,

    /// <summary>
    /// In the declaring file, <c>bv</c> finds no literal and no MSBuild expression that sets the version.
    /// </summary>
    UnknownOrigin,
}
