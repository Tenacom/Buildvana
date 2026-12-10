// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.Configuration;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Resolves version declarations against the package sources and the .NET release index.
/// </summary>
internal sealed class DependencyResolver(
    IPackageVersionSource packageVersions,
    INetSdkReleaseSource netSdkReleases,
    EffectivePolicyResolver policies)
{
    /// <summary>
    /// Asynchronously resolves the version declarations of an inventory.
    /// </summary>
    /// <param name="inventory">The version declarations to resolve.</param>
    /// <param name="request">The filters and the version requested by the invocation.</param>
    /// <param name="cancellationToken">A token that, when signalled, abandons the resolution.</param>
    /// <returns>The resolution of every version declaration in <paramref name="inventory"/>. A version declaration
    /// that no filter of <paramref name="request"/> names is <see cref="VersionResolutionState.Skipped"/>.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>No package source is configured, and a pin or the version stated in <paramref name="request"/>
    /// needs one.</para>
    /// <para>- or -</para>
    /// <para>A package source, the NuGet configuration, or the .NET release index could not be read.</para>
    /// <para>- or -</para>
    /// <para>The <c>UpdatePolicy</c> metadata of a version declaration is not a policy string.</para>
    /// <para>- or -</para>
    /// <para>The package sources do not have the package or the version of a pin.</para>
    /// <para>- or -</para>
    /// <para>The .NET release index does not have the version of the .NET SDK baseline.</para>
    /// <para>- or -</para>
    /// <para>The package sources or the .NET release index do not have the version stated in
    /// <paramref name="request"/>.</para>
    /// <para>- or -</para>
    /// <para><paramref name="request"/> states a version for a package id with no pin in
    /// <paramref name="inventory"/>.</para>
    /// </exception>
    /// <remarks>
    /// <para>The last four cases do not stop the resolution. One exception then holds a diagnostic for
    /// each of them.</para>
    /// </remarks>
    public async Task<DependencyResolution> ResolveAsync(
        DependencyInventory inventory,
        DependencyResolutionRequest request,
        CancellationToken cancellationToken = default)
    {
        Guard.IsNotNull(inventory);
        Guard.IsNotNull(request);
        var errors = new List<BuildDiagnostic>();
        await EnsureStatedVersionExistsAsync(request, errors, cancellationToken).ConfigureAwait(false);
        var netSdk = inventory.NetSdk is null
            ? null
            : await ResolveNetSdkAsync(inventory.NetSdk, request, errors, cancellationToken).ConfigureAwait(false);
        var sdks = await ResolveAllAsync(inventory.Sdks, request, errors, cancellationToken).ConfigureAwait(false);
        var tools = await ResolveAllAsync(inventory.Tools, request, errors, cancellationToken).ConfigureAwait(false);
        var packages = await ResolveAllAsync(inventory.Packages, request, errors, cancellationToken).ConfigureAwait(false);
        var resolution = new DependencyResolution {
            NetSdk = netSdk,
            Sdks = sdks,
            Tools = tools,
            Packages = packages,
        };

        EnsureStatedVersionHasAPin(request, resolution, errors);
        if (errors.Count > 0)
        {
            throw new BuildFailedException("Some pins cannot be resolved, so nothing was updated.", errors);
        }

        return resolution;
    }

    private static BuildDiagnostic Error(string code, string message, string? file = null)
        => new(BuildDiagnosticSeverity.Error, code, message, file);

    // A Buildvana package has a pin only in a tool manifest of a subdirectory.
    // bv self-update moves every other Buildvana version.
    private static void EnsureStatedVersionHasAPin(
        DependencyResolutionRequest request,
        DependencyResolution resolution,
        List<BuildDiagnostic> errors)
    {
        if (request.TargetId is not { } id)
        {
            return;
        }

        var resolutions = resolution.Sdks.Concat(resolution.Tools).Concat(resolution.Packages);
        var hasPin = resolutions.Any(versionResolution => versionResolution.Declaration.Management == VersionManagement.Managed
            && string.Equals(versionResolution.Declaration.Id, id, StringComparison.OrdinalIgnoreCase));
        if (hasPin)
        {
            return;
        }

        var error = BuildvanaFamily.Contains(id)
            ? Error(DiagnosticCodes.CannotManageBuildvanaVersion, $"{id} is a Buildvana package. Use bv self-update.")
            : Error(DiagnosticCodes.NoSuchPin, $"No pin in the selected scopes has the id {id}.");

        errors.Add(error);
    }

    private static VersionResolutionState StateOf(TargetSelectionOutcome outcome)
        => outcome switch {
            TargetSelectionOutcome.Update => VersionResolutionState.Updated,
            TargetSelectionOutcome.UpToDate => VersionResolutionState.UpToDate,
            TargetSelectionOutcome.Disabled => VersionResolutionState.Disabled,
            _ => VersionResolutionState.Held,
        };

    private static VersionResolution NewResolution(
        VersionDeclaration declaration,
        PackageUpdatePolicy policy,
        VersionResolutionState state,
        string note)
        => new() {
            Declaration = declaration,
            Policy = policy,
            State = state,
            Note = note,
        };

    private static NetSdkResolution NewNetSdkResolution(
        NetSdkBaseline baseline,
        NetSdkUpdatePolicy policy,
        VersionResolutionState state,
        bool writesAllowPrerelease,
        string note)
        => new() {
            Baseline = baseline,
            Policy = policy,
            State = state,
            WritesAllowPrerelease = writesAllowPrerelease,
            Note = note,
        };

    // A version declaration that no filter names is still in the resolution, as skipped.
    // A hook that reads one version declaration then finds it in every run.
    private async Task<IReadOnlyList<VersionResolution>> ResolveAllAsync(
        IReadOnlyList<VersionDeclaration> declarations,
        DependencyResolutionRequest request,
        List<BuildDiagnostic> errors,
        CancellationToken cancellationToken)
    {
        var resolutions = new List<VersionResolution>(declarations.Count);
        foreach (var declaration in declarations)
        {
            resolutions.Add(request.Names(declaration.Id)
                ? await ResolveDeclarationAsync(declaration, request, errors, cancellationToken).ConfigureAwait(false)
                : NewResolution(declaration, policies.Resolve(declaration), VersionResolutionState.Skipped, string.Empty));
        }

        return resolutions;
    }

    private async Task<VersionResolution> ResolveDeclarationAsync(
        VersionDeclaration declaration,
        DependencyResolutionRequest request,
        List<BuildDiagnostic> errors,
        CancellationToken cancellationToken)
    {
        var policy = policies.Resolve(declaration);
        if (declaration.Management != VersionManagement.Managed || declaration.Version is not { } current)
        {
            return NewResolution(declaration, policy, VersionResolutionState.Unmanaged, VersionNotes.For(declaration, policy));
        }

        // A stated version overrules the policy, disable included, and may lower the pin.
        // With no argument, the stated version is for the .NET SDK baseline, and TargetId is null.
        if (request.TargetId is not null && request.To is { } stated)
        {
            // The note is about the version in the file after the run.
            var statedNote = VersionNotes.ForVersion(stated, policy);
            return VersionComparer.VersionRelease.Equals(stated, current)
                ? NewResolution(declaration, policy, VersionResolutionState.UpToDate, statedNote)
                : NewResolution(declaration, policy, VersionResolutionState.Updated, statedNote) with { Target = stated };
        }

        // A request for the latest version ignores the kind of the policy, and keeps its prerelease flag.
        // The resolution still carries the policy of the pin.
        var window = request.Latest ? policy with { Kind = PackageUpdatePolicyKind.Major } : policy;
        if (window.Kind == PackageUpdatePolicyKind.Disable)
        {
            return NewResolution(declaration, policy, VersionResolutionState.Disabled, VersionNotes.For(declaration, policy));
        }

        EnsureSourcesAreConfigured();
        var catalog = await packageVersions.GetVersionsAsync(declaration.Id, cancellationToken).ConfigureAwait(false);
        if (catalog.Listed.Count == 0 && catalog.Unlisted.Count == 0)
        {
            errors.Add(Error(DiagnosticCodes.UnknownPackage, $"No configured package source knows {declaration.Id}.", declaration.DeclaringFile));
            return NewResolution(declaration, policy, VersionResolutionState.Skipped, string.Empty);
        }

        if (!catalog.Knows(current))
        {
            errors.Add(Error(
                DiagnosticCodes.UnknownVersion,
                $"No configured package source has {declaration.Id} {declaration.VersionText}.",
                declaration.DeclaringFile));
            return NewResolution(declaration, policy, VersionResolutionState.Skipped, string.Empty);
        }

        // A pin at a delisted version resolves like any other, because a move is the remedy for a delisting.
        // The note is about the version in the file after the run, as for a stated version.
        var selection = UpdatePolicyEngine.Select(current, catalog.Listed, window);
        var state = StateOf(selection.Outcome);
        return new VersionResolution {
            Declaration = declaration,
            Policy = policy,
            State = state,
            Target = selection.Target,
            LatestStable = selection.LatestStable,
            LatestPreview = selection.LatestPreview,
            Note = state == VersionResolutionState.Updated ? VersionNotes.ForVersion(selection.Target, policy)
                : catalog.IsListed(current) ? VersionNotes.For(declaration, policy)
                : VersionNotes.Delisted,
        };
    }

    private async Task<NetSdkResolution> ResolveNetSdkAsync(
        NetSdkBaseline baseline,
        DependencyResolutionRequest request,
        List<BuildDiagnostic> errors,
        CancellationToken cancellationToken)
    {
        var policy = policies.ResolveNetSdk();
        if (baseline.Management != VersionManagement.Managed || baseline.Version is not { } current)
        {
            // No policy acts on an unmanaged version, so the run writes no allowPrerelease.
            return NewNetSdkResolution(baseline, policy, VersionResolutionState.Unmanaged, writesAllowPrerelease: false, string.Empty);
        }

        // The report states a write of allowPrerelease from WritesAllowPrerelease, so the write needs no note.
        var writes = baseline.AllowPrerelease != policy.AllowPrerelease;

        // A stated version overrules the policy.
        if (request is { To: { } stated, TargetId: null })
        {
            return await ResolveStatedNetSdkAsync(baseline, policy, stated, current, writes, errors, cancellationToken)
                .ConfigureAwait(false);
        }

        // A request for the latest version ignores the kind of the policy, as in ResolveDeclarationAsync.
        // Under lts, the target may then be a short-term support release.
        var window = request.Latest ? policy with { Kind = NetSdkUpdatePolicyKind.Major } : policy;
        if (window.Kind == NetSdkUpdatePolicyKind.Disable)
        {
            // Under disable, the run writes nothing to global.json, allowPrerelease included.
            var mismatch = VersionNotes.ForNetSdk(baseline, policy);
            return NewNetSdkResolution(baseline, policy, VersionResolutionState.Disabled, writesAllowPrerelease: false, mismatch);
        }

        var releases = await netSdkReleases.GetReleasesAsync(current, cancellationToken).ConfigureAwait(false);
        if (!releases.Any(release => VersionComparer.VersionRelease.Equals(release.Version, current)))
        {
            errors.Add(Error(
                DiagnosticCodes.UnknownNetSdkVersion,
                $"The .NET release index has no .NET SDK {baseline.VersionText}.",
                GlobalJsonDeclarationReader.RelativePath));
            return NewNetSdkResolution(baseline, policy, VersionResolutionState.Skipped, writes, string.Empty);
        }

        var selection = UpdatePolicyEngine.Select(current, releases, window);
        return new NetSdkResolution {
            Baseline = baseline,
            Policy = policy,
            State = StateOf(selection.Outcome),
            WritesAllowPrerelease = writes,
            Target = selection.Target,
            LatestStable = selection.LatestStable,
            LatestPreview = selection.LatestPreview,
        };
    }

    private async Task<NetSdkResolution> ResolveStatedNetSdkAsync(
        NetSdkBaseline baseline,
        NetSdkUpdatePolicy policy,
        NuGetVersion stated,
        NuGetVersion current,
        bool writes,
        List<BuildDiagnostic> errors,
        CancellationToken cancellationToken)
    {
        var releases = await netSdkReleases.GetReleasesAsync(stated, cancellationToken).ConfigureAwait(false);
        if (!releases.Any(release => VersionComparer.VersionRelease.Equals(release.Version, stated)))
        {
            errors.Add(Error(
                DiagnosticCodes.UnknownNetSdkVersion,
                $"The .NET release index has no .NET SDK {stated.ToNormalizedString()}.",
                GlobalJsonDeclarationReader.RelativePath));
            return NewNetSdkResolution(baseline, policy, VersionResolutionState.Skipped, writes, string.Empty);
        }

        if (VersionComparer.VersionRelease.Equals(stated, current))
        {
            return NewNetSdkResolution(baseline, policy, VersionResolutionState.UpToDate, writes, string.Empty);
        }

        return NewNetSdkResolution(baseline, policy, VersionResolutionState.Updated, writes, string.Empty) with { Target = stated };
    }

    // A stated version must exist, whether or not a pin is already at it.
    private async Task EnsureStatedVersionExistsAsync(
        DependencyResolutionRequest request,
        List<BuildDiagnostic> errors,
        CancellationToken cancellationToken)
    {
        if (request.To is not { } stated || request.TargetId is not { } id)
        {
            return;
        }

        EnsureSourcesAreConfigured();
        var catalog = await packageVersions.GetVersionsAsync(id, cancellationToken).ConfigureAwait(false);
        if (!catalog.Knows(stated))
        {
            errors.Add(Error(
                DiagnosticCodes.UnknownVersion,
                $"No configured package source has {id} {stated.ToNormalizedString()}."));
        }
    }

    private void EnsureSourcesAreConfigured()
        => BuildFailedException.ThrowIf(
            packageVersions.Sources.Count == 0,
            "No package source is configured, so bv has nowhere to look a version up.");
}
