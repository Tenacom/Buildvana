// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents one entry to write in a transitive override file.
/// </summary>
/// <param name="PackageId">The package id.</param>
/// <param name="Version">The version to write, or <see langword="null"/> for a reference without a
/// version.</param>
/// <remarks>
/// <para>An entry of the <see cref="TransitiveOverrides.CentralFileName"/> file always has a version. In the
/// file of a project, an entry without a version takes its version from a <c>PackageVersion</c> item.</para>
/// </remarks>
internal sealed record PackageOverride(string PackageId, NuGetVersion? Version);
