// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Whether <c>bv</c> manages a pin, and what stops it when it does not.
/// </summary>
/// <remarks>
/// <para>Every value but <see cref="Managed"/> and <see cref="UnknownOrigin"/> names a decision the pin's
/// author made. <see cref="UnknownOrigin"/> means that <c>bv</c> cannot find the text that sets the version,
/// whatever the author decided. None of these values is an error: a repository adopting
/// <c>bv dependencies</c> must not have to rewrite itself first, so an unmanaged version is listed, reported,
/// and left exactly as it is.</para>
/// </remarks>
internal enum VersionManagement
{
    /// <summary>The pin states one exact version, which is the only form an automatic update moves.</summary>
    Managed,

    /// <summary>
    /// The pin states one version in the bracket notation, e.g. <c>[13.0.4]</c>, which asks NuGet for an
    /// exact version match. The same version without brackets is a minimum version, so it is another pin.
    /// </summary>
    BracketExactVersion,

    /// <summary>
    /// The pin states a version range, e.g. <c>[1.0,2.0)</c>: whoever wrote it decided what may resolve.
    /// </summary>
    VersionRange,

    /// <summary>
    /// The pin states a floating version, e.g. <c>1.*</c>: restore picks the highest match every time it
    /// runs, so keeping the version current is already someone else's job.
    /// </summary>
    FloatingVersion,

    /// <summary>The pin states text NuGet reads as neither a version nor a range.</summary>
    UnreadableVersion,

    /// <summary>
    /// The item carries <c>VersionOverride</c> metadata: central package management's per-project exception,
    /// which states that this project departs from the central pin on purpose. The departure is per project
    /// and <c>bv</c>'s policies are per package id, so the two do not meet.
    /// </summary>
    VersionOverride,

    /// <summary>
    /// The declaring file states the version with an MSBuild expression of the form <c>$(...)</c>,
    /// <c>@(...)</c>, or <c>%(...)</c>. The evaluated version is exact, but rewriting the file would break
    /// the indirection its author wanted. Writing the version as a literal is what makes such a pin managed.
    /// </summary>
    IndirectVersion,

    /// <summary>
    /// In the declaring file, <c>bv</c> finds no text that sets the version, as a literal or as an MSBuild
    /// expression. The usual cause is an MSBuild item with an <c>Update</c> attribute, such as
    /// <c>&lt;PackageReference Update="Serilog" Version="2.11.0" /&gt;</c>. MSBuild does not record which item
    /// set a metadata value, so <c>bv</c> cannot tell which text to rewrite.
    /// </summary>
    UnknownOrigin,
}
