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

namespace Buildvana.Tool.Subcommands;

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

        // Perform some preliminary checks.
        // Everything from here to the draft release reads the configuration, the environment, the current
        // branch, the repository's version history, and the public API files. A build changes none of them, so
        // it all runs first: a release that cannot succeed is refused at once, before there is anything to
        // build or to roll back.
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

        // With no committer identity, the release cannot commit.
        var identity = ReleaseCommitterIdentity.Resolve(config.Git, platform, git.CommitterIdentity)?.Identity
            ?? throw new BuildFailedException(
                "Cannot determine a committer identity for release commits. "
                + "Set git.identity in the configuration file, or configure git config user.name/user.email.");
        git.CommitterIdentity = identity;
        reporter.Notice($"Using committer identity: {identity.Name} <{identity.Email}>");

        // Set fallback Git credentials if the host can provide them.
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

        // The version checks and the tag check have to see the tags the release remote has, which a shallow
        // or stale clone may lack.
        git.FetchTags(remote);
        version.RefreshLatestVersions();

        // Perform an initial versioning consistency check.
        // This is a tad more relaxed than the final check, as it takes into account that we may still increment the current version
        // (for example by updating the changelog).
        version.EnsureConsistency(false);

        // Compute the version spec change to apply, if any.
        // This implies more checks and possibly throws, so do it as early as possible.
        var versionSpecChange = version.ComputeVersionSpecChange(
            requestedChange: settings.ResolveBump(),
            checkPublicApiFiles: config.Release.CheckPublicApi);

        var stepOutputs = platform.HasStepOutputs ? platform.OpenStepOutputs() : null;

        // Release artifacts are deterministic by definition, whatever the platform.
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
            // Modify version file if required.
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

            // Update declared API files only when releasing a stable version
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

            // Update changelog according to the configured policy (none | stable | all).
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
                // An empty "Unreleased changes" section is substituted from release.emptyChangelog when configured;
                // otherwise the release fails.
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

                // Update the changelog and commit the change before building.
                // This ensures that the Git height is up to date when computing a version for the build artifacts.
                changelog.PrepareForRelease(emptyChangelogSubstitute);
                release.UpdateRepository(ChangelogService.FileName);
                changelogUpdated = true;
            }

            // Create the release commit now, if none of the steps above had anything to commit.
            // The Git height, hence the version, must be final before anything is built: a release commit
            // created later would bump the height after the fact, tagging and publishing a version one
            // patch above the one the artifacts were built with. This call is also what makes the later
            // AddPostReleaseCommit legal, as that method requires the release commit to exist already.
            release.EnsureReleaseCommit();

            // At this point we know what the actual published version will be.
            // Time for a final consistency check.
            version.EnsureConsistency(true);

            // Ensure that the release tag doesn't already exist, here or on the release remote, whose tags
            // were fetched above.
            BuildFailedException.ThrowIf(git.TagExists(version.CurrentStr), $"Tag '{version.CurrentStr}' already exists in repository.");

            // The version is now final: everything that could still move it (the version spec change, the
            // changelog update, the release commit) has happened, the tag check above is the last thing that
            // can refuse this particular version, and the artifacts are built from here on. This is the one
            // place where stating the version is a record of a decision rather than a guess.
            var releasedVersion = version.CurrentStr;
            reporter.Notice($"Releasing version {releasedVersion}.");

            // Build, test, and pack the tree of the release commit, in the one pipeline run of the release.
            // The run comes after the commit, so that the artifacts carry the version that is tagged and
            // published. A run before the commit would test a tree that differs from this one only by the
            // version file, the declared API files, and the changelog, at the cost of a second build. A
            // failure here rolls back the release commit and the draft release, like any later failure.
            await pipeline.RunThroughAsync(BuildStep.Pack, configuration, cancellationToken).ConfigureAwait(false);

            if (changelogUpdated)
            {
                // Finalize the new section of the changelog with the version actually released: its title
                // names that version, and its file links are pinned to that version's tag.
                changelog.FinalizeNewSection();
                release.UpdateRepository(ChangelogService.FileName);
            }
            else
            {
                reporter.Notice("Changelog new section finalization skipped: changelog has not been updated.");
            }

            // Discover the packages produced by the pack step; the args of both hooks and the self-reference
            // update consume the map.
            var producedPackages = ArtifactsHelper.DiscoverProducedPackages(artifactsPath, version.CurrentStr, reporter);
            var dogfooding = config.Release.Dogfood;

            // Run the repo-owned post-pack hook, if present. The files it changes join the release commit,
            // which the release tag names, so that files derived from the released code describe it.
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
                // The amended commit yields the version again. The artifacts carry the version computed before
                // the build, so a hook that moves it, by changing VERSION for one, fails the release.
                release.UpdateRepository([.. postPackHookUpdates]);
                if (!string.Equals(version.CurrentStr, releasedVersion, StringComparison.Ordinal))
                {
                    throw new BuildFailedException(
                        $"The {PostPackHookArgs.Context}/{PostPackHookArgs.Event} hook moved the version from {releasedVersion} "
                        + $"to {version.CurrentStr}. The artifacts carry {releasedVersion}.");
                }
            }

            // Run the repo-owned post-release hook, if present. It runs whether or not dogfooding is
            // enabled; the files it changes are detected by snapshotting the working tree around it
            // and join the post-release commit alongside the self-reference rewrites.
            // The hook must run before the self-reference update. It is a file-based app inside the
            // repository tree, so its build resolves the Buildvana versions that the tree states, such as
            // the one of Buildvana SDK in global.json. The packages produced by this release reach a feed
            // only after publish. A hook that needs the new versions can read them from its args'
            // Release properties instead of the rewritten files.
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

            // Update in-tree references to packages produced by this release (dogfooding).
            // Must happen after pack (so the produced .nupkg files exist and the build ran against the
            // previously-published versions) and before push (so the rewrites travel with the release commit).
            // Goes into a separate commit so the tagged "Prepare release" commit reflects the actual built
            // state (which still references the previously-published versions); the post-release commit is
            // marked [skip ci] because the new packages aren't in the feed yet at push time.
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

            // Assemble the post-release commit from the self-reference rewrites and the hook's changes.
            string[] postReleaseUpdates = [.. selfReferenceUpdates.Union(postReleaseHookUpdates, StringComparer.Ordinal)];
            if (postReleaseUpdates.Length > 0)
            {
                release.AddPostReleaseCommit($"Post-release updates for {version.CurrentStr} [skip ci]", postReleaseUpdates);
            }

            // Gather build assets from Buildvana.Sdk release asset lists.
            // Must happen before the push, which has the host check the assets while nothing has left the clone.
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
                        reporter.Warning(string.Create(
                            CultureInfo.InvariantCulture,
                            $"Release asset list {path}, line #{i}: invalid line '{line}'"));
                        continue;
                    }

                    if (!File.Exists(parts[0]))
                    {
                        reporter.Warning(string.Create(
                            CultureInfo.InvariantCulture,
                            $"Release asset list {path}, line #{i}: asset not found '{parts[0]}'"));
                        continue;
                    }

                    release.AddAsset(path: parts[0], description: parts[2], mimeType: parts[1]);
                }
            }

            // Add NuGet packages as assets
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

            // Publish NuGet packages
            await dotnet.NuGetPushAllAsync(artifactsPath, cancellationToken).ConfigureAwait(false);

            // Last but not least, publish the release.
            await release.PublishAsync().ConfigureAwait(false);
        }

        activity.Complete();
        return 0;
    }

    // Never one: a transfer yields both files of every pair it modifies, so there is no singular case to report.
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
