// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using Buildvana.Core.Configuration;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Selects the target version of a pin under an update policy.
/// </summary>
/// <remarks>
/// <para>The candidates need not be sorted, and may repeat. They must include the version of the pin when a
/// source lists it. Otherwise, a pin at the best version comes out as held.</para>
/// <para>Versions compare by precedence, so <c>13.0</c> and <c>13.0.0</c> are one version. A selection never
/// lowers a pin.</para>
/// </remarks>
internal static class UpdatePolicyEngine
{
    /// <summary>
    /// Selects the target version of a pin of the <c>sdks</c>, <c>tools</c>, or <c>packages</c> scope.
    /// </summary>
    /// <param name="current">The version of the pin.</param>
    /// <param name="candidates">The available versions of the package.</param>
    /// <param name="policy">The update policy to apply.</param>
    /// <returns>The selection.</returns>
    public static TargetSelection Select(
        NuGetVersion current,
        IReadOnlyCollection<NuGetVersion> candidates,
        PackageUpdatePolicy policy)
    {
        Guard.IsNotNull(current);
        Guard.IsNotNull(candidates);
        if (policy.Kind == PackageUpdatePolicyKind.Disable)
        {
            return ComposeDisabled(candidates);
        }

        List<NuGetVersion> inWindow = [.. candidates.Where(candidate => IsInWindow(current, candidate, policy.Kind))];
        return Compose(current, candidates, inWindow, policy.AllowPrerelease);
    }

    /// <summary>
    /// Selects the target version of the .NET SDK baseline.
    /// </summary>
    /// <param name="current">The version of the .NET SDK baseline.</param>
    /// <param name="candidates">The available .NET SDK releases.</param>
    /// <param name="policy">The update policy to apply.</param>
    /// <returns>The selection.</returns>
    public static TargetSelection Select(
        NuGetVersion current,
        IReadOnlyCollection<NetSdkRelease> candidates,
        NetSdkUpdatePolicy policy)
    {
        Guard.IsNotNull(current);
        Guard.IsNotNull(candidates);
        if (policy.Kind == NetSdkUpdatePolicyKind.Disable)
        {
            return ComposeDisabled([.. candidates.Select(release => release.Version)]);
        }

        // Under lts, the short-term support releases leave the candidate set, and the window is the one of major.
        // LatestStable and LatestPreview still come from every release, because they report what lies beyond
        // the policy.
        var isLtsOnly = policy.Kind == NetSdkUpdatePolicyKind.Lts;
        var eligible = candidates.Where(release => !isLtsOnly || release.IsLts).Select(release => release.Version);
        List<NuGetVersion> inWindow = [.. eligible.Where(candidate => IsInWindow(current, candidate, policy.Kind))];
        List<NuGetVersion> all = [.. candidates.Select(release => release.Version)];
        return Compose(current, all, inWindow, policy.AllowPrerelease);
    }

    /// <summary>
    /// Determines whether an update policy allows a move from one version to another.
    /// </summary>
    /// <param name="current">The version to move from.</param>
    /// <param name="candidate">The version to move to.</param>
    /// <param name="policy">The update policy.</param>
    /// <returns><see langword="true"/> if the policy allows the move; otherwise, <see langword="false"/>.</returns>
    /// <remarks>
    /// <para>The method does not compare the two versions. A <paramref name="candidate"/> below
    /// <paramref name="current"/> may be allowed.</para>
    /// </remarks>
    public static bool Allows(NuGetVersion current, NuGetVersion candidate, PackageUpdatePolicy policy)
    {
        Guard.IsNotNull(current);
        Guard.IsNotNull(candidate);
        var isAllowedForm = policy.AllowPrerelease || !candidate.IsPrerelease;
        return policy.Kind != PackageUpdatePolicyKind.Disable
            && isAllowedForm
            && IsInWindow(current, candidate, policy.Kind);
    }

    // Under disable, LatestStable and LatestPreview still report the candidates.
    // A caller that resolves nothing for a disabled pin passes no candidate, and gets null for both.
    private static TargetSelection ComposeDisabled(IReadOnlyCollection<NuGetVersion> candidates)
        => CreateSelection(TargetSelectionOutcome.Disabled, target: null, candidates);

