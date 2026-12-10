// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the update policy of each dependency scope, as a policy string.
/// </summary>
/// <remarks>
/// <para>A policy string names the furthest an automatic update may move a version. A trailing <c>-</c>
/// allows prerelease versions, as in <c>minor-</c>.</para>
/// <para>The <c>netsdk</c> scope accepts <c>disable</c>, <c>patch</c>, <c>feature</c>, <c>minor</c>,
/// <c>major</c>, and <c>lts</c>. Every other scope accepts <c>disable</c>, <c>exact</c>, <c>revision</c>,
/// <c>patch</c>, <c>minor</c>, and <c>major</c>. Each property holds a policy string valid for its scope.</para>
/// </remarks>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record DependencyScopesConfig
{
    /// <summary>
    /// Gets the policy of the <c>netsdk</c> scope, for the .NET SDK version stated in <c>global.json</c>.
    /// </summary>
    [JsonPropertyName("netsdk")]
    public string NetSdk { get; init; } = "major";

    /// <summary>Gets the policy of the <c>sdks</c> scope, for the MSBuild project SDKs.</summary>
    public string Sdks { get; init; } = "minor";

    /// <summary>Gets the policy of the <c>tools</c> scope, for the .NET local tools.</summary>
    public string Tools { get; init; } = "minor";

    /// <summary>Gets the policy of the <c>packages</c> scope, for the NuGet packages.</summary>
    public string Packages { get; init; } = "minor";
}
