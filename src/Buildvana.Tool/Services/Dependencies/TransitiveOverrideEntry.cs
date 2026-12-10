// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents one entry of a transitive override file, as read from disk.
/// </summary>
/// <param name="PackageId">The package id.</param>
/// <param name="Version">The version stated by the entry, as written, or <see langword="null"/> for a reference
/// without a version.</param>
/// <param name="DeclaringFile">The path of the file, relative to the home directory.</param>
internal sealed record TransitiveOverrideEntry(string PackageId, string? Version, string DeclaringFile);
