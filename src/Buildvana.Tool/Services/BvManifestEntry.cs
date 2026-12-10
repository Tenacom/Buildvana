// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services;

/// <summary>
/// Represents the bv entry of a tool manifest, as read by <see cref="ToolManifest.ReadBvEntry"/>.
/// </summary>
/// <remarks>
/// <para>The .NET CLI cannot read a tool manifest whose bv entry has no valid version. No <c>dotnet tool</c>
/// command can then fix the entry.</para>
/// </remarks>
/// <param name="HasEntry"><see langword="true"/> if the tool manifest has a bv entry, with or without a valid
/// version; otherwise, <see langword="false"/>.</param>
/// <param name="VersionText">The text of the version of the entry, or <see langword="null"/> when there is no
/// entry, or the entry has no version string.</param>
/// <param name="Version">The version of the local bv, or <see langword="null"/> when
/// <paramref name="VersionText"/> is missing or does not parse as a version.</param>
internal sealed record BvManifestEntry(bool HasEntry, string? VersionText, NuGetVersion? Version);
