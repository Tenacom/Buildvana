// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services;

/// <summary>
/// What a repository's .NET tool manifest says about bv, as read by <see cref="ToolManifest.ReadBvEntry"/>.
/// </summary>
/// <remarks>
/// <para>The members encode three states: no entry, an entry without a usable version, and an entry with a usable
/// version.</para>
/// <para>Delegation takes an entry without a usable <see cref="Version"/> as no local bv. <c>bv self-update</c>
/// tells a missing entry from an unusable one. <c>dotnet tool install</c> creates a missing entry. No command of
/// the dotnet CLI rewrites an unusable one, because the CLI cannot parse the manifest either.</para>
/// </remarks>
/// <param name="HasEntry">Whether the manifest has a bv entry at all, usable or not.</param>
/// <param name="VersionText">The entry's raw version text, or <see langword="null"/> when there is no entry or
/// the entry has no version string.</param>
/// <param name="Version">The version of the local bv, or <see langword="null"/> when
/// <paramref name="VersionText"/> is missing or does not parse as a version.</param>
internal sealed record BvManifestEntry(bool HasEntry, string? VersionText, NuGetVersion? Version);
