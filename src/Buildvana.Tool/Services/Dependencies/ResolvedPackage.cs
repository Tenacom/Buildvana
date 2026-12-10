// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents one package resolved by a restore, in one target graph of one project.
/// </summary>
/// <param name="TargetGraph">The name of the target graph, in the form given by
/// <see cref="ProjectAssetsReader"/>.</param>
/// <param name="Id">The package id.</param>
/// <param name="Version">The resolved version.</param>
/// <remarks>
/// <para>The package may be a reference of the project, or a transitive dependency.</para>
/// </remarks>
internal sealed record ResolvedPackage(string TargetGraph, string Id, NuGetVersion Version);
