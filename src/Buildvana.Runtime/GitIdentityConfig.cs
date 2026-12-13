// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the identity of the commits of <c>bv release</c>. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record GitIdentityConfig
{
    /// <summary>
    /// Gets the name of the author and committer of the commits.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the email address of the author and committer of the commits.
    /// </summary>
    public required string Email { get; init; }
}
