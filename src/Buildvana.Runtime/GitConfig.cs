// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the settings of the commits of <c>bv release</c>. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record GitConfig
{
    /// <summary>
    /// Gets the identity of the commits of <c>bv release</c>, or <see langword="null"/> when none is configured.
    /// </summary>
    /// <remarks>
    /// <para>When the value is <see langword="null"/>, <c>bv release</c> takes the bot identity of the CI platform.
    /// Without one, it takes the identity stated in the Git configuration.</para>
    /// </remarks>
    public GitIdentityConfig? Identity { get; init; }
}
