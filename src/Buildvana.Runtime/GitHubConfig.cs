// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the settings of GitHub as a Git host. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record GitHubConfig
{
    /// <summary>
    /// Gets the name of the environment variable that holds the access token for GitHub.
    /// </summary>
    /// <seealso cref="GitHubConfigExtensions.GetToken"/>
    public string TokenEnv { get; init; } = "GITHUB_TOKEN";
}
