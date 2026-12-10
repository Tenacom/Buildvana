// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using Buildvana.Core.Dependencies;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the version declarations of a repository in the selected scopes.
/// </summary>
/// <remarks>
/// <para>A scope that was not selected is empty. An empty scope therefore does not show that the repository
/// has no version declarations in it.</para>
/// </remarks>
internal sealed record DependencyInventory
{
    /// <summary>
    /// Gets the .NET SDK baseline, or <see langword="null"/> for none.
    /// </summary>
    public NetSdkBaseline? NetSdk { get; init; }

    /// <summary>Gets the version declarations of the MSBuild project SDKs.</summary>
    public IReadOnlyList<VersionDeclaration> Sdks { get; init; } = [];

    /// <summary>Gets the version declarations of the .NET local tools.</summary>
    public IReadOnlyList<VersionDeclaration> Tools { get; init; } = [];

    /// <summary>
    /// Gets the version declarations of the packages, from the solution, the additional package groups, and the
    /// <c>#:package</c> directives.
    /// </summary>
    public IReadOnlyList<VersionDeclaration> Packages { get; init; } = [];

    /// <summary>
    /// Gets the package ids of the <c>#:package</c> directives without a version.
    /// </summary>
    public IReadOnlyList<string> DirectiveReferences { get; init; } = [];

    /// <summary>
    /// Gets the package item dumps of the solution, one per evaluation of a project.
    /// </summary>
    public IReadOnlyList<PackageItemDump> Evaluations { get; init; } = [];
}
