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

        var pins = resolution.Sdks.Concat(resolution.Tools).Concat(resolution.Packages);
        var hasManagedPin = pins.Any(pin => pin.Pin.Management == PinManagement.Managed
            && string.Equals(pin.Pin.Id, id, StringComparison.OrdinalIgnoreCase));
        if (hasManagedPin)
        {
            return;
        }

        var message = BuildvanaFamily.Contains(id)
            ? $"{id} belongs to Buildvana's own package family, which moves in lockstep. Use bv self-update."
            : $"No pin bv manages, in the selected scopes, has the id {id}.";
        errors.Add(Error(DiagnosticCodes.NoSuchPin, message));
    }

    private static PinResolutionState StateOf(TargetSelectionOutcome outcome)
        => outcome switch {
            TargetSelectionOutcome.Update => PinResolutionState.Updated,
            TargetSelectionOutcome.UpToDate => PinResolutionState.UpToDate,
            TargetSelectionOutcome.Disabled => PinResolutionState.Disabled,
            _ => PinResolutionState.Held,
        };

    private static PinResolution NewResolution(DependencyPin pin, PackageUpdatePolicy policy, PinResolutionState state, string note)
        => new() {
            Pin = pin,
            Policy = policy,
            State = state,
            Note = note,
        };

    private static NetSdkResolution NewNetSdkResolution(
        NetSdkPin pin,
        NetSdkUpdatePolicy policy,
        PinResolutionState state,
        bool writesAllowPrerelease,
        string note)
        => new() {
            Pin = pin,
            Policy = policy,
            State = state,
            WritesAllowPrerelease = writesAllowPrerelease,
            Note = note,
        };

    // Every pin of a scope the invocation selected is answered for, whether or not a filter names it: a hook
    // deriving state from a particular pin must see that pin in every run, if only as skipped.
    private async Task<IReadOnlyList<PinResolution>> ResolveAllAsync(
        IReadOnlyList<DependencyPin> pins,
        DependencyResolutionRequest request,
        List<BuildDiagnostic> errors,
        CancellationToken cancellationToken)
    {
        var resolutions = new List<PinResolution>(pins.Count);
        foreach (var pin in pins)
        {
            resolutions.Add(request.Names(pin.Id)
                ? await ResolvePinAsync(pin, request, errors, cancellationToken).ConfigureAwait(false)
                : NewResolution(pin, policies.Resolve(pin), PinResolutionState.Skipped, string.Empty));
        }

        return resolutions;
    }

    private async Task<PinResolution> ResolvePinAsync(
        DependencyPin pin,
        DependencyResolutionRequest request,
        List<BuildDiagnostic> errors,
        CancellationToken cancellationToken)
    {
        var policy = policies.Resolve(pin);
        if (pin.Management != PinManagement.Managed || pin.Version is not { } current)
        {
            return NewResolution(pin, policy, PinResolutionState.Unmanaged, PinNotes.For(pin, policy));
        }

        // A stated version is the user's own edit: it overrules the policy, a disabled one included, and it
        // is the one move that may lower a pin. It reaches a pin of an id-shaped scope only when an argument
        // names the id it is for; with no argument the version is the .NET SDK baseline's.
        if (request.TargetId is not null && request.To is { } stated)
        {
            // The note is about the version the file ends up holding: a stated prerelease is one no later
            // policy-driven run will move, and that is worth a word whichever run put it there.
            var statedNote = PinNotes.ForVersion(stated, policy);
            return VersionComparer.VersionRelease.Equals(stated, current)
                ? NewResolution(pin, policy, PinResolutionState.UpToDate, statedNote)
                : NewResolution(pin, policy, PinResolutionState.Updated, statedNote) with { Target = stated };
        }

        // A run that asks for the latest version moves past the kind of the policy and within its prerelease
        // flag: the flag says what the repository accepts, and the kind says how far a run moves on its own.
        // The pin is reported under its own policy, which is what a reader recognizes it by.
        var window = request.Latest ? policy with { Kind = PackageUpdatePolicyKind.Major } : policy;
        if (window.Kind == PackageUpdatePolicyKind.Disable)
        {
            return NewResolution(pin, policy, PinResolutionState.Disabled, PinNotes.For(pin, policy));
        }

        EnsureSourcesAreConfigured();
        var catalog = await packageVersions.GetVersionsAsync(pin.Id, cancellationToken).ConfigureAwait(false);
        if (catalog.Listed.Count == 0 && catalog.Unlisted.Count == 0)
        {
            errors.Add(Error(DiagnosticCodes.UnknownPackage, $"No configured package source knows {pin.Id}.", pin.DeclaringFile));
            return NewResolution(pin, policy, PinResolutionState.Skipped, string.Empty);
        }

        if (!catalog.Knows(current))
        {
            errors.Add(Error(
                DiagnosticCodes.UnknownVersion,
                $"No configured package source has {pin.Id} {pin.VersionText}.",
                pin.DeclaringFile));
            return NewResolution(pin, policy, PinResolutionState.Skipped, string.Empty);
        }

        // A delisted pin is resolved like any other. Delisting often means the version is vulnerable, so
        // moving away from it is the remedy, and refusing to would be perverse.
        // The note is about the version the file holds after the run, as for a stated version: a pin that
        // leaves a delisted version or a prerelease behind leaves its note behind too.
        var selection = UpdatePolicyEngine.Select(current, catalog.Listed, window);
        var state = StateOf(selection.Outcome);
        return new PinResolution {
            Pin = pin,
            Policy = policy,
            State = state,
            Target = selection.Target,
            LatestStable = selection.LatestStable,
            LatestPreview = selection.LatestPreview,
            Note = state == PinResolutionState.Updated ? PinNotes.ForVersion(selection.Target, policy)
                : catalog.IsListed(current) ? PinNotes.For(pin, policy)
                : PinNotes.Delisted,
        };
    }

    private async Task<NetSdkResolution> ResolveNetSdkAsync(
        NetSdkPin pin,
        DependencyResolutionRequest request,
        List<BuildDiagnostic> errors,
        CancellationToken cancellationToken)
    {
        var policy = policies.ResolveNetSdk();
        if (pin.Management != PinManagement.Managed || pin.Version is not { } current)
        {
            // allowPrerelease is derived from a policy, and no policy acts on a version bv does not manage.
            return NewNetSdkResolution(pin, policy, PinResolutionState.Unmanaged, writesAllowPrerelease: false, string.Empty);
        }

        // The report states a write of allowPrerelease from WritesAllowPrerelease, in the words of a check run
        // or of an apply run, so a run that writes it has no note of its own.
        var writes = pin.AllowPrerelease != policy.AllowPrerelease;

        // A stated version is the user's own edit, and the baseline takes it whatever the policy says.
        if (request is { To: { } stated, TargetId: null })
        {
            return await ResolveStatedNetSdkAsync(pin, policy, stated, current, writes, errors, cancellationToken)
                .ConfigureAwait(false);
        }

        // The latest version is asked for past the kind of the policy, as for a package pin: under lts, the
        // latest release is the latest of all, whether or not it is a long-term support one.
        var window = request.Latest ? policy with { Kind = NetSdkUpdatePolicyKind.Major } : policy;
        if (window.Kind == NetSdkUpdatePolicyKind.Disable)
        {
            // A disabled scope is skipped whole: bv states what global.json says and writes nothing at all.
            var mismatch = PinNotes.ForNetSdk(pin, policy);
            return NewNetSdkResolution(pin, policy, PinResolutionState.Disabled, writesAllowPrerelease: false, mismatch);
        }

        var releases = await netSdkReleases.GetReleasesAsync(current, cancellationToken).ConfigureAwait(false);
        if (!releases.Any(release => VersionComparer.VersionRelease.Equals(release.Version, current)))
        {
            errors.Add(Error(
                DiagnosticCodes.UnknownNetSdkVersion,
                $"The .NET release index has no .NET SDK {pin.VersionText}.",
                GlobalJsonPinReader.RelativePath));
            return NewNetSdkResolution(pin, policy, PinResolutionState.Skipped, writes, string.Empty);
        }

        var selection = UpdatePolicyEngine.Select(current, releases, window);
        return new NetSdkResolution {
            Pin = pin,
            Policy = policy,
            State = StateOf(selection.Outcome),
            WritesAllowPrerelease = writes,
            Target = selection.Target,
            LatestStable = selection.LatestStable,
            LatestPreview = selection.LatestPreview,
        };
    }

    private async Task<NetSdkResolution> ResolveStatedNetSdkAsync(
        NetSdkPin pin,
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
                GlobalJsonPinReader.RelativePath));
            return NewNetSdkResolution(pin, policy, PinResolutionState.Skipped, writes, string.Empty);
        }

        if (VersionComparer.VersionRelease.Equals(stated, current))
        {
            return NewNetSdkResolution(pin, policy, PinResolutionState.UpToDate, writes, string.Empty);
        }

        return NewNetSdkResolution(pin, policy, PinResolutionState.Updated, writes, string.Empty) with { Target = stated };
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
