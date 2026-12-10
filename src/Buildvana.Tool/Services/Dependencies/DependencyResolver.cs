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
/// Answers every pin of an inventory against the package sources and the .NET release index.
/// </summary>
/// <remarks>
/// <para>A run resolves every pin before it writes any file. The run then either has a target for every
/// pin, or changes nothing.</para>
/// <para>A pin may name a package, or a version, that no source has. The resolver collects one error per
/// such pin, and reports all of them together, so that one run shows every pin to fix.</para>
/// <para>The resolver asks the sources nothing about a version that <c>bv</c> does not manage, or about a
/// pin whose policy is <c>disable</c>.</para>
/// <para>A request that states a version, or asks for the latest one, overrules the policy of a pin,
/// <c>disable</c> included.</para>
/// </remarks>
internal sealed class DependencyResolver(
    IPackageVersionSource packageVersions,
    INetSdkReleaseSource netSdkReleases,
    EffectivePolicyResolver policies)
{
    /// <summary>
    /// Resolves every pin of an inventory.
    /// </summary>
    /// <param name="inventory">What the repository pins.</param>
    /// <param name="request">What the invocation asks of resolution.</param>
    /// <param name="cancellationToken">A token that, when signalled, abandons the resolution.</param>
    /// <returns>What the run made of every pin.</returns>
    /// <exception cref="BuildFailedException">A source could not be reached, no package source is
    /// configured, or the repository states pins the sources do not know. The last carries one diagnostic
    /// per pin.</exception>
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

    // The id a stated version is for must have a pin the run can write. A family id has one only in a tool
    // manifest below the home directory: bv self-update moves the family everywhere else.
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
        var hasPin = resolutions.Any(resolution => resolution.Declaration.Management == VersionManagement.Managed
            && string.Equals(resolution.Declaration.Id, id, StringComparison.OrdinalIgnoreCase));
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

    // Every pin of a scope the invocation selected is answered for, whether or not a filter names it: a hook
    // deriving state from a particular pin must see that pin in every run, if only as skipped.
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

        // A stated version is the user's own edit: it overrules the policy, a disabled one included, and it
        // is the one move that may lower a pin. It reaches a pin of an id-shaped scope only when an argument
        // names the id it is for; with no argument the version is the .NET SDK baseline's.
        if (request.TargetId is not null && request.To is { } stated)
        {
            // The note is about the version the file ends up holding: a stated prerelease is one no later
            // policy-driven run will move, and that is worth a word whichever run put it there.
            var statedNote = VersionNotes.ForVersion(stated, policy);
            return VersionComparer.VersionRelease.Equals(stated, current)
                ? NewResolution(declaration, policy, VersionResolutionState.UpToDate, statedNote)
                : NewResolution(declaration, policy, VersionResolutionState.Updated, statedNote) with { Target = stated };
        }

        // A run that asks for the latest version moves past the kind of the policy and within its prerelease
        // flag: the flag says what the repository accepts, and the kind says how far a run moves on its own.
        // The pin is reported under its own policy, which is what a reader recognizes it by.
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

        // A delisted pin is resolved like any other. Delisting often means the version is vulnerable, so
        // moving away from it is the remedy, and refusing to would be perverse.
        // The note is about the version the file holds after the run, as for a stated version: a pin that
        // leaves a delisted version or a prerelease behind leaves its note behind too.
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
            // allowPrerelease is derived from a policy, and no policy acts on a version bv does not manage.
            return NewNetSdkResolution(baseline, policy, VersionResolutionState.Unmanaged, writesAllowPrerelease: false, string.Empty);
        }

        // The report states a write of allowPrerelease from WritesAllowPrerelease, in the words of a check run
        // or of an apply run, so a run that writes it has no note of its own.
        var writes = baseline.AllowPrerelease != policy.AllowPrerelease;

        // A stated version is the user's own edit, and the baseline takes it whatever the policy says.
        if (request is { To: { } stated, TargetId: null })
        {
            return await ResolveStatedNetSdkAsync(baseline, policy, stated, current, writes, errors, cancellationToken)
                .ConfigureAwait(false);
        }

        // The latest version is asked for past the kind of the policy, as for a package pin: under lts, the
        // latest release is the latest of all, whether or not it is a long-term support one.
        var window = request.Latest ? policy with { Kind = NetSdkUpdatePolicyKind.Major } : policy;
        if (window.Kind == NetSdkUpdatePolicyKind.Disable)
        {
            // A disabled scope is skipped whole: bv states what global.json says and writes nothing at all.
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

    // The version a run states must exist, whether or not any pin is at it already: it is about to be
    // written into the repository's own files.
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
