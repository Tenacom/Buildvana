// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the resolutions of the version declarations of a repository in the selected scopes.
/// </summary>
/// <remarks>
/// <para>A scope that was not selected is empty. An empty scope therefore does not show that the repository
/// has no version declarations in it.</para>
/// </remarks>
internal sealed record DependencyResolution
{
    /// <summary>
    /// Gets the resolution of the .NET SDK baseline, or <see langword="null"/> for none.
    /// </summary>
    public NetSdkResolution? NetSdk { get; init; }

    /// <summary>Gets the resolutions of the version declarations of the MSBuild project SDKs.</summary>
    public IReadOnlyList<VersionResolution> Sdks { get; init; } = [];

    /// <summary>Gets the resolutions of the version declarations of the .NET local tools.</summary>
    public IReadOnlyList<VersionResolution> Tools { get; init; } = [];

    /// <summary>Gets the resolutions of the version declarations of the packages.</summary>
    public IReadOnlyList<VersionResolution> Packages { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether an apply run would write a target version, or <c>sdk.allowPrerelease</c>.
    /// </summary>
    public bool HasPendingWork
        => NetSdk is { State: VersionResolutionState.Updated } or { WritesAllowPrerelease: true }
            || Sdks.Concat(Tools).Concat(Packages).Any(static resolution => resolution.State == VersionResolutionState.Updated);

    /// <summary>
    /// Creates a resolution in which every version declaration of an inventory is skipped.
    /// </summary>
    /// <param name="inventory">The version declarations.</param>
    /// <param name="policies">The resolver of the effective policy of each version declaration.</param>
    /// <param name="removed">The version declarations of packages to leave out.</param>
    /// <returns>The resolution, without the version declarations in <paramref name="removed"/>.</returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">The <c>UpdatePolicy</c> metadata of a version
    /// declaration is not a policy string.</exception>
    public static DependencyResolution Skipping(
        DependencyInventory inventory,
        EffectivePolicyResolver policies,
        IReadOnlyList<VersionDeclaration> removed)
    {
        Guard.IsNotNull(inventory);
        Guard.IsNotNull(policies);
        Guard.IsNotNull(removed);
        var gone = new HashSet<VersionDeclaration>(removed);
        return new DependencyResolution {
            NetSdk = inventory.NetSdk is { } netSdk ? Skipping(netSdk, policies) : null,
            Sdks = Skipping(inventory.Sdks, policies),
            Tools = Skipping(inventory.Tools, policies),
            Packages = Skipping(inventory.Packages.Where(declaration => !gone.Contains(declaration)), policies),
        };
    }

    private static NetSdkResolution Skipping(NetSdkBaseline baseline, EffectivePolicyResolver policies)
        => new() {
            Baseline = baseline,
            Policy = policies.ResolveNetSdk(),
            State = VersionResolutionState.Skipped,
            WritesAllowPrerelease = false,
        };

    private static IReadOnlyList<VersionResolution> Skipping(
        IEnumerable<VersionDeclaration> declarations,
        EffectivePolicyResolver policies)
    {
        return [
            .. declarations.Select(declaration => new VersionResolution {
                Declaration = declaration,
                Policy = policies.Resolve(declaration),
                State = VersionResolutionState.Skipped,
            }),
        ];
    }
}
