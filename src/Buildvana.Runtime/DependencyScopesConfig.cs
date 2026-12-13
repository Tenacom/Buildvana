// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the update policy of each scope of <c>bv dependencies</c>. This class cannot be inherited.
/// </summary>
/// <remarks>
/// <para>Each value is a policy string, such as <c>minor</c>.</para>
/// <para>A trailing <c>-</c>, as in <c>minor-</c>, allows prerelease versions.</para>
/// <para>A scope whose policy is <c>disable</c> is not managed.</para>
/// </remarks>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record DependencyScopesConfig
{
    /// <summary>
    /// Gets the policy string of the <c>netsdk</c> scope, the .NET SDK version stated in <c>global.json</c>.
    /// </summary>
    [JsonPropertyName("netsdk")]
    public string NetSdk { get; init; } = "major";

    /// <summary>
    /// Gets the policy string of the <c>sdks</c> scope, the pins of MSBuild project SDKs.
    /// </summary>
    public string Sdks { get; init; } = "minor";

    /// <summary>
    /// Gets the policy string of the <c>tools</c> scope, the pins of .NET local tools.
    /// </summary>
    public string Tools { get; init; } = "minor";

    /// <summary>
    /// Gets the policy string of the <c>packages</c> scope, the pins of NuGet packages.
    /// </summary>
    public string Packages { get; init; } = "minor";
}
