// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Buildvana.Runtime;

/// <summary>
/// Specifies the kind of Git host of a repository.
/// </summary>
public enum HostKind
{
    /// <summary><c>bv</c> detects the kind of Git host.</summary>
    [JsonStringEnumMemberName("auto")]
    Auto,

    /// <summary>The Git host is GitHub.</summary>
    [JsonStringEnumMemberName("github")]
    GitHub,

    /// <summary>The Git host is GitLab.</summary>
    [JsonStringEnumMemberName("gitlab")]
    GitLab,

    /// <summary>The Git host is Gitea.</summary>
    [JsonStringEnumMemberName("gitea")]
    Gitea,

    /// <summary>The Git host is Forgejo.</summary>
    [JsonStringEnumMemberName("forgejo")]
    Forgejo,
}
