// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents a rule that binds a package id pattern to an update policy. This class cannot be inherited.
/// </summary>
/// <remarks>
/// <para>A rule does not apply to the .NET SDK version.</para>
/// </remarks>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record UpdatePolicyRule
{
    /// <summary>
    /// Gets the package id pattern, such as <c>Some.Package.*</c>.
    /// </summary>
    /// <remarks>
    /// <para>The pattern must match a whole package id, without regard to case.</para>
    /// <para>A <c>*</c> matches any run of characters, and any other character matches itself.</para>
    /// </remarks>
    public required string Pattern { get; init; }

    /// <summary>
    /// Gets the policy string of the packages whose id matches <see cref="Pattern"/>.
    /// </summary>
    /// <value>
    /// <para>A policy string, such as <c>patch</c>.</para>
    /// <para>A trailing <c>-</c>, as in <c>patch-</c>, allows prerelease versions.</para>
    /// </value>
    public required string Policy { get; init; }
}
