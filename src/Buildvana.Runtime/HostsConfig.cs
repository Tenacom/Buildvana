// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the settings of each kind of Git host. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record HostsConfig
{
    /// <summary>
    /// Gets the settings of GitHub.
    /// </summary>
    [JsonPropertyName("github")]
    public GitHubConfig GitHub { get; init; } = new();

    /// <summary>
    /// Gets the settings of GitLab.
    /// </summary>
    [JsonPropertyName("gitlab")]
    public GitLabConfig GitLab { get; init; } = new();

    /// <summary>
    /// Gets the settings of Gitea.
    /// </summary>
    [JsonPropertyName("gitea")]
    public GiteaConfig Gitea { get; init; } = new();

    /// <summary>
    /// Gets the settings of Forgejo.
    /// </summary>
    [JsonPropertyName("forgejo")]
    public ForgejoConfig Forgejo { get; init; } = new();
}
