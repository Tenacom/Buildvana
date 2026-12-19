// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Tool.Services.Hosts;
using Buildvana.Tool.Services.Release;

/// <summary>
/// A capture-and-script fake for <see cref="ReleasePublisher"/>: it records what a release asks of the host,
/// and creates nothing.
/// </summary>
internal sealed class RecordingReleasePublisher : ReleasePublisher
{
    private readonly List<ReleaseAsset> _stagedAssets = [];

    /// <summary>
    /// Gets a value indicating whether <see cref="EnsureAccessAsync"/> was called.
    /// </summary>
    public bool IsAccessEnsured { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the release was staged.
    /// </summary>
    public bool IsStaged { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the release was published.
    /// </summary>
    public bool IsPublished { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the release was undone.
    /// </summary>
    public bool IsUndone { get; private set; }

    /// <summary>
    /// Gets the tag the release was staged on, or <see langword="null"/> until it is staged.
    /// </summary>
    public string? StagedTag { get; private set; }

    /// <summary>
    /// Gets the SHA the release was staged at, or <see langword="null"/> until it is staged.
    /// </summary>
    public string? StagedSha { get; private set; }

    /// <summary>
    /// Gets the assets the release was staged with, in the order they were added.
    /// Empty until the release is staged.
    /// </summary>
    public IReadOnlyList<ReleaseAsset> StagedAssets => _stagedAssets;

    /// <summary>
    /// Gets the assets the release had checked, or <see langword="null"/> until they are checked.
    /// </summary>
    public IReadOnlyList<ReleaseAsset>? CheckedAssets { get; private set; }

    /// <summary>
    /// Gets a callback invoked while staging, after the assets have been recorded, simulating the
    /// host's behavior. Exceptions thrown by the callback propagate to the caller, simulating a failed
    /// staging.
    /// </summary>
    public Action? OnStaging { get; init; }

    /// <summary>
    /// Gets a callback invoked while publishing, simulating the host's behavior. Exceptions thrown by the
    /// callback propagate to the caller, simulating a failed publication.
    /// </summary>
    public Action? OnPublishing { get; init; }

    /// <inheritdoc/>
    public override Task EnsureAccessAsync()
    {
        IsAccessEnsured = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public override void EnsureAssetsAccepted(IReadOnlyList<ReleaseAsset> assets) => CheckedAssets = [.. assets];

    /// <inheritdoc/>
    public override Task StageAsync(string tag, string sha, IReadOnlyList<ReleaseAsset> assets)
    {
        _stagedAssets.AddRange(assets);
        OnStaging?.Invoke();
        StagedTag = tag;
        StagedSha = sha;
        IsStaged = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public override Task PublishAsync()
    {
        OnPublishing?.Invoke();
        IsPublished = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public override Task UndoAsync()
    {
        IsUndone = true;
        return Task.CompletedTask;
    }
}
