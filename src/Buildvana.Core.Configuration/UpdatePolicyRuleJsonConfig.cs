// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using Buildvana.Core.Json;
using Buildvana.Core.Json.Schema;
using JetBrains.Annotations;

namespace Buildvana.Core.Configuration;

/// <summary>
/// Models a member of the <c>dependencies.policies</c> object, which binds a package id pattern to an update policy.
/// </summary>
[JsonKeyedObject(nameof(Pattern), nameof(Policy))]
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record UpdatePolicyRuleJsonConfig
{
    /// <summary>Gets the package id pattern, which is the member name.</summary>
    [JsonSchemaExample("\"Some.Package.*\"")]
    public required string Pattern { get; init; }

    /// <summary>Gets the policy string, which is the member value.</summary>
    [JsonAllowedValues(UpdatePolicySyntax.PackagePolicyValues)]
    [JsonSchemaExample("\"patch\"")]
    [Description("How far an automatic update may move a pin whose id matches.")]
    public required string Policy { get; init; }
}
