// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Represents a <c>#:package</c> or <c>#:sdk</c> directive of a file-based app.
/// </summary>
/// <param name="Kind">The kind of the directive.</param>
/// <param name="Id">The package id, or the id of the MSBuild project SDK, as written in the file. Compare ids
/// without regard to case.</param>
/// <param name="VersionText">The text after the <c>@</c>, without the whitespace around it, or
/// <see langword="null"/> if the directive has no <c>@</c>. The text may be empty. It may also be an
/// unmanaged version.</param>
internal sealed record AppDirective(AppDirectiveKind Kind, string Id, string? VersionText);
