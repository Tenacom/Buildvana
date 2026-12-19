// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Tool.Services.Git;
using Buildvana.Tool.Services.Hosts;
using Buildvana.Tool.Services.Platforms;
using Buildvana.Tool.Services.Versioning;
using CommunityToolkit.Diagnostics;
using Louis.Diagnostics;

namespace Buildvana.Tool.Services.Release;

/// <summary>
/// Represents a release in a host-independent way: the commits, the tag, the push, and the rollback of all of
/// them, with the host side left to a <see cref="ReleasePublisher"/>.
/// </summary>
internal sealed class ServerRelease : IAsyncDisposable
{
    // The message the release commit carries between being made and being named after the version
    // computed from it. See NameReleaseCommit.
    private const string ProvisionalMessage = "Prepare release [skip ci]";

    private readonly IReporter _reporter;
    private readonly IGitService _git;
    private readonly VersionService _version;
    private readonly ReleasePublisher _publisher;
    private readonly string _remote;
    private readonly StepOutputWriter? _stepOutputs;
    private readonly Stack<Func<ValueTask>> _rollbackActions = new();
    private readonly List<ReleaseAsset> _assets = [];

    private bool _published;
    private bool _repositoryUpdated;
    private int _postReleaseCommits;
    private bool _updatesPushed;

    // The release tag, once it has been pushed to the release remote.
    private string? _tag;

    // The release tag, once the publisher has staged the release on it.
    private string? _stagedTag;

    private ServerRelease(
        IReporter reporter,
        IGitService git,
        VersionService version,
        ReleasePublisher publisher,
        string remote,
        StepOutputWriter? stepOutputs)
    {
        _reporter = reporter;
        _git = git;
        _version = version;
        _publisher = publisher;
        _remote = remote;
        _stepOutputs = stepOutputs;
    }

    public bool IsDisposed { get; private set; }

    /// <summary>
    /// Gets the SHA of the release commit, once it has been created.
    /// </summary>
    /// <remarks>
    /// <para>This is the commit the release tag points to, regardless of any post-release commits
    /// (e.g. self-reference dogfooding) that may be pushed on top of it.</para>
    /// <para>Returns the empty string before <see cref="EnsureReleaseCommit"/> (or any method that calls it,
    /// such as <see cref="UpdateRepository"/>) has run.</para>
    /// </remarks>
    public string ReleaseCommitSha { get; private set; } = string.Empty;

    /// <summary>
    /// Asynchronously begins a release.
    /// </summary>
    /// <param name="reporter">The reporter to report to.</param>
    /// <param name="git">The Git service.</param>
    /// <param name="version">The version service.</param>
    /// <param name="publisher">The host side of the release.</param>
    /// <param name="remote">The name of the release remote, which the commits and the tag are pushed to.</param>
    /// <param name="stepOutputs">The writer of the step outputs of the platform, or <see langword="null"/> on a
    /// platform that has none.</param>
    /// <returns>A <see cref="Task{TResult}"/> representing the ongoing operation, whose result is the release.</returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">
    /// <para>The token of the host cannot reach the repository.</para>
    /// <para>- or -</para>
    /// <para>The token of the host lacks a permission that a release needs.</para>
    /// </exception>
    /// <remarks>
    /// <para>The method creates nothing on the host or in the clone. A failure therefore leaves nothing to roll
    /// back.</para>
    /// <para>The step outputs are opened by the caller before the release begins, and kept for the whole life of
    /// the release. Opening them where they are used, after publication, would let a variable that was never set
    /// fail a release that had otherwise succeeded, and roll back everything it had just done.</para>
    /// </remarks>
    public static async Task<ServerRelease> BeginAsync(
        IReporter reporter,
        IGitService git,
        VersionService version,
        ReleasePublisher publisher,
        string remote,
        StepOutputWriter? stepOutputs)
    {
        Guard.IsNotNull(reporter);
        Guard.IsNotNull(git);
        Guard.IsNotNull(version);
        Guard.IsNotNull(publisher);
        Guard.IsNotNullOrEmpty(remote);
        await publisher.EnsureAccessAsync().ConfigureAwait(false);
        var release = new ServerRelease(reporter, git, version, publisher, remote, stepOutputs);

        // The publisher undoes what it created, the staged or the published release alike. This action is the
        // first one in, so it is the last one out: the tag and the commits go before the host-side release does.
        release.OnRollback(async () => await publisher.UndoAsync().ConfigureAwait(false));
        return release;
    }

