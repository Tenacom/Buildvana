// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Services.Hosts.GitHub;

/// <summary>
/// The members <c>bv</c> sends to edit a GitHub release.
/// </summary>
internal sealed record GitHubReleaseUpdate
{
    /// <summary>Gets a value indicating whether the release is a draft.</summary>
    public required bool Draft { get; init; }
}
