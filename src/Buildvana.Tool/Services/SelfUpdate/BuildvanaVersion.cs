// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.SelfUpdate;

/// <summary>
/// Represents a Buildvana version stated in an MSBuild file, a file of an additional package group, or a
/// file-based app.
/// </summary>
/// <param name="RelativePath">The path of the file, relative to the home directory, with <c>/</c> as the
/// separator.</param>
/// <param name="Id">The id of the Buildvana package, as spelled in the file.</param>
/// <param name="VersionText">The text of the version in the file, with the white space around it.</param>
/// <param name="Version">The parsed version, or <see langword="null"/> when <paramref name="VersionText"/> is not
/// a literal version, such as a property reference or a version range.</param>
internal sealed record BuildvanaVersion(string RelativePath, string Id, string VersionText, NuGetVersion? Version);
