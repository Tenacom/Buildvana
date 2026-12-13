// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the feeds that <c>bv release</c> pushes packages to. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record NuGetFeedsConfig
{
    /// <summary>
    /// Gets the feed of prerelease versions, or <see langword="null"/> when no feed is configured.
    /// </summary>
    /// <remarks>
    /// <para>When <c>buildvana.jsonc</c> states no prerelease feed, the value is the feed of <see cref="Release"/>.</para>
    /// </remarks>
    public NuGetFeedConfig? Prerelease { get; init; }

    /// <summary>
    /// Gets the feed of stable versions, or <see langword="null"/> when none is configured.
    /// </summary>
    public NuGetFeedConfig? Release { get; init; }
}
