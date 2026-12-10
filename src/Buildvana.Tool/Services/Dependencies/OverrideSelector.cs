// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using Buildvana.Core.Configuration;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Chooses what to do about one vulnerable package of one project.
/// </summary>
internal static class OverrideSelector
{
    /// <summary>
    /// Chooses what to do about a vulnerable package of a project.
    /// </summary>
    /// <param name="request">The facts about the package and the project.</param>
    /// <returns>The decision, which never moves the package to a lower version. An
    /// <see cref="OverrideOutcome.Override"/> decision has the lowest candidate version outside every advisory
    /// and allowed by the update policy.</returns>
    /// <remarks>
    /// <para>An advisory below <see cref="OverrideRequest.AuditLevel"/> does not count.</para>
    /// </remarks>
    public static OverrideDecision Select(OverrideRequest request)
    {
        Guard.IsNotNull(request);
        if (request.IsDirectReference)
        {
            return Blocked("the project references it directly, so moving it is the repository's own call");
        }

        var advisories = Applicable(request);
        if (!IsCovered(advisories, request.ResolvedVersion))
        {
            // The restore reported the package, but no advisory covers the resolved version.
            // Both answers come from the same sources, so the sources disagree, and any version chosen here would be a guess.
            return NoFix("no advisory the sources state covers the version the project resolves");
        }

        return request.CentralVersion is { } centralVersion
            ? SelectForCentralVersion(request, advisories, centralVersion)
            : SelectVersion(request, advisories);
    }

    // The audit of NuGet reports an advisory at or above the audit level of the project.
    // An advisory without a known severity has Unknown, which is below every level.
    // The selector filters the same way, so that it never acts on a finding not reported by the restore.
    private static List<PackageAdvisory> Applicable(OverrideRequest request)
        => [.. request.Advisories.Where(advisory => advisory.Severity >= request.AuditLevel)];

    private static bool IsCovered(List<PackageAdvisory> advisories, NuGetVersion version)
        => advisories.Exists(advisory => advisory.AffectedVersions.Satisfies(version));

    private static OverrideDecision SelectForCentralVersion(
        OverrideRequest request,
        List<PackageAdvisory> advisories,
        NuGetVersion centralVersion)
    {
        if (VersionComparer.VersionRelease.Compare(centralVersion, request.ResolvedVersion) < 0)
        {
            return Blocked(
                $"the repository states {centralVersion.ToNormalizedString()} for it, below the {request.ResolvedVersion.ToNormalizedString()} "
                + "this project resolves, and a promotion would downgrade the project");
        }

        return IsCovered(advisories, centralVersion)
            ? Blocked($"the repository states {centralVersion.ToNormalizedString()} for it, which an advisory covers")
            : new OverrideDecision(OverrideOutcome.Promote, null, null);
    }

    private static OverrideDecision SelectVersion(OverrideRequest request, List<PackageAdvisory> advisories)
    {
        List<NuGetVersion> safe = [
            .. request.Candidates
                .Where(candidate => VersionComparer.VersionRelease.Compare(candidate, request.ResolvedVersion) >= 0)
                .Where(candidate => !IsCovered(advisories, candidate))
                .OrderBy(static candidate => candidate, VersionComparer.VersionRelease),
        ];

        if (safe.Count == 0)
        {
            return NoFix("no version the sources list is outside every advisory");
        }

        var target = safe.Find(candidate => UpdatePolicyEngine.Allows(request.ResolvedVersion, candidate, request.Policy));
        return target is not null
            ? new OverrideDecision(OverrideOutcome.Override, target, null)
            : NoFix(WhyNoVersionWillDo(request, safe));
    }

    private static string WhyNoVersionWillDo(OverrideRequest request, List<NuGetVersion> safe)
    {
        if (request.Policy.Kind == PackageUpdatePolicyKind.Disable)
        {
            return "its policy disables updates";
        }

        List<NuGetVersion> allowedForms = [.. safe.Where(candidate => request.Policy.AllowPrerelease || !candidate.IsPrerelease)];
        return allowedForms.Count == 0
            ? $"every version outside every advisory is a prerelease, and its '{request.Policy}' policy takes stable versions only"
            : $"the lowest version outside every advisory is {allowedForms[0].ToNormalizedString()}, "
                + $"beyond what its '{request.Policy}' policy allows";
    }

    private static OverrideDecision Blocked(string reason) => new(OverrideOutcome.Blocked, null, reason);

    private static OverrideDecision NoFix(string reason) => new(OverrideOutcome.NoFix, null, reason);
}
