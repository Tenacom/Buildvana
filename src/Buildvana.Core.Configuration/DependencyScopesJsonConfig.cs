// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Text.Json.Serialization;
using Buildvana.Core.Json.Schema;
using JetBrains.Annotations;

namespace Buildvana.Core.Configuration;

/// <summary>
/// Models the <c>dependencies.scopes</c> section of <c>buildvana.jsonc</c>, with the update policy of each scope.
/// </summary>
/// <remarks>
/// <para><see cref="NetSdk"/> takes the policy strings of <see cref="NetSdkUpdatePolicyKind"/>. The other
/// properties take the policy strings of <see cref="PackageUpdatePolicyKind"/>.</para>
/// </remarks>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record DependencyScopesJsonConfig
{
    /// <summary>Gets the policy string of the <c>netsdk</c> scope, or <see langword="null"/> when unstated.</summary>
    [JsonPropertyName("netsdk")]
    [JsonAllowedValues(UpdatePolicySyntax.NetSdkPolicyValues)]
    [Description("How far an automatic update may move the .NET SDK in global.json.")]
    public string? NetSdk { get; init; }

    /// <summary>Gets the policy string of the <c>sdks</c> scope, or <see langword="null"/> when unstated.</summary>
    [JsonAllowedValues(UpdatePolicySyntax.PackagePolicyValues)]
    [Description("How far an automatic update may move an MSBuild project SDK pin.")]
    public string? Sdks { get; init; }

    /// <summary>Gets the policy string of the <c>tools</c> scope, or <see langword="null"/> when unstated.</summary>
    [JsonAllowedValues(UpdatePolicySyntax.PackagePolicyValues)]
    [Description("How far an automatic update may move a .NET local tool pin.")]
    public string? Tools { get; init; }

    /// <summary>Gets the policy string of the <c>packages</c> scope, or <see langword="null"/> when unstated.</summary>
    [JsonAllowedValues(UpdatePolicySyntax.PackagePolicyValues)]
    [Description("How far an automatic update may move a NuGet package pin.")]
    public string? Packages { get; init; }
}
