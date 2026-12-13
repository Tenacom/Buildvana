// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents a NuGet feed that <c>bv release</c> pushes packages to. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record NuGetFeedConfig
{
    /// <summary>
    /// Gets the URL of the feed, such as <c>https://api.nuget.org/v3/index.json</c>.
    /// </summary>
    public required string Source { get; init; }

    /// <summary>
    /// Gets the name of the environment variable that holds the API key of the feed.
    /// </summary>
    /// <seealso cref="NuGetFeedConfigExtensions.GetApiKey"/>
    public required string ApiKeyEnv { get; init; }
}
