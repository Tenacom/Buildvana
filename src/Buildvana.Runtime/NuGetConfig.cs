// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the NuGet settings of <c>bv release</c>. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record NuGetConfig
{
    /// <summary>
    /// Gets the feeds that <c>bv release</c> pushes packages to.
    /// </summary>
    public NuGetFeedsConfig Feeds { get; init; } = new();
}
