// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.SelfUpdate;

/// <summary>
/// Represents a Buildvana version that an MSBuild file or a file-based app of the repository states.
/// </summary>
/// <param name="RelativePath">The path of the file that states the version, relative to the home directory, with
/// <c>/</c> as the separator.</param>
/// <param name="Id">The id of the package, as the file spells it.</param>
/// <param name="VersionText">The version as the file states it, with the white space around it.</param>
/// <param name="Version">The parsed version, or <see langword="null"/> when <paramref name="VersionText"/> is not
/// a literal version. A property reference, a version range, and a floating version are not literal
/// versions.</param>
internal sealed record BuildvanaVersion(string RelativePath, string Id, string VersionText, NuGetVersion? Version);
