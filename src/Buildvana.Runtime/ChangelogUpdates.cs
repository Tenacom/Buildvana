// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Buildvana.Runtime;

/// <summary>
/// Specifies which releases of <c>bv release</c> update <c>CHANGELOG.md</c>.
/// </summary>
public enum ChangelogUpdates
{
    /// <summary>No release updates the changelog.</summary>
    [JsonStringEnumMemberName("none")]
    None,

    /// <summary>A release of a stable version updates the changelog, and a release of a prerelease version does not.</summary>
    [JsonStringEnumMemberName("stable")]
    Stable,

    /// <summary>Every release updates the changelog.</summary>
    [JsonStringEnumMemberName("all")]
    All,
}
