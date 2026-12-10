// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Dependencies;
using Buildvana.Core.HomeDirectory;
using Buildvana.Tool.Services.Solution;
using CommunityToolkit.Diagnostics;
using NuGet.Common;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Writes the transitive override files for the vulnerable packages of the solution.
/// </summary>
/// <remarks>
/// <para>A package is vulnerable when the NuGet audit of a project reports it. The lifecycle checks every
/// project of the solution, whatever packages the run selected.</para>
/// <para>Each run writes the override files whole. When no audit finding calls for an override any more, the
/// run leaves it out.</para>
/// </remarks>
internal sealed partial class OverrideLifecycle(
    Lazy<SolutionContext> solution,
    IHomeDirectoryProvider home,
    IDependencyRestorer restorer,
    IVulnerabilityDataSource vulnerabilities,
    IPackageVersionSource versions,
    EffectivePolicyResolver policies,
    SidecarWriter writer,
    IReporter reporter)
{
    // A write changes the graph, so the lifecycle restores and reads the graph again until a pass writes nothing.
    // No real repository needs ten passes. The bound makes a graph that never settles fail the step, so that the command returns.
    private const int MaxPasses = 10;

    /// <summary>
    /// Asynchronously writes the transitive override files for the projects of the solution.
    /// </summary>
    /// <param name="evaluations">The package item dumps of the solution, one per evaluation of a project.</param>
    /// <param name="packages">The resolutions of the version declarations of the packages. A pin that moves
    /// counts at its target version.</param>
    /// <param name="removed">The version declarations removed by the run. The package item dumps still hold
    /// them, because they predate the run.</param>
    /// <param name="cancellationToken">A token that, when signalled, abandons the run.</param>
    /// <returns>A task representing the ongoing operation.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>A restore wrote no project assets file for a project.</para>
    /// <para>- or -</para>
    /// <para>A project assets file could not be read.</para>
    /// <para>- or -</para>
    /// <para>A restore logged an error other than an audit finding or NU1905.</para>
    /// <para>- or -</para>
    /// <para>A restore could not read a package source in full, and logged NU1900.</para>
    /// <para>- or -</para>
    /// <para>A package source, an audit source, or the NuGet configuration could not be read.</para>
    /// <para>- or -</para>
    /// <para>An override file could not be read, written, or removed.</para>
    /// <para>- or -</para>
    /// <para>The override files still changed after ten passes.</para>
    /// </exception>
    public async Task RunAsync(
        IReadOnlyList<PackageItemDump> evaluations,
        IReadOnlyList<VersionResolution> packages,
        IReadOnlyList<VersionDeclaration> removed,
        CancellationToken cancellationToken = default)
    {
        Guard.IsNotNull(evaluations);
        Guard.IsNotNull(packages);
        Guard.IsNotNull(removed);
        var projects = OverrideProject.Create(home, evaluations, packages, removed);
        if (projects.Count == 0)
        {
            reporter.Detail("No project of the solution states where its dependency graph is written, so no override was computed.");
            return;
        }

        reporter.Info("Checking the dependency graph for known vulnerabilities...");
        await RestoreAsync(suppressOverrides: true, cancellationToken).ConfigureAwait(false);
        var assets = Read(projects);
        var state = new RunState();
        for (var pass = 1; pass <= MaxPasses; pass++)
        {
            var verdicts = await DecideAsync(projects, assets, state, cancellationToken).ConfigureAwait(false);
            var changed = writer.Write(state.ToPlan(projects));

            // A pass that writes nothing has read the graph produced by the files on disk, so the graph is settled.
            // The first pass read a graph without the override files, so it settles only when no file exists.
            var isSettled = !changed && (pass > 1 || !state.HasAny);
            if (isSettled)
            {
                Report(verdicts);
                return;
            }

            await RestoreAsync(suppressOverrides: false, cancellationToken).ConfigureAwait(false);
            assets = Read(projects);
        }

        throw new BuildFailedException(
            $"The transitive overrides did not settle in {MaxPasses} passes, so the dependency graph was left as the last pass wrote it.");
    }

    // An override is a lower bound for the whole project.
    // The version it starts from is therefore the highest one resolved by the target graphs of a finding.
    private static IEnumerable<(string PackageId, NuGetVersion Resolved)> FindingsOf(ProjectAssets assets)
    {
        var findings = new Dictionary<string, NuGetVersion>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in assets.Logs.Where(static entry => entry.IsAuditFinding))
        {
            foreach (var package in assets.Packages.Where(package => Concerns(entry, package)))
            {
                var isHigher = !findings.TryGetValue(package.Id, out var known)
                    || VersionComparer.VersionRelease.Compare(package.Version, known) > 0;

                if (isHigher)
                {
                    findings[package.Id] = package.Version;
                }
            }
        }

        return findings.Select(static finding => (finding.Key, finding.Value));
    }

    // A log entry that names no target graph concerns the project as a whole.
    private static bool Concerns(AssetsLogEntry entry, ResolvedPackage package)
        => string.Equals(entry.LibraryId, package.Id, StringComparison.OrdinalIgnoreCase)
            && (entry.TargetGraphs.Count == 0 || entry.TargetGraphs.Contains(package.TargetGraph, StringComparer.Ordinal));

    private async Task<List<string>> DecideAsync(
        IReadOnlyList<OverrideProject> projects,
        Dictionary<string, ProjectAssets> assets,
        RunState state,
        CancellationToken cancellationToken)
    {
        var advisories = await vulnerabilities.ReadAsync(cancellationToken).ConfigureAwait(false);
        var verdicts = new List<string>();
        foreach (var project in projects)
        {
            var projectAssets = assets[project.ProjectFullPath];
            foreach (var (packageId, resolved) in FindingsOf(projectAssets))
            {
                var known = await versions.GetVersionsAsync(packageId, cancellationToken).ConfigureAwait(false);
                var request = new OverrideRequest {
                    ResolvedVersion = resolved,
                    Candidates = known.Listed,
                    Advisories = advisories.For(packageId),
                    AuditLevel = project.AuditLevel,
                    Policy = policies.ResolveTransitive(packageId),

                    // The graph of a later pass lists the references promoted by bv as direct references.
                    // Only a reference stated by the project itself blocks an override.
                    IsDirectReference = projectAssets.DirectReferences.Contains(packageId, StringComparer.OrdinalIgnoreCase)
                        && !state.HasPromotion(project.ProjectFullPath, packageId),
                    CentralVersion = project.CentralVersions.GetValueOrDefault(packageId),
                };

                Accept(state, project, packageId, request, OverrideSelector.Select(request), verdicts);
            }
        }

        return verdicts;
    }

    private void Accept(
        RunState state,
        OverrideProject project,
        string packageId,
        OverrideRequest request,
        OverrideDecision decision,
        List<string> verdicts)
    {
        switch (decision.Outcome)
        {
            // A project with central package management takes the version from the central file.
            // The central file holds one version per package, for every project. Any other project gets the version in its own file.
            case OverrideOutcome.Override when project.ManagesVersionsCentrally:
                Debug.Assert(decision.Version is not null, "OverrideSelector states a version for every override.");
                state.AddCentral(packageId, decision.Version);
                state.AddPromotion(project.ProjectFullPath, packageId, version: null);
                break;
            case OverrideOutcome.Override:
                state.AddPromotion(project.ProjectFullPath, packageId, decision.Version);
                break;
            case OverrideOutcome.Promote:
                state.AddPromotion(project.ProjectFullPath, packageId, version: null);
                break;
            default:
                Debug.Assert(decision.Reason is not null, "OverrideSelector states a reason for every decision that writes nothing.");
                verdicts.Add(Verdict(project, packageId, request, decision.Reason));
                break;
        }
    }

    // The link names an advisory reported by the audit of the project, and covering the resolved version.
    // The first advisory of the package may be about another version.
    private string Verdict(OverrideProject project, string packageId, OverrideRequest request, string reason)
    {
        var advisory = request.Advisories.FirstOrDefault(
            entry => entry.Severity >= request.AuditLevel && entry.AffectedVersions.Satisfies(request.ResolvedVersion));

        var where = home.TryGetRelativePath(project.ProjectFullPath, out var relative) ? relative : project.ProjectFullPath;
        var see = advisory is null ? string.Empty : $" See {advisory.Url}.";
        return $"{packageId} is vulnerable in {where}, and no override can lift it: {reason}.{see}";
    }

    private void Report(List<string> verdicts)
    {
        foreach (var verdict in verdicts)
        {
            reporter.Warning(verdict);
        }
    }

    private async Task RestoreAsync(bool suppressOverrides, CancellationToken cancellationToken)
    {
        // A warning leaves the graph complete, also where the repository makes it an error.
        // The override files must follow the graph, even when the change that makes them stale causes a warning.
        var exitCode = await restorer
            .RestoreAsync(solution.Value, suppressOverrides, disableWarningsAsErrors: true, cancellationToken)
            .ConfigureAwait(false);

        // MSBuild can fail a restore that writes every graph, as under a configured -warnaserror.
        // The lifecycle therefore reads a failure from the log of each assets file, not from the exit code.
        reporter.Detail($"The restore exited with code {exitCode}.");
    }

    private Dictionary<string, ProjectAssets> Read(IReadOnlyList<OverrideProject> projects)
    {
        var assets = new Dictionary<string, ProjectAssets>(StringComparer.OrdinalIgnoreCase);
        foreach (var project in projects)
        {
            assets[project.ProjectFullPath] = ProjectAssetsReader.Read(project.ProjectFullPath, project.AssetsFilePath);
        }

        Judge(assets.Values);
        return assets;
    }

    // Reads the outcome of the restore from the log of each assets file.
    private void Judge(IEnumerable<ProjectAssets> assets)
    {
        foreach (var projectAssets in assets)
        {
            foreach (var entry in projectAssets.Logs)
            {
                Judge(projectAssets, entry);
            }
        }
    }

    private void Judge(ProjectAssets assets, AssetsLogEntry entry)
    {
        // NU1900 means that a package source could not be read, maybe with the vulnerability data of the audit.
        // Files written from part of the advisories could remove an override still needed, so the run stops.
        if (entry.Code == NuGetLogCode.NU1900)
        {
            var message = $"The restore of '{assets.ProjectFullPath}' could not read a package source in full, "
                + $"so the overrides were left as they were. {entry.Message}";

            throw new BuildFailedException(ExitCodes.ExternalProgramFailed, message);
        }

        // NU1905 means that an audit source provided no vulnerability data.
        // The run reports it as a warning, also in a project that makes it an error.
        if (entry.Code == NuGetLogCode.NU1905)
        {
            reporter.Warning(entry.Message);
            return;
        }

        if (entry is { Level: LogLevel.Error, IsAuditFinding: false })
        {
            throw new BuildFailedException(
                ExitCodes.ExternalProgramFailed,
                $"The restore of '{assets.ProjectFullPath}' failed: {entry.Code}: {entry.Message}");
        }
    }
}
