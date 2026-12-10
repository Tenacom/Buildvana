// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Represents a package item of an MSBuild file, as written in the file.
/// </summary>
/// <param name="ItemType">The item type, such as <c>PackageVersion</c>.</param>
/// <param name="Id">The package id, from the <c>Include</c> attribute. Compare package ids without regard to
/// case.</param>
/// <param name="VersionText">The version text, from the <c>Version</c> attribute or child element, whitespace
/// included. The text may be an unmanaged version, such as a version range or a <c>$(Property)</c>
/// reference.</param>
internal sealed record MsBuildPackageItem(string ItemType, string Id, string VersionText);