    // Both Select overloads handle disable before this method.
    // NuGetVersion.Revision reads zero on a version with three fields.
    private static bool IsInWindow(NuGetVersion current, NuGetVersion candidate, PackageUpdatePolicyKind kind)
        => kind switch {
            PackageUpdatePolicyKind.Exact => IsSameMajorMinorPatch(current, candidate) && candidate.Revision == current.Revision,
            PackageUpdatePolicyKind.Revision => IsSameMajorMinorPatch(current, candidate),
            PackageUpdatePolicyKind.Patch => IsSameMajorMinor(current, candidate),
            PackageUpdatePolicyKind.Minor => candidate.Major == current.Major,
            PackageUpdatePolicyKind.Major => true,
            _ => false,
        };

    // Select has already removed the short-term support releases for lts, so the window is the one of major.
    private static bool IsInWindow(NuGetVersion current, NuGetVersion candidate, NetSdkUpdatePolicyKind kind)
        => kind switch {
            NetSdkUpdatePolicyKind.Patch => IsSameMajorMinor(current, candidate) && FeatureBand(candidate) == FeatureBand(current),
            NetSdkUpdatePolicyKind.Feature => IsSameMajorMinor(current, candidate),
            NetSdkUpdatePolicyKind.Minor => candidate.Major == current.Major,
            NetSdkUpdatePolicyKind.Major or NetSdkUpdatePolicyKind.Lts => true,
            _ => false,
        };

    private static bool IsSameMajorMinorPatch(NuGetVersion a, NuGetVersion b)
        => IsSameMajorMinor(a, b) && a.Patch == b.Patch;

    private static bool IsSameMajorMinor(NuGetVersion a, NuGetVersion b) => a.Major == b.Major && a.Minor == b.Minor;

    // The patch field of a .NET SDK version is featureBand * 100 + patch.
    // 10.0.402 has feature band 4 and patch 2.
    private static int FeatureBand(NuGetVersion version) => version.Patch / 100;

    private static TargetSelection Compose(
        NuGetVersion current,
        IReadOnlyCollection<NuGetVersion> candidates,
        IReadOnlyCollection<NuGetVersion> inWindow,
        bool allowPrerelease)
    {
        // The stable release of a prerelease pin outranks the pin, so stabilization needs no rule of its own.
        var best = Highest(inWindow.Where(candidate => allowPrerelease || !candidate.IsPrerelease));
        var outcome = Classify(current, best);
        return CreateSelection(outcome, outcome == TargetSelectionOutcome.Update ? best : null, candidates);
    }

    // A prerelease below LatestStable is no target for a manual edit, so LatestPreview leaves it out.
    private static TargetSelection CreateSelection(
        TargetSelectionOutcome outcome,
        NuGetVersion? target,
        IReadOnlyCollection<NuGetVersion> candidates)
    {
        var latestStable = Highest(candidates.Where(candidate => !candidate.IsPrerelease));
        var latestPreview = Highest(candidates.Where(candidate => candidate.IsPrerelease && IsAbove(candidate, latestStable)));
        return new() {
            Outcome = outcome,
            Target = target,
            LatestStable = latestStable,
            LatestPreview = latestPreview,
        };
    }

    private static bool IsAbove(NuGetVersion version, NuGetVersion? floor)
        => floor is null || VersionComparer.VersionRelease.Compare(version, floor) > 0;

    // Max returns null for an empty sequence of a reference type.
    private static NuGetVersion? Highest(IEnumerable<NuGetVersion> versions)
        => versions.Max<NuGetVersion>(VersionComparer.VersionRelease);

    // A best version below the pin holds the pin, because no selection lowers a pin.
    // Examples: a prerelease pin under a stable-only policy, and a delisted pin with no listed version above it.
    private static TargetSelectionOutcome Classify(NuGetVersion current, NuGetVersion? best)
    {
        if (best is null)
        {
            return TargetSelectionOutcome.Held;
        }

        var comparison = VersionComparer.VersionRelease.Compare(best, current);
        return comparison > 0 ? TargetSelectionOutcome.Update
            : comparison == 0 ? TargetSelectionOutcome.UpToDate
            : TargetSelectionOutcome.Held;
    }
}
