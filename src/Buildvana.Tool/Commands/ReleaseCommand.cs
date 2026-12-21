// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.HomeDirectory;
using Buildvana.Core.IO;
using Buildvana.Core.Versioning;
using Buildvana.Runtime;
using Buildvana.Tool.Build;
using Buildvana.Tool.Infrastructure;
using Buildvana.Tool.Infrastructure.Execution;
using Buildvana.Tool.Services;
using Buildvana.Tool.Services.DeclaredApiFiles;
using Buildvana.Tool.Services.Git;
using Buildvana.Tool.Services.Hooks;
using Buildvana.Tool.Services.Hosts;
using Buildvana.Tool.Services.Platforms;
using Buildvana.Tool.Services.Release;
using Buildvana.Tool.Services.Versioning;
using Buildvana.Tool.Utilities;
using Microsoft.Extensions.DependencyInjection;

namespace Buildvana.Tool.Commands;

[ImplementsCommand("release", settingsType: typeof(ReleaseSettings), usesSdk: true)]
[Description("Publish a new public release.")]
internal sealed class ReleaseCommand(
    IServiceProvider services,
    ReleaseSettings settings,
    BuildPipeline pipeline) : IBvCommand
{
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
    {
        var reporter = services.GetRequiredService<IReporter>();
        using var activity = reporter.BeginActivity("Release");

        var config = services.GetRequiredService<BuildvanaConfig>();
        var configuration = config.Release.Configuration;
        var artifactsPath = Path.Combine(CommonPaths.AllArtifacts, configuration);

        var home = services.GetRequiredService<IHomeDirectoryProvider>();
        var versioningSettings = services.GetRequiredService<VersioningSettings>();
        var platform = services.GetRequiredService<CIPlatform>();
        var git = services.GetRequiredService<IGitService>();

        // The checks up to ServerRelease.BeginAsync refuse a release that cannot succeed.
        // A check that fails there leaves nothing to roll back, because the release has not begun.
        reporter.Info($"Running on {platform.Name}.");
        _ = GitHost.ParseRepositoryUrl(config.Repository);
        var remote = services.GetRequiredService<ReleaseRemoteResolver>().Resolve();
        var host = services.GetRequiredService<GitHost>();
        if (host.Kind is null)
        {
            const string unknownHostRemedy = "Set repository.host, or set release.allowUnknownHost to release without a release page.";
            BuildFailedException.ThrowIfNot(
                config.Release.AllowUnknownHost,
                $"bv does not know the Git host of repository.url '{config.Repository.Url}'. {unknownHostRemedy}");
            reporter.Warning($"Releasing on an {host.Name}: bv tags and pushes, and creates no release page.");
        }
        else
        {
            reporter.Info($"The Git host is {host.Name} ({host.HostName}).");
        }

        BuildFailedException.ThrowIf(string.IsNullOrEmpty(git.CurrentBranch), "A release can only be created from a branch.");
        var version = services.GetRequiredService<VersionService>();
        BuildFailedException.ThrowIfNot(version.IsPublicRelease, "Cannot create a release from the current branch.");
        var dotnet = services.GetRequiredService<DotNetService>();
        var changelog = services.GetRequiredService<ChangelogService>();
        var declaredApiFiles = services.GetRequiredService<DeclaredApiFilesService>();
        var selfReferenceUpdater = services.GetRequiredService<SelfReferenceUpdater>();
        var hookRunner = services.GetRequiredService<HookRunner>();
        var postPackHookArgsFactory = services.GetRequiredService<PostPackHookArgsFactory>();
        var postReleaseHookArgsFactory = services.GetRequiredService<PostReleaseHookArgsFactory>();

        var identity = ReleaseCommitterIdentity.Resolve(config.Git, platform, git.CommitterIdentity)?.Identity
            ?? BuildFailedException.ThrowNew<GitIdentity>(
                "Cannot determine a committer identity for release commits. "
                + "Set git.identity in buildvana.jsonc, or configure git config user.name/user.email.");
        git.CommitterIdentity = identity;
        reporter.Notice($"Using committer identity: {identity.Name} <{identity.Email}>");

        var pushUsername = host.PushUsername;
        var pushPassword = host.GetToken();
        if (pushUsername is not null && pushPassword is not null)
        {
            reporter.Info($"Fallback Git credentials provided by {host.Name} (protocol username: '{pushUsername}').");
            git.RemoteCredentialsFallback = new(pushUsername, pushPassword);
        }
        else
        {
            reporter.Warning(
                $"No Git credentials provided by {host.Name}. "
                + "Fetch and push operations may fail if the repository is not already authenticated.");
        }

        // The version checks and the tag check read the tags of the release remote.
        // A shallow or stale clone may lack some of them.
        git.FetchTags(remote);
        version.RefreshLatestVersions();

        // The release commit has yet to raise the Git height, and with it the version.
        // This check therefore accepts a version equal to the latest one.
        version.EnsureConsistency(false);

        var versionSpecChange = version.ComputeVersionSpecChange(
            requestedChange: settings.ResolveBump(),
            checkPublicApiFiles: config.Release.CheckPublicApi);

        var stepOutputs = platform.HasStepOutputs ? platform.OpenStepOutputs() : null;

        // ContinuousIntegrationBuild is false by default on the Local platform.
        // A release builds deterministic artifacts on every platform.
        dotnet.ContinuousIntegrationBuild = true;

        var release = await ServerRelease.BeginAsync(
            reporter,
            git,
            version,
            host.CreateReleasePublisher(),
            remote,
            stepOutputs).ConfigureAwait(false);
        await using (release.ConfigureAwait(false))
        {
            if (versionSpecChange != VersionSpecChange.None)
            {
                var versionFile = VersionFile.Load(home);
                var previousVersionSpec = versionFile.Spec;
                if (versionFile.ApplyChange(versionSpecChange))
                {
                    reporter.Notice($"Version spec changed from {previousVersionSpec} to {versionFile.Spec}.");
                    versionFile.Save(versioningSettings.PrereleaseTag);
                    release.UpdateRepository(versionFile.Path);
                }
                else
                {
                    reporter.Notice("Version spec not changed.");
                }
            }

            if (version.IsPrerelease)
            {
                reporter.Notice("Declared API update skipped: not needed on prerelease.");
            }
            else
            {
                var modifiedPublic = declaredApiFiles.TransferAllPublicApisToShipped().ToArray();
                reporter.Notice(DescribeModifiedApiFiles(modifiedPublic.Length, "public"));
                var modifiedInternal = declaredApiFiles.TransferAllInternalApisToShipped().ToArray();
                reporter.Notice(DescribeModifiedApiFiles(modifiedInternal.Length, "internal"));
                string[] modified = [.. modifiedPublic, .. modifiedInternal];
                if (modified.Length > 0)
                {
                    release.UpdateRepository(modified);
                }
            }

            var changelogUpdated = false;
            var changelogUpdates = config.Release.ChangelogUpdates;
            var shouldUpdateChangelog = changelogUpdates != ChangelogUpdates.None
                && (changelogUpdates == ChangelogUpdates.All || !version.IsPrerelease);
            if (!changelog.Exists)
            {
                reporter.Notice($"Changelog update skipped: {ChangelogService.FileName} not found.");
            }
            else if (!shouldUpdateChangelog)
            {
                var reason = changelogUpdates == ChangelogUpdates.None
                    ? "changelog updates are disabled (release.changelogUpdates is 'none')."
                    : "not needed on prerelease.";
                reporter.Notice($"Changelog update skipped: {reason}");
            }
            else
            {
                string? emptyChangelogSubstitute = null;
                if (changelog.HasUnreleasedChanges())
                {
                    reporter.Info("Changelog check successful: the \"Unreleased changes\" section is not empty.");
                }
                else
                {
                    const string failureMessage = "Changelog check failed: the \"Unreleased changes\" section is empty "
                        + "or only contains sub-section headings, and no substitute text is configured (release.emptyChangelog).";

                    emptyChangelogSubstitute = config.Release.EmptyChangelog;
                    BuildFailedException.ThrowIf(emptyChangelogSubstitute is null, failureMessage);

                    reporter.Notice(
                        "Changelog \"Unreleased changes\" section is empty; substituting the configured release.emptyChangelog text.");
                }

                changelog.PrepareForRelease(emptyChangelogSubstitute);
                release.UpdateRepository(ChangelogService.FileName);
                changelogUpdated = true;
            }

            // The steps above may have left nothing to commit, and then no release commit exists yet.
            // The release commit raises the Git height, and with it the version, so it must exist before the build.
            // A release commit made after the build would publish a version one patch above the version of the artifacts.
            release.EnsureReleaseCommit();

            version.EnsureConsistency(true);

            // The local tags include the tags of the release remote, fetched above.
            BuildFailedException.ThrowIf(git.TagExists(version.CurrentStr), $"Tag '{version.CurrentStr}' already exists in repository.");

            // version.CurrentStr is computed again whenever the release commit changes.
            // releasedVersion keeps the version of the artifacts built below.
            var releasedVersion = version.CurrentStr;
            reporter.Notice($"Releasing version {releasedVersion}.");

            await pipeline.RunThroughAsync(BuildStep.Pack, configuration, cancellationToken: cancellationToken).ConfigureAwait(false);

            if (changelogUpdated)
            {
                changelog.FinalizeNewSection();
                release.UpdateRepository(ChangelogService.FileName);
            }
            else
            {
                reporter.Notice("Changelog new section finalization skipped: changelog has not been updated.");
            }

            var producedPackages = ArtifactsHelper.DiscoverProducedPackages(artifactsPath, version.CurrentStr, reporter);
            var dogfooding = config.Release.Dogfood;

            // The files changed by the release/post-pack hook join the release commit, which the release tag names.
            // A file derived from the released code then belongs to the tagged tree.
            var (postPackHookOutcome, postPackHookUpdates) = await git.TrackChangesAsync(
                () => hookRunner.RunHookAsync(
                    token => postPackHookArgsFactory.CreateAsync(
                        artifactsPath: artifactsPath,
                        simpleVersion: version.CurrentSimpleStr,
                        semVer: version.CurrentStr,
                        latest: version.Latest,
                        isPrerelease: version.IsPrerelease,
                        isPublicRelease: version.IsPublicRelease,
                        producedPackages: producedPackages,
                        cancellationToken: token),
                    cancellationToken: cancellationToken)).ConfigureAwait(false);
            if (postPackHookOutcome != HookOutcome.NoHook)
            {
                reporter.Notice(DescribeHookUpdates(PostPackHookArgs.Event, postPackHookUpdates.Count));
            }

            if (postPackHookUpdates.Count > 0)
            {
                // UpdateRepository computes the version again from the amended release commit.
                // A hook can move the version, for example with a change to the VERSION file.
                release.UpdateRepository([.. postPackHookUpdates]);
                if (!string.Equals(version.CurrentStr, releasedVersion, StringComparison.Ordinal))
                {
                    BuildFailedException.ThrowNew(
                        $"The {PostPackHookArgs.Context}/{PostPackHookArgs.Event} hook moved the version from {releasedVersion} "
                        + $"to {version.CurrentStr}. The artifacts carry {releasedVersion}.");
                }
            }

            // The release/post-release hook runs before the self-reference update.
            // The hook is a file-based app under the home directory, so its build reads the Buildvana versions stated
            // there, such as the version of Buildvana SDK in global.json.
            // After the self-reference update, those versions name packages of this release, which no feed has yet.
            // A hook reads the new versions from its args instead.
            var (postReleaseHookOutcome, postReleaseHookUpdates) = await git.TrackChangesAsync(
                () => hookRunner.RunHookAsync(
                    token => postReleaseHookArgsFactory.CreateAsync(
                        artifactsPath: artifactsPath,
                        simpleVersion: version.CurrentSimpleStr,
                        semVer: version.CurrentStr,
                        latest: version.Latest,
                        isPrerelease: version.IsPrerelease,
                        isPublicRelease: version.IsPublicRelease,
                        producedPackages: producedPackages,
                        dogfooding: dogfooding,
                        cancellationToken: token),
                    cancellationToken: cancellationToken)).ConfigureAwait(false);
            if (postReleaseHookOutcome != HookOutcome.NoHook)
            {
                reporter.Notice(DescribeHookUpdates(PostReleaseHookArgs.Event, postReleaseHookUpdates.Count));
            }

            // The self-reference rewrites go into the post-release commit, and not into the release commit.
            // The release tag then names the tree that was built.
            IReadOnlyList<string> selfReferenceUpdates = [];
            if (dogfooding)
            {
                selfReferenceUpdates = selfReferenceUpdater.UpdateReferences(producedPackages);
                switch (selfReferenceUpdates.Count)
                {
                    case 0:
                        reporter.Notice("No self-referenced files were modified.");
                        break;
                    case 1:
                        reporter.Notice("1 self-referenced file was modified.");
                        break;
                    default:
                        reporter.Notice(string.Create(
                            CultureInfo.InvariantCulture,
                            $"{selfReferenceUpdates.Count} self-referenced files were modified."));
                        break;
                }
            }
            else
            {
                reporter.Notice("Self-reference update skipped: option 'dogfood' is false.");
            }

            // The post-release commit reaches the release remote before the packages of this release reach a feed.
            // A CI build of the self-reference rewrites would fail at restore, so the message carries [skip ci].
            string[] postReleaseUpdates = [.. selfReferenceUpdates.Union(postReleaseHookUpdates, StringComparer.Ordinal)];
            if (postReleaseUpdates.Length > 0)
            {
                release.AddPostReleaseCommit($"Post-release updates for {version.CurrentStr} [skip ci]", postReleaseUpdates);
            }

            // Buildvana SDK writes a release asset list for each project with release assets.
            // PushUpdates checks every asset, so every asset is added before it.
            reporter.Info("Reading release asset lists...");
            foreach (var path in UserDirectory.EnumerateFiles(artifactsPath, "*.assets.txt"))
            {
                reporter.Detail($"Reading release asset list {path}...");
                var i = 0;
                foreach (var line in await UserFile.ReadAllLinesAsync(path, cancellationToken).ConfigureAwait(false))
                {
                    i++;
                    var parts = line.Split('\t');
                    if (parts.Length != 3)
                    {
                        BuildFailedException.ThrowNew(
                            ExitCodes.BuildvanaSdkFailed,
                            string.Create(
                                CultureInfo.InvariantCulture,
                                $"Release asset list {path}, line {i}: invalid line '{line}'."));
                    }

                    if (!File.Exists(parts[0]))
                    {
                        BuildFailedException.ThrowNew(
                            ExitCodes.BuildvanaSdkFailed,
                            string.Create(
                                CultureInfo.InvariantCulture,
                                $"Release asset list {path}, line {i}: asset '{parts[0]}' not found."));
                    }

                    release.AddAsset(path: parts[0], description: parts[2], mimeType: parts[1]);
                }
            }

            foreach (var path in UserDirectory.EnumerateFiles(artifactsPath, "*.nupkg"))
            {
                release.AddAsset(path);
                var snupkgPath = Path.ChangeExtension(path, ".snupkg");
                if (File.Exists(snupkgPath))
                {
                    release.AddAsset(snupkgPath);
                }
            }

            release.PushUpdates();

            // The host side of the release is staged before the NuGet push, so that a host that refuses it fails
            // the release while the packages are still off the feed.
            await release.StageAsync().ConfigureAwait(false);

            await dotnet.NuGetPushAllAsync(artifactsPath, cancellationToken).ConfigureAwait(false);

            await release.PublishAsync().ConfigureAwait(false);
        }

        activity.Complete();
        return ExitCodes.Success;
    }

    // The count is never 1, because a transfer modifies both files of a pair.
    private static string DescribeModifiedApiFiles(int count, string kind) => count switch {
        0 => $"No {kind} API files were modified.",
        _ => string.Create(CultureInfo.InvariantCulture, $"{count} {kind} API files were modified."),
    };

    private static string DescribeHookUpdates(string hookEvent, int count) => count switch {
        0 => $"The {hookEvent} hook modified no files.",
        1 => $"The {hookEvent} hook modified 1 file.",
        _ => string.Create(CultureInfo.InvariantCulture, $"The {hookEvent} hook modified {count} files."),
    };
}