    /// <summary>
    /// Ensures that a release commit exists, creating one if necessary.
    /// </summary>
    /// <remarks>
    /// <para>The first call commits whatever is staged - nothing at all, when no caller has staged anything -
    /// then names the commit after the version computed from it and captures its SHA into
    /// <see cref="ReleaseCommitSha"/>. Subsequent calls are no-ops.</para>
    /// <para><see cref="UpdateRepository"/> stages before calling this, so that the files it is given are part
    /// of the release commit from the outset. <see cref="AddPostReleaseCommit"/> does not call it at all: it
    /// requires a release commit to exist already, so that the version cannot move under a message its caller
    /// has formatted.</para>
    /// <para>Call this directly to settle the version before anything reads it - notably before building, so
    /// that artifacts carry the same version that will be tagged and published.</para>
    /// </remarks>
    public void EnsureReleaseCommit()
    {
        EnsurePending();

        if (_updatesPushed)
        {
            ThrowHelper.ThrowInvalidOperationException(
                "Internal error: cannot create the release commit when updates have already been pushed.");
        }

        if (_repositoryUpdated)
        {
            return;
        }

        _reporter.Info("Creating release commit...");
        _git.Commit(ProvisionalMessage, allowEmpty: true);
        _repositoryUpdated = true;
        NameReleaseCommit();

        OnRollback(() => {
            // This lambda rolls back the release commit, any post-release commits added on top,
            // and (if appropriate) the push that carried them to the remote.
            var commitsToUndo = 1 + _postReleaseCommits;
            for (var i = 0; i < commitsToUndo; i++)
            {
                _git.UndoLastCommit();
            }

            // The whole set of commits is one undoing, recorded once: a notice per commit would read
            // as a repeated line rather than as the several commits it actually walks back.
            _reporter.Notice(_postReleaseCommits switch {
                0 => "Undid the release commit.",
                1 => "Undid the release commit and 1 post-release commit.",
                var count => string.Create(CultureInfo.InvariantCulture, $"Undid the release commit and {count} post-release commits."),
            });

            // If updates have already been pushed...
            if (_updatesPushed)
            {
                // "Undo" the push by force pushing the previous commit
                // (to which we have just reset).
                _git.PushBranch(_remote, force: true);
            }
        });
    }

    public void UpdateRepository(params string[] files)
    {
        Guard.IsNotNull(files);
        EnsurePending();

        if (_updatesPushed)
        {
            ThrowHelper.ThrowInvalidOperationException("Internal error: cannot update repository when updates have already been pushed.");
        }

        if (_postReleaseCommits > 0)
        {
            ThrowHelper.ThrowInvalidOperationException(
                "Internal error: cannot update the release commit after a post-release commit has been added.");
        }

        // Staging comes first, so that the files are already in the index when the release commit is
        // made: the version is computed from what the commit contains, and these files are part of it.
        // Making the commit is therefore all there is to do when there isn't one yet; only a commit that
        // already exists has to be amended, and named again after the version its new tree yields.
        _git.Stage(files);
        if (!_repositoryUpdated)
        {
            EnsureReleaseCommit();
            return;
        }

        _reporter.Info("Amending release commit...");
        _git.Commit(ProvisionalMessage, amend: true, allowEmpty: true);
        NameReleaseCommit();
    }

    /// <summary>
    /// Adds a separate commit on top of the release commit, e.g. for post-release dogfooding updates
    /// whose contents reference the just-published version and therefore must not be part of the tagged commit.
    /// </summary>
    /// <param name="message">The commit message. Should include <c>[skip ci]</c> if the new commit's state
    /// is not yet buildable on the branch tip (for example, because it references packages that haven't
    /// been published to the feed yet).</param>
    /// <param name="files">The paths of the files to stage into the new commit.</param>
    /// <remarks>
    /// <para>A release commit must already exist: call <see cref="EnsureReleaseCommit"/> (directly or via
    /// <see cref="UpdateRepository"/>) first.</para>
    /// <para>This method deliberately does not create the release commit itself. Doing so would move the
    /// Git height, and with it the version, in the middle of a call whose <paramref name="message"/> the
    /// caller has already formatted - typically from that very version, which the message would then
    /// misreport. Requiring the commit up front keeps the version settled before any caller reads it.</para>
    /// </remarks>
    public void AddPostReleaseCommit(string message, params string[] files)
    {
        Guard.IsNotNullOrEmpty(message);
        Guard.IsNotNull(files);
        EnsurePending();

        if (_updatesPushed)
        {
            ThrowHelper.ThrowInvalidOperationException(
                "Internal error: cannot add a post-release commit when updates have already been pushed.");
        }

        if (!_repositoryUpdated)
        {
            ThrowHelper.ThrowInvalidOperationException(
                "Internal error: cannot add a post-release commit before the release commit has been created.");
        }

        _git.Stage(files);
        _reporter.Info("Committing post-release changed files...");
        _git.Commit(message);
        _postReleaseCommits++;

        // The rollback registered by EnsureReleaseCommit also undoes this commit, because it reads
        // _postReleaseCommits when it runs.
    }

