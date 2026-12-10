// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Tool.Services.Dependencies;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.SelfUpdate;

/// <summary>
/// Picks the target version of a <c>bv self-update</c> run.
/// </summary>
/// <remarks>
/// <para>The resolver starts from a reference version. The reference version is the version of the local bv, or
/// the version of the running bv when the tool manifest has no bv entry.</para>
/// <para>A candidate is a version of bv that the package sources list, at or above the reference version. The
/// resolver never takes a version that a package source has delisted, because a delisted version is often a
/// vulnerable one.</para>
/// <para>When no option chooses the target version, the resolver picks the latest stable candidate. When no
/// candidate is stable, and the reference version is a prerelease, it picks the latest candidate.</para>
/// <para>A repository at a stable version therefore never moves to a prerelease by itself. A repository at a
/// prerelease moves to the first stable version that reaches it, whatever newer prereleases exist.</para>
/// <para>With <c>--preview</c>, the resolver picks the latest candidate, stable or prerelease.</para>
/// <para>When these rules give no version, the target version is the reference version itself.</para>
/// <para>Two options state the target version. <c>--repair</c> takes the version of the local bv, and
/// <c>--to</c> takes the version that it gives. The resolver then asks no package source, and does not check
/// that the version exists.</para>
/// </remarks>
internal sealed class SelfUpdateTargetResolver
{
    private const string ToolPackageId = ToolManifest.BvPackageId;

    private readonly IPackageVersionSource _versionSource;
    private readonly NuGetVersion _ownVersion;

    /// <summary>
    /// Initializes a new instance of the <see cref="SelfUpdateTargetResolver"/> class.
    /// </summary>
    /// <param name="versionSource">The package sources to ask for the versions of bv.</param>
    /// <param name="ownVersion">The version of the running bv.</param>
    public SelfUpdateTargetResolver(IPackageVersionSource versionSource, NuGetVersion ownVersion)
    {
        Guard.IsNotNull(versionSource);
        Guard.IsNotNull(ownVersion);
        _versionSource = versionSource;
        _ownVersion = ownVersion;
    }

    /// <summary>
    /// Asynchronously picks the target version of an update.
    /// </summary>
    /// <param name="request">The request of the invocation.</param>
    /// <param name="manifestEntry">The bv entry of the tool manifest.</param>
    /// <param name="cancellationToken">A token that, when signalled, cancels the lookup.</param>
    /// <returns>A task that represents the asynchronous operation. The task result is the target version, with a
    /// clause that says where it came from.</returns>
    /// <exception cref="BuildFailedException">
    /// <para><paramref name="request"/> asks for a repair, and <paramref name="manifestEntry"/> has no
    /// version.</para>
    /// <para>- or -</para>
    /// <para>No package source is configured.</para>
    /// <para>- or -</para>
    /// <para>No package source knows bv.</para>
    /// <para>- or -</para>
    /// <para>A package source could not be reached.</para>
    /// </exception>
    public async Task<SelfUpdateTarget> ResolveAsync(
        SelfUpdateRequest request,
        BvManifestEntry manifestEntry,
        CancellationToken cancellationToken = default)
    {
        Guard.IsNotNull(request);
        Guard.IsNotNull(manifestEntry);
        if (request.To is { } stated)
        {
            return new SelfUpdateTarget(stated, $"The version given with --to is {stated.ToNormalizedString()}");
        }

        if (request.Repair)
        {
            return manifestEntry.Version is { } manifestVersion
                ? new SelfUpdateTarget(manifestVersion, $"The tool manifest has {ToolPackageId} {manifestVersion.ToNormalizedString()}")
                : throw new BuildFailedException(
                    $"--repair updates the repository to the {ToolPackageId} version that the tool manifest states, "
                    + $"but {ToolManifest.FileName} has no {ToolPackageId} entry. "
                    + $"Run '{ToolPackageId} self-update' without --repair to update the repository to the latest version.");
        }

        var reference = manifestEntry.Version ?? _ownVersion;
        var candidates = await ReadCandidatesAsync(reference, cancellationToken).ConfigureAwait(false);
        var best = request.Preview ? Highest(candidates) : HighestByDefault(reference, candidates);
        if (best is not null)
        {
            var qualifier = request.Preview ? ", prereleases included," : string.Empty;
            return new SelfUpdateTarget(
                best,
                $"The latest {ToolPackageId} on the package sources{qualifier} is {best.ToNormalizedString()}");
        }

        var referenceText = reference.ToNormalizedString();
        var origin = manifestEntry.Version is null ? "This bv is version" : $"The tool manifest has {ToolPackageId}";
        return new SelfUpdateTarget(reference, $"{origin} {referenceText}, and the package sources list nothing newer");
    }

    // When `stable` is null, every candidate is a prerelease, so Highest(candidates) is the latest prerelease.
    private static NuGetVersion? HighestByDefault(NuGetVersion reference, IReadOnlyList<NuGetVersion> candidates)
    {
        var stable = Highest(candidates.Where(static version => !version.IsPrerelease));
        return stable ?? (reference.IsPrerelease ? Highest(candidates) : null);
    }

    // Enumerable.Max returns null for an empty sequence of a reference type.
    private static NuGetVersion? Highest(IEnumerable<NuGetVersion> versions)
        => versions.Max<NuGetVersion>(VersionComparer.VersionRelease);

    private async Task<IReadOnlyList<NuGetVersion>> ReadCandidatesAsync(
        NuGetVersion reference,
        CancellationToken cancellationToken)
    {
        BuildFailedException.ThrowIf(
            _versionSource.Sources.Count == 0,
            $"No package source is configured, so {ToolPackageId} has nowhere to look its latest version up.");
        var catalog = await _versionSource.GetVersionsAsync(ToolPackageId, cancellationToken).ConfigureAwait(false);

        // A package source that does not know bv is a misconfigured source. Without this failure, the target
        // version would be the reference version, and the summary would say "unchanged".
        BuildFailedException.ThrowIf(
            catalog.Listed.Count == 0 && catalog.Unlisted.Count == 0,
            $"No configured package source knows {ToolPackageId}. Sources: {string.Join(", ", _versionSource.Sources)}.");
        return [.. catalog.Listed.Where(version => VersionComparer.VersionRelease.Compare(version, reference) >= 0)];
    }
}
