// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.HomeDirectory;
using Buildvana.Core.Json;
using Buildvana.Tool.Services;
using Buildvana.Tool.Utilities;
using Louis.Processes;
using NuGet.Versioning;

namespace Buildvana.Tool.Infrastructure.Delegation;

/// <summary>
/// Delegates an invocation to the local bv, when the running bv is not the local bv.
/// </summary>
/// <remarks>
/// <para>The service delegates when the version of the running bv differs from the version of the local bv. The
/// local bv always runs at its own version, so a running bv at another version is not the local bv.</para>
/// <para>When the two versions are equal, the running bv runs in place only with the
/// <see cref="InstallLayout.PackageCache"/> layout. With any other layout the service delegates, so that the
/// files of the local bv run however bv was started.</para>
/// <para>The delegated run is <c>dotnet tool run bv</c>, with the arguments of the invocation, the standard
/// streams of the running bv, and its exit code. The running bv does not parse the arguments, and does not read
/// the configuration file. Both may be valid for the local bv and not for the running bv.</para>
/// <para>When <see cref="ToolResolverCacheProbe"/> does not find the local bv installed, a
/// <c>dotnet tool restore</c> runs first, and its output goes to <paramref name="output"/>. A failed restore is
/// a warning, and the delegated run starts anyway.</para>
/// <para>The global <c>ng</c> of the Angular CLI hands over to the install of a project in the same way.</para>
/// </remarks>
/// <param name="jsonHelper">The JSON helper used to read the tool manifest.</param>
/// <param name="processRunner">The process runner used for <c>dotnet tool restore</c> and the delegated run.</param>
/// <param name="resolverCacheProbe">The probe that tells whether the local bv is installed.</param>
/// <param name="ownVersion">The version of the running bv.</param>
/// <param name="output">The writer for the delegation info line, warnings, and restore output, typically
/// standard error: it is narration about how the command runs, not command output, and must not dirty a piped
/// standard output.</param>
internal sealed class DelegationService(
    IJsonHelper jsonHelper,
    IProcessRunner processRunner,
    ToolResolverCacheProbe resolverCacheProbe,
    NuGetVersion ownVersion,
    TextWriter output)
{
    /// <summary>
    /// The environment variable set on the delegated child, carrying the delegating bv's version. Its presence
    /// makes the child run in place unconditionally, so that a mis-detected layout can never delegate in a loop.
    /// </summary>
    public const string DelegatedEnvVar = "BV_DELEGATED";

    // `self-update` always runs on the running bv. The command picks the target version itself. Once the tool
    // manifest has bv at that version, the command hands the rest of the run off to it (see SelfUpdateHandoff).
    // A delegation before that would let the local bv pick the target version, and the local bv may predate
    // the options of the command. The handed-off run would also meet this decision again.
    private const string SelfUpdateCommandName = "self-update";

    /// <summary>
    /// Delegates the invocation that <paramref name="context"/> describes to the local bv, when the repository
    /// has one and the running bv does not run in place.
    /// </summary>
    /// <param name="context">The invocation to consider for delegation.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the ongoing operation.</param>
    /// <returns>The delegated invocation's exit code, to be forwarded verbatim; or <see langword="null"/> when
    /// this bv should run in place.</returns>
    /// <exception cref="BuildFailedException">The delegated process could not be started (e.g. the dotnet
    /// muxer was not found), or the home directory keeps its tool manifest under <c>.config</c>.</exception>
    public async Task<int?> TryDelegateAsync(DelegationContext context, CancellationToken cancellationToken = default)
    {
        var runInPlace = context.DelegationMarkerPresent
            || context.SkipDelegation
            || string.Equals(context.Command, SelfUpdateCommandName, StringComparison.OrdinalIgnoreCase);
        if (runInPlace)
        {
            return null;
        }

        if (!HomeDirectoryDiscovery.TryDiscover(context.StartDirectory, out var homeDirectory))
        {
            return null;
        }

        // A manifest under .config stops the run. ReadBvEntry fails on it too, but a failure inside the try below
        // becomes a warning, and the running bv runs in place. The dotnet CLI would then keep writing the bv
        // entry into a file that bv never reads.
        ToolManifest.EnsureNoLegacyManifest(homeDirectory);

        BvManifestEntry manifestEntry;
        try
        {
            manifestEntry = ToolManifest.ReadBvEntry(jsonHelper, homeDirectory);
        }
        catch (BuildFailedException e)
        {
            await output.WriteLineAsync($"Warning: delegation skipped, the tool manifest could not be read: {e.Message}").ConfigureAwait(false);
            return null;
        }

        if (manifestEntry.Version is not { } version)
        {
            // An entry that the dotnet CLI itself could not use gets a warning. A manifest with no bv entry
            // gets none, because the repository has no local bv.
            if (!manifestEntry.HasEntry)
            {
                return null;
            }

            var problem = manifestEntry.VersionText is null
                ? "has no version"
                : $"states version '{manifestEntry.VersionText}', which is not a valid version";
            await output.WriteLineAsync($"Warning: delegation skipped, the tool manifest's {ToolManifest.BvPackageId} entry {problem}.").ConfigureAwait(false);

            return null;
        }

        var versionMatches = VersionComparer.VersionRelease.Equals(version, ownVersion);
        if (versionMatches && context.InstallLayout == InstallLayout.PackageCache)
        {
            return null;
        }

        if (!versionMatches)
        {
            await output
                .WriteLineAsync($"Delegating to bv {version.ToNormalizedString()} from this repository's tool manifest.")
                .ConfigureAwait(false);
        }

        if (!resolverCacheProbe.IsInstalled(ToolManifest.BvPackageId, version))
        {
            await RestoreToolsAsync(version, homeDirectory, cancellationToken).ConfigureAwait(false);
        }

        var options = new ProcessRunOptions {
            Environment = new Dictionary<string, string?> { [DelegatedEnvVar] = ownVersion.ToNormalizedString() },
            WorkingDirectory = homeDirectory,
            InheritStandardStreams = true,
            ThrowOnNonZeroExitCode = false,
        };
        var result = await processRunner
            .RunOrFailBuildAsync(
                DotNetMuxer.Path,
                ["tool", "run", ToolManifest.BvPackageId, "--", ..context.RawArgs],
                options,
                cancellationToken)
            .ConfigureAwait(false);

        return result.ExitCode;
    }

    // Restores the tools of the tool manifest, so that `dotnet tool run` can resolve the local bv. The output of
    // the restore is streamed, so that a download does not look like a hang. A failed restore is a warning.
    // `dotnet tool restore` attempts every tool of the tool manifest. The failure may thus be about another tool,
    // while the package of bv did restore. When bv itself is missing, the delegated run fails at once, with
    // the message of the dotnet CLI.
    private async Task RestoreToolsAsync(
        NuGetVersion version,
        string homeDirectory,
        CancellationToken cancellationToken)
    {
        try
        {
            var options = new ProcessRunOptions {
                WorkingDirectory = homeDirectory,
                OutputEncoding = DotNetMuxer.OutputEncoding,
                OnStandardOutputLine = output.WriteLine,
                OnStandardErrorLine = output.WriteLine,
            };
            _ = await processRunner
                .RunOrFailBuildAsync(DotNetMuxer.Path, ["tool", "restore"], options, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (BuildFailedException)
        {
            await output
                .WriteLineAsync($"Warning: 'dotnet tool restore' failed; attempting to run bv {version.ToNormalizedString()} anyway.")
                .ConfigureAwait(false);
        }
    }
}
