// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

internal sealed partial class OverrideLifecycle
{
    // The overrides selected so far by the passes of a run. Each pass writes all of them.
    // The graph of a later pass no longer reports a finding fixed by an earlier override.
    // A pass that wrote its own findings alone would remove that override, and the vulnerability would come back.
    private sealed class RunState
    {
        private readonly Dictionary<string, NuGetVersion> _central = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Dictionary<string, NuGetVersion?>> _promotions = new(StringComparer.OrdinalIgnoreCase);

        // True when the run has selected an override, so that a write leaves at least one override file.
        public bool HasAny => _central.Count > 0 || _promotions.Values.Any(static promotions => promotions.Count > 0);

        public bool HasPromotion(string projectFullPath, string packageId)
            => _promotions.TryGetValue(projectFullPath, out var promotions) && promotions.ContainsKey(packageId);

        // The central file holds one version per package, for every project.
        // An override is a lower bound, so the higher of two versions satisfies both projects.
        public void AddCentral(string packageId, NuGetVersion version)
        {
            var isHigher = !_central.TryGetValue(packageId, out var known)
                || VersionComparer.VersionRelease.Compare(version, known) > 0;

            if (isHigher)
            {
                _central[packageId] = version;
            }
        }

        public void AddPromotion(string projectFullPath, string packageId, NuGetVersion? version)
        {
            if (!_promotions.TryGetValue(projectFullPath, out var promotions))
            {
                promotions = new Dictionary<string, NuGetVersion?>(StringComparer.OrdinalIgnoreCase);
                _promotions[projectFullPath] = promotions;
            }

            var isHigher = !promotions.TryGetValue(packageId, out var known)
                || (version is not null && (known is null || VersionComparer.VersionRelease.Compare(version, known) > 0));

            if (isHigher)
            {
                promotions[packageId] = version;
            }
        }

        // The plan holds every project of the solution.
        // An entry with no promotion makes SidecarWriter remove the file of an earlier run.
        public TransitiveOverridePlan ToPlan(IReadOnlyList<OverrideProject> projects)
            => new() {
                Central = [.. _central.Select(static entry => new PackageOverride(entry.Key, entry.Value))],
                Projects = [
                    .. projects.Select(project => new ProjectOverrides {
                        ProjectFullPath = project.ProjectFullPath,
                        Promotions = PromotionsOf(project.ProjectFullPath),
                    }),
                ],
            };

        private IReadOnlyList<PackageOverride> PromotionsOf(string projectFullPath)
            => _promotions.TryGetValue(projectFullPath, out var promotions)
                ? [.. promotions.Select(static entry => new PackageOverride(entry.Key, entry.Value))]
                : [];
    }
}