    /// <summary>
    /// Tags the release commit, then pushes the branch and the tag to the release remote.
    /// </summary>
    /// <remarks>
    /// <para>The tag is created here, and not with the release commit, because the release commit is amended
    /// after the build, to finalize the changelog and to add the changes of the <c>release/post-pack</c>
    /// hook.</para>
    /// <para>The publisher checks the assets first, so that an asset the host refuses fails the release before
    /// the push, and before the caller pushes the packages to a feed that nothing can delete them from.</para>
    /// </remarks>
    public void PushUpdates()
    {
        EnsurePending();

        if (!_repositoryUpdated)
        {
            ThrowHelper.ThrowInvalidOperationException(
                "Internal error: cannot push updates before the release commit has been created.");
        }

        if (_updatesPushed)
        {
            ThrowHelper.ThrowInvalidOperationException("Internal error: updates have already been pushed.");
        }

        _publisher.EnsureAssetsAccepted(_assets);
        var tag = _version.CurrentStr;
        _git.CreateTag(tag, ReleaseCommitSha);
        OnRollback(() => {
            // The tag goes first: a tag left on the remote would name a commit the rollback removes.
            // _tag is set once the tag has reached the remote.
            if (_tag is not null)
            {
                _git.DeleteRemoteTag(_remote, tag);
            }

            _git.DeleteTag(tag);
        });

        _git.PushBranch(_remote);
        _updatesPushed = true;

        // The rollback action of the push is defined in EnsureReleaseCommit, because
        // commit and push can't be undone in reverse order (as rollback actions are processed):
        // first we need to undo the commits (a.k.a. reset), then force push to "undo" the push.
        _git.PushTag(_remote, tag);
        _tag = tag;
    }

    /// <summary>
    /// Adds a file to attach to the release.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="description">The description of the asset, or <see langword="null"/> for the file name.</param>
    /// <param name="mimeType">The MIME type of the asset, or <see langword="null"/> for
    /// <c>application/octet-stream</c>.</param>
    /// <remarks>
    /// <para>An asset is added before <see cref="PushUpdates"/>, which has the publisher check every asset.</para>
    /// </remarks>
    public void AddAsset(string path, string? description = null, string? mimeType = null)
    {
        EnsurePending();
        Guard.IsNotNullOrEmpty(path);

        if (_updatesPushed)
        {
            ThrowHelper.ThrowInvalidOperationException(
                "Internal error: cannot add an asset when updates have already been pushed.");
        }

        if (string.IsNullOrEmpty(description))
        {
            description = Path.GetFileName(path);
        }

        if (string.IsNullOrEmpty(mimeType))
        {
            mimeType = "application/octet-stream";
        }

        _assets.Add(new(path, description, mimeType));
    }

    /// <summary>
    /// Asynchronously creates on the host the parts of the release that precede its publication.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    /// <exception cref="InvalidOperationException">
    /// <para><see cref="PushUpdates"/> has not completed.</para>
    /// <para>- or -</para>
    /// <para>The release has already been staged.</para>
    /// <para>- or -</para>
    /// <para>The release has already been published.</para>
    /// </exception>
    /// <exception cref="ObjectDisposedException">The release has been disposed.</exception>
    /// <exception cref="Buildvana.Core.BuildFailedException">The host refuses a part of the release.</exception>
    /// <remarks>
    /// <para>The release stays unpublished until <see cref="PublishAsync"/> publishes it. Disposing the release
    /// before then removes what this method created.</para>
    /// </remarks>
    public async Task StageAsync()
    {
        EnsurePending();
        var tag = _tag ?? ThrowHelper.ThrowInvalidOperationException<string>(
            "Internal error: cannot stage a release before pushing updates.");

        if (_stagedTag is not null)
        {
            ThrowHelper.ThrowInvalidOperationException("Internal error: release has already been staged.");
        }

        await _publisher.StageAsync(tag, ReleaseCommitSha, _assets).ConfigureAwait(false);
        _stagedTag = tag;
    }

