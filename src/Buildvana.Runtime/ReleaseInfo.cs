// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the versions of a release. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record ReleaseInfo
{
    /// <summary>
    /// Gets the version being released, in <c>MAJOR.MINOR.PATCH</c> form, without a prerelease tag.
    /// </summary>
    public required string Version { get; init; }

    /// <summary>
    /// Gets the version being released, in full semantic version form.
    /// </summary>
    /// <remarks>
    /// <para>The release tag has this version as its name.</para>
    /// </remarks>
    public required string SemVer { get; init; }

    /// <summary>
    /// Gets the version of the last release before this one, in full semantic version form,
    /// or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    /// <para>The last release is the nearest release tag in the Git history.</para>
    /// <para>The last release may be a prerelease.</para>
    /// </remarks>
    public required string? PreviousVersion { get; init; }

    /// <summary>
    /// Gets a value indicating whether the version being released is a prerelease.
    /// </summary>
    public required bool IsPrerelease { get; init; }

    /// <summary>
    /// Gets a value indicating whether the release is a public release.
    /// </summary>
    public required bool IsPublicRelease { get; init; }
}
