// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents an entry of <see cref="DependenciesConfig.Policies"/>, an update policy for the package ids
/// matching a pattern.
/// </summary>
/// <remarks>
/// <para>A rule does not apply to the .NET SDK version.</para>
/// </remarks>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record UpdatePolicyRule
{
    /// <summary>
    /// Gets the pattern matched against a package id.
    /// </summary>
    /// <remarks>
    /// <para>A <c>*</c> matches any run of characters, an empty one included. Any other character matches
    /// itself, in any case. The pattern must match the whole id.</para>
    /// </remarks>
    public required string Pattern { get; init; }

    /// <summary>
    /// Gets the update policy of a matching package, as a policy string (see
    /// <see cref="DependencyScopesConfig"/>).
    /// </summary>
    public required string Policy { get; init; }
}
