// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the settings of <c>bv dependencies</c>. This class cannot be inherited.
/// </summary>
/// <remarks>
/// <para>A pin takes the first update policy found in this order:</para>
/// <list type="number">
/// <item><description>the <c>UpdatePolicy</c> metadata of its item;</description></item>
/// <item><description>the first rule of <see cref="Policies"/> that matches its package id;</description></item>
/// <item><description>the policy of its additional package group;</description></item>
/// <item><description>the policy of its scope.</description></item>
/// </list>
/// </remarks>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record DependenciesConfig
{
    /// <summary>
    /// Gets the update policy of each scope.
    /// </summary>
    public DependencyScopesConfig Scopes { get; init; } = new();

    /// <summary>
    /// Gets the rules that bind a package id pattern to an update policy, in the order of <c>buildvana.jsonc</c>.
    /// </summary>
    public IReadOnlyList<UpdatePolicyRule> Policies { get; init; } = [];

    /// <summary>
    /// Gets the additional package groups, in the order of <c>buildvana.jsonc</c>.
    /// </summary>
    /// <remarks>
    /// <para>A file that two groups select belongs to the first of them.</para>
    /// </remarks>
    public IReadOnlyList<AdditionalPackagesConfig> AdditionalPackages { get; init; } = [];
}
