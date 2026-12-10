// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the resolved settings of the <c>dependencies</c> section of <c>buildvana.jsonc</c>.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record DependenciesConfig
{
    /// <summary>Gets the update policy of each dependency scope.</summary>
    public DependencyScopesConfig Scopes { get; init; } = new();

    /// <summary>
    /// Gets the update policy rules for package ids, in the order stated in <c>buildvana.jsonc</c>.
    /// </summary>
    /// <remarks>
    /// <para>The first rule with a pattern matching a package id gives the policy of the package. Order alone
    /// decides, so a general pattern placed first hides every later rule for the ids it matches.</para>
    /// </remarks>
    public IReadOnlyList<UpdatePolicyRule> Policies { get; init; } = [];

    /// <summary>
    /// Gets the additional package groups, in the order stated in <c>buildvana.jsonc</c>.
    /// </summary>
    public IReadOnlyList<AdditionalPackagesConfig> AdditionalPackages { get; init; } = [];
}
