// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.IO;
using Buildvana.Tool.Services.Git;
using Buildvana.Tool.Services.Release;
using Buildvana.Tool.Services.Versioning;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Hosts.GitHub;

/// <summary>
/// Publishes a release on a <see cref="GitHubHost"/>. This class cannot be inherited.
/// </summary>
internal sealed class GitHubReleasePublisher : ReleasePublisher
{
    private readonly GitHubHost _host;
    private readonly IReporter _reporter;
    private readonly VersionService _version;
    private readonly IGitService _git;

    private (GitHubRelease Release, string Tag)? _release;
    private bool _staged;
    private bool _published;

    /// <summary>
    /// Initializes a new instance of the <see cref="GitHubReleasePublisher"/> class.
    /// </summary>
    /// <param name="host">The host to publish on.</param>
    /// <param name="reporter">The reporter to report to.</param>
    /// <param name="version">The version service.</param>
    /// <param name="git">The Git service.</param>
    public GitHubReleasePublisher(GitHubHost host, IReporter reporter, VersionService version, IGitService git)
    {
        Guard.IsNotNull(host);
        Guard.IsNotNull(reporter);
        Guard.IsNotNull(version);
        Guard.IsNotNull(git);
        _host = host;
        _reporter = reporter;
        _version = version;
        _git = git;
    }

    /// <inheritdoc/>
    /// <exception cref="BuildFailedException">Two assets have the same file name.</exception>
    /// <remarks>
    /// <para>GitHub names an asset after its file, and refuses two assets of a release with the same name.</para>
    /// </remarks>
    public override void EnsureAssetsAccepted(IReadOnlyList<ReleaseAsset> assets)
    {
        Guard.IsNotNull(assets);
        var problems = Duplicates(assets.Select(static x => Path.GetFileName(x.Path)))
            .Select(static x => $"More than one asset has the file name '{x}'.")
            .ToList();

        BuildFailedException.ThrowIf(
            problems.Count > 0,
            "GitHub refuses the release assets:" + string.Concat(problems.Select(static x => "\n- " + x)));
    }

    /// <inheritdoc/>
    /// <exception cref="BuildFailedException">The token cannot reach the repository.</exception>
    public override async Task EnsureAccessAsync()
    {
        _reporter.Info($"Checking access to {_host.Owner}/{_host.Repository}...");

        // The permissions in the answer cannot tell whether the token can push: GitHub reports every one of them
        // as false for the GITHUB_TOKEN of a workflow, whatever the permissions of the job.
        _ = await _host.Client.GetRepositoryAsync(_host.Owner, _host.Repository).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <para>The method creates a draft release on <paramref name="tag"/>, and uploads the assets to it.</para>
    /// <para>The description of the draft holds a link to <c>CHANGELOG.md</c>, then the release notes that GitHub
    /// generates for <paramref name="tag"/>.</para>
    /// </remarks>
    public override async Task StageAsync(string tag, string sha, IReadOnlyList<ReleaseAsset> assets)
    {
        Guard.IsNotNullOrEmpty(tag);
        Guard.IsNotNullOrEmpty(sha);
        Guard.IsNotNull(assets);

        _reporter.Info($"Generating release notes for {tag}...");
        var notesRequest = new GitHubReleaseNotesRequest { TagName = tag, TargetCommitish = sha };
        var notes = await _host.Client.GenerateReleaseNotesAsync(_host.Owner, _host.Repository, notesRequest).ConfigureAwait(false);
        var changelogUrl = _host.GetFileUrl("CHANGELOG.md", GitRef.Branch(_git.CurrentBranch));

        _reporter.Info($"Creating a draft release on tag {tag}...");
        var newRelease = new GitHubNewRelease {
            TagName = tag,
            Name = tag,
            TargetCommitish = sha,
            Body = $"We also have a [human-curated changelog]({changelogUrl}).\n\n---\n\n{notes.Body}",
            Prerelease = _version.IsPrerelease,
            Draft = true,
        };

        var release = await _host.Client.CreateReleaseAsync(_host.Owner, _host.Repository, newRelease).ConfigureAwait(false);
        _release = (release, tag);
        var assetCount = assets.Count;
        if (assetCount == 0)
        {
            _reporter.Info("Asset upload skipped: no release assets defined.");
        }

        for (var i = 0; i < assetCount; i++)
        {
            var asset = assets[i];
            _reporter.Info(string.Create(
                CultureInfo.InvariantCulture,
                $"Uploading asset {i + 1} of {assetCount}: {Path.GetFileName(asset.Path)} ({asset.Description})..."));
            await UploadAssetAsync(release, asset).ConfigureAwait(false);
        }

        _staged = true;
    }

    /// <inheritdoc/>
    public override async Task PublishAsync()
    {
        var (release, tag) = _staged && _release is { } staged
            ? staged
            : ThrowHelper.ThrowInvalidOperationException<(GitHubRelease, string)>(
                "Internal error: cannot publish a release before staging it.");

        _reporter.Info($"Publishing the draft release as {tag}...");
        var update = new GitHubReleaseUpdate { Draft = false };
        await _host.Client.UpdateReleaseAsync(_host.Owner, _host.Repository, release.Id, update).ConfigureAwait(false);
        _published = true;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <para>A release that no longer exists is no failure, because there is nothing left to undo.</para>
    /// </remarks>
    public override async Task UndoAsync()
    {
        if (_release is not (var release, var tag))
        {
            return;
        }

        _reporter.Info("Deleting the previously created release...");
        var deleted = await _host.Client.DeleteReleaseAsync(_host.Owner, _host.Repository, release.Id).ConfigureAwait(false);
        if (deleted)
        {
            _reporter.Notice(_published ? $"Deleted release {tag}." : $"Deleted the draft release on tag {tag}.");
        }
        else
        {
            _reporter.Info(_published ? $"Release {tag} not found." : $"Draft release on tag {tag} not found.");
        }

        _release = null;
    }

    private async Task UploadAssetAsync(GitHubRelease release, ReleaseAsset asset)
    {
        _reporter.Detail($"Uploading asset {asset.Path}...");
        var contents = UserFile.OpenRead(asset.Path);
        await using (contents.ConfigureAwait(false))
        {
            await _host.Client.UploadReleaseAssetAsync(
                release,
                Path.GetFileName(asset.Path),
                asset.MimeType,
                string.IsNullOrEmpty(asset.Description) ? null : asset.Description,
                contents).ConfigureAwait(false);
        }
    }
}