    /// <summary>
    /// Asynchronously publishes the release that <see cref="StageAsync"/> staged, and writes the
    /// <c>version</c> step output.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    /// <exception cref="InvalidOperationException">
    /// <para><see cref="StageAsync"/> has not completed.</para>
    /// <para>- or -</para>
    /// <para>The release has already been published.</para>
    /// </exception>
    /// <exception cref="ObjectDisposedException">The release has been disposed.</exception>
    /// <exception cref="Buildvana.Core.BuildFailedException">The host refuses the release.</exception>
    /// <remarks>
    /// <para>Once the method has completed, disposing the release rolls nothing back.</para>
    /// </remarks>
    public async Task PublishAsync()
    {
        EnsurePending();
        var tag = _stagedTag ?? ThrowHelper.ThrowInvalidOperationException<string>(
            "Internal error: cannot publish a release before staging it.");

        await _publisher.PublishAsync().ConfigureAwait(false);
        _stepOutputs?.Write("version", tag);
        _published = true;
        _rollbackActions.Clear();

        // The record of the publication comes last, once nothing can undo it any more: the step output is the
        // final step that can still fail, and its failure rolls the whole release back - deleting the release
        // and the tag that a notice printed any earlier would already have claimed.
        _reporter.Notice(_assets.Count switch {
            0 => $"Published release {tag} with no assets.",
            1 => $"Published release {tag} with 1 asset.",
            var count => string.Create(CultureInfo.InvariantCulture, $"Published release {tag} with {count} assets."),
        });
    }

    public async ValueTask DisposeAsync()
    {
        if (IsDisposed || _published)
        {
            return;
        }

        IsDisposed = true;
        while (_rollbackActions.TryPop(out var rollbackAction))
        {
            try
            {
                await rollbackAction().ConfigureAwait(false);
            }
            catch (Exception ex) when (!ex.IsCriticalError())
            {
                _reporter.Warning($"{ex.GetType().Name} in release rollback action: {ex.Message}{Environment.NewLine}{ex.StackTrace}");
            }
        }

        _rollbackActions.Clear();
    }

    private void OnRollback(Action action) => OnRollback(() => {
        action();
        return ValueTask.CompletedTask;
    });

    private void OnRollback(Func<ValueTask> actionAsync)
    {
        EnsurePending();
        _rollbackActions.Push(actionAsync);
    }

    private void EnsurePending()
    {
        if (IsDisposed)
        {
            ThrowHelper.ThrowObjectDisposedException(nameof(ServerRelease));
        }

        if (_published)
        {
            ThrowHelper.ThrowInvalidOperationException("Internal error: release has already been published.");
        }
    }

    /// <summary>
    /// Refreshes the version from the release commit as it now stands, then rewrites the commit's message
    /// with it and recaptures <see cref="ReleaseCommitSha"/>.
    /// </summary>
    /// <remarks>
    /// <para>The order is forced from both ends. The Git height, and with it the version, is computed from
    /// <em>committed</em> content — the index and the working tree are invisible to it — so the version can
    /// only be read once the commit's tree is final. The message quotes the version, so it can only be
    /// written once the version has been read. Hence the release commit is always made first under
    /// <see cref="ProvisionalMessage"/> and named afterwards, by this method, and every method that changes
    /// the commit's tree ends by calling it.</para>
    /// </remarks>
    private void NameReleaseCommit()
    {
        var previousVersion = _version.CurrentStr;
        _version.Update();
        if (!string.Equals(previousVersion, _version.CurrentStr, StringComparison.Ordinal))
        {
            _reporter.Info($"Version changed to {_version.CurrentStr}");
        }

        _git.Commit($"Prepare release {_version.CurrentStr} [skip ci]", amend: true, allowEmpty: true);
        ReleaseCommitSha = _git.HeadSha;
    }
}
