// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Identifies a version declaration within one file.
/// </summary>
/// <param name="ItemType">The MSBuild item type in upper case, or an empty string for a version declaration that
/// is not an MSBuild item.</param>
/// <param name="Id">The package id in upper case.</param>
/// <param name="VersionText">The version text, with the whitespace around it removed.</param>
internal readonly record struct DeclarationKey(string ItemType, string Id, string VersionText);
