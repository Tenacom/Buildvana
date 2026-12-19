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

namespace Buildvana.Tool.Services.Hosts.Forgejo;

/// <summary>
/// Publishes a release on a <see cref="ForgejoHost"/>. This class cannot be inherited.
/// </summary>
/// <remarks>
/// <para>When Forgejo processes the push of a tag, it publishes the draft release with the same tag name.</para>
/// <para>Forgejo processes a push asynchronously. A draft created after the push of the release tag can therefore
/// still become public.</para>
/// </remarks>
internal sealed class ForgejoReleasePublisher : ReleasePublisher
{
    private readonly ForgejoHost _host;
    private readonly IReporter _reporter;
    private readonly VersionService _version;
    private readonly IGitService _git;

    private (string Tag, string Sha, ReleaseAsset[] Assets)? _stage;
    private (long Id, string Tag)? _release;
    private bool _published;

    /// <summary>
    /// Initializes a new instance of the <see cref="ForgejoReleasePublisher"/> class.
    /// </summary>
    /// <param name="host">The host to publish on.</param>
    /// <param name="reporter">The reporter to report to.</param>
    /// <param name="version">The version service.</param>
    /// <param name="git">The Git service.</param>
    public ForgejoReleasePublisher(ForgejoHost host, IReporter reporter, VersionService version, IGitService git)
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
    /// <para>Forgejo accepts two attachments of a release with the same name, but the download URL of an
    /// attachment names it by its file name, and then leads to one of them only.</para>
    /// </remarks>
    public override void EnsureAssetsAccepted(IReadOnlyList<ReleaseAsset> assets)
    {
        Guard.IsNotNull(assets);
        var problems = Duplicates(assets.Select(static x => Path.GetFileName(x.Path)))
            .Select(static x => $"More than one asset has the file name '{x}'.")
            .ToList();

        BuildFailedException.ThrowIf(
            problems.Count > 0,
            "The release assets cannot go to a Forgejo release:" + string.Concat(problems.Select(static x => "\n- " + x)));
    }

    /// <inheritdoc/>
    /// <exception cref="BuildFailedException">
    /// <para>The token cannot reach the repository.</para>
    /// <para>- or -</para>
    /// <para>The releases of the repository are disabled.</para>
    /// <para>- or -</para>
    /// <para>The token cannot push to the repository.</para>
    /// </exception>
    /// <remarks>
    /// <para>Forgejo does not state whether the token can write releases. A token without that access passes the
    /// check, and fails <see cref="PublishAsync"/>.</para>
    /// </remarks>
    public override async Task EnsureAccessAsync()
    {
        var repositoryPath = $"{_host.Owner}/{_host.Repository}";
        _reporter.Info($"Checking access to {repositoryPath}...");
        var repository = await _host.Client.GetRepositoryAsync(_host.Owner, _host.Repository).ConfigureAwait(false);
        BuildFailedException.ThrowIfNot(
            repository.HasReleases,
            $"The releases of {repositoryPath} are disabled: enable them in the settings of the repository.");
        BuildFailedException.ThrowIfNot(
            repository.Permissions.Push,
            $"The Forgejo token cannot push to {repositoryPath}. A release needs write access to the code of the repository.");
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <para>The method creates nothing on the host, because Forgejo could publish a draft before
    /// <see cref="PublishAsync"/>. A token or an asset that Forgejo refuses therefore fails <see cref="PublishAsync"/>.</para>
    /// </remarks>
    public override Task StageAsync(string tag, string sha, IReadOnlyList<ReleaseAsset> assets)
    {
        Guard.IsNotNullOrEmpty(tag);
        Guard.IsNotNullOrEmpty(sha);
        Guard.IsNotNull(assets);
        _stage = (tag, sha, [.. assets]);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <para>The method creates a draft release on the release tag, uploads the assets to it, and publishes it.</para>
    /// <para>Forgejo can publish the draft before the method uploads every asset. The release is complete when the
    /// method returns.</para>
    /// </remarks>
    public override async Task PublishAsync()
    {
        var (tag, sha, assets) = _stage ?? ThrowHelper.ThrowInvalidOperationException<(string, string, ReleaseAsset[])>(
            "Internal error: cannot publish a release before staging it.");

        _reporter.Info($"Creating a draft release on tag {tag}...");
        var newRelease = new ForgejoNewRelease {
            TagName = tag,
            TargetCommitish = sha,
            Name = tag,
            Prerelease = _version.IsPrerelease,
            Draft = true,
        };

        var release = await _host.Client.CreateReleaseAsync(_host.Owner, _host.Repository, newRelease).ConfigureAwait(false);
        _release = (release.Id, tag);
        var assetCount = assets.Length;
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

        var changelogUrl = _host.GetFileUrl("CHANGELOG.md", GitRef.Branch(_git.CurrentBranch));
        _reporter.Info($"Publishing the draft release as {tag}...");
        var update = new ForgejoReleaseUpdate {
            Name = tag,
            Body = $"We have a [human-curated changelog]({changelogUrl}).",
            Prerelease = _version.IsPrerelease,
            Draft = false,
        };

        await _host.Client.UpdateReleaseAsync(_host.Owner, _host.Repository, release.Id, update).ConfigureAwait(false);
        _published = true;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <para>A rollback deletes the release tag before this method runs. Forgejo then keeps the release as a draft,
    /// and keeps a record of the tag once the release is deleted. This method deletes both.</para>
    /// <para>A release or a tag record that no longer exists is no failure, because there is nothing left to
    /// undo.</para>
    /// </remarks>
    public override async Task UndoAsync()
    {
        if (_release is not (var releaseId, var tag))
        {
            return;
        }

        _reporter.Info("Deleting the previously created release...");
        var deleted = await _host.Client.DeleteReleaseAsync(_host.Owner, _host.Repository, releaseId).ConfigureAwait(false);
        if (deleted)
        {
            _reporter.Notice(_published ? $"Deleted release {tag}." : $"Deleted the draft release on tag {tag}.");
        }
        else
        {
            _reporter.Info(_published ? $"Release {tag} not found." : $"Draft release on tag {tag} not found.");
        }

        _reporter.Info($"Deleting the record of tag {tag} on Forgejo...");
        _ = await _host.Client.DeleteTagAsync(_host.Owner, _host.Repository, tag).ConfigureAwait(false);
        _release = null;
    }

    private async Task UploadAssetAsync(ForgejoRelease release, ReleaseAsset asset)
    {
        _reporter.Detail($"Uploading asset {asset.Path}...");
        var contents = UserFile.OpenRead(asset.Path);
        await using (contents.ConfigureAwait(false))
        {
            await _host.Client.UploadReleaseAssetAsync(
                _host.Owner,
                _host.Repository,
                release.Id,
                Path.GetFileName(asset.Path),
                contents).ConfigureAwait(false);
        }
    }
}
