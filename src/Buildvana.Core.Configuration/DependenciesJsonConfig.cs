// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.ComponentModel;
using JetBrains.Annotations;

namespace Buildvana.Core.Configuration;

/// <summary>
/// Models the <c>dependencies</c> section of <c>buildvana.jsonc</c>.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record DependenciesJsonConfig
{
    /// <summary>Gets the <c>scopes</c> section.</summary>
    [Description("Update policy governing each dependency scope.")]
    public DependencyScopesJsonConfig? Scopes { get; init; }

    /// <summary>Gets the members of the <c>policies</c> object, in document order.</summary>
    [Description("Update policy of packages matching an id pattern. The first match wins.")]
    public IReadOnlyList<UpdatePolicyRuleJsonConfig>? Policies { get; init; }

    /// <summary>Gets the members of the <c>additionalPackages</c> object, in document order.</summary>
    [Description("Groups of package versions declared in their own files, keyed by caption.")]
    public IReadOnlyList<AdditionalPackagesJsonConfig>? AdditionalPackages { get; init; }
}
