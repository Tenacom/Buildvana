// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Buildvana.Runtime;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Core.Versioning;

/// <summary>
/// The version being built: the specification it comes from, the repository facts it was computed from,
/// and the version strings a build and a release need.
/// </summary>
/// <remarks>
/// <para>An instance is a snapshot of the repository as it stood when <see cref="VersionCalculator.Calculate"/>
/// produced it. Anything that changes the Git height or the version file makes it stale, so a consumer that
/// outlives such a change calculates again instead of holding on to one.</para>
/// </remarks>
public sealed class VersionInfo
{
    private const int ShortCommitIdLength = 10;

    /// <summary>
    /// Initializes a new instance of the <see cref="VersionInfo"/> class, deriving every version string
    /// from the version specification, the repository facts, and the versioning settings.
    /// </summary>
    /// <param name="spec">The version specification read from the version file.</param>
    /// <param name="height">The Git height of the version line, used as the patch number.</param>
    /// <param name="commitId">The SHA of the current <c>HEAD</c> commit, or <see langword="null"/> if the
    /// repository has no commits.</param>
    /// <param name="isPublicRelease"><see langword="true"/> if the current branch produces public releases;
    /// otherwise, <see langword="false"/>.</param>
    /// <param name="prereleaseTag">The prerelease tag to apply, or <see langword="null"/> if the version
    /// is not a prerelease.</param>
    /// <param name="assemblyVersionPrecision">The precision to compute <see cref="AssemblyVersion"/> at.</param>
    internal VersionInfo(
        VersionSpec spec,
        int height,
        string? commitId,
        bool isPublicRelease,
        string? prereleaseTag,
        AssemblyVersionPrecision assemblyVersionPrecision)
    {
        Guard.IsNotNull(spec);
        Spec = spec;
        Height = height;
        CommitId = commitId;
        IsPublicRelease = isPublicRelease;
        PrereleaseTag = prereleaseTag;
        SimpleVersion = FormattableString.Invariant($"{spec.Major}.{spec.Minor}.{height}");
        SemVer = prereleaseTag is null ? SimpleVersion : $"{SimpleVersion}-{prereleaseTag}";
        AssemblyVersion = ComputeAssemblyVersion(spec, height, assemblyVersionPrecision);
        FileVersion = FormattableString.Invariant($"{SimpleVersion}.0");
        InformationalVersion = ComputeInformationalVersion(SemVer, isPublicRelease, commitId);
    }

    /// <summary>
    /// Gets the version specification read from the version file.
    /// </summary>
    public VersionSpec Spec { get; }

    /// <summary>
    /// Gets the Git height of the version line being built, used as the patch number.
    /// </summary>
    public int Height { get; }

    /// <summary>
    /// Gets the SHA of the current HEAD commit, or <see langword="null"/> if the repository has no commits.
    /// </summary>
    public string? CommitId { get; }

    /// <summary>
    /// Gets a value indicating whether a public release can be built, i.e. whether the current branch matches
    /// one of the configured <c>release.branches</c> patterns.
    /// </summary>
    public bool IsPublicRelease { get; }

    /// <summary>
    /// Gets a value indicating whether the version being built is a prerelease.
    /// </summary>
    public bool IsPrerelease => Spec.Prerelease;

    /// <summary>
    /// Gets the prerelease tag of the version being built, as in <c>preview</c>, or <see langword="null"/>
    /// if the version is not a prerelease.
    /// </summary>
    public string? PrereleaseTag { get; }

    /// <summary>
    /// Gets the version in simple <c>MAJOR.MINOR.PATCH</c> form, without any prerelease tag.
    /// </summary>
    public string SimpleVersion { get; }

    /// <summary>
    /// Gets the full semantic version: <see cref="SimpleVersion"/>, plus <c>-tag</c> when the version is a
    /// prerelease. Carries no Git metadata.
    /// </summary>
    public string SemVer { get; }

    /// <summary>
    /// Gets the assembly version: <see cref="VersionSpec.Major"/>, <see cref="VersionSpec.Minor"/>, and
    /// <see cref="Height"/> zeroed out below the configured precision, plus a fourth component that is
    /// always 0.
    /// </summary>
    public string AssemblyVersion { get; }

    /// <summary>
    /// Gets the file version: <see cref="SimpleVersion"/> at full precision, plus a fourth component
    /// that is always 0.
    /// </summary>
    public string FileVersion { get; }

    /// <summary>
    /// Gets the informational version: <see cref="SemVer"/>, plus the first ten characters of
    /// <see cref="CommitId"/> as build metadata, as in <c>1.2.3-preview+0123456789</c>. The value is
    /// <see cref="SemVer"/> alone for a public release, and for a repository with no commit.
    /// </summary>
    public string InformationalVersion { get; }

    private static string ComputeAssemblyVersion(VersionSpec spec, int height, AssemblyVersionPrecision precision)
    {
        var minor = precision >= AssemblyVersionPrecision.Minor ? spec.Minor : 0;
        var build = precision >= AssemblyVersionPrecision.Build ? height : 0;
        return FormattableString.Invariant($"{spec.Major}.{minor}.{build}.0");
    }

    private static string ComputeInformationalVersion(string semVer, bool isPublicRelease, string? commitId)
        => isPublicRelease || commitId is null ? semVer : $"{semVer}+{commitId[..ShortCommitIdLength]}";
}
