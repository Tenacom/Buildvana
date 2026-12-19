// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Buildvana.Tool.Services.Release;

namespace Buildvana.Tool.Services.Hosts;

/// <summary>
/// Base class for the host side of one release: what a <see cref="GitHost"/> creates on its server.
/// </summary>
/// <remarks>
/// <para>The release tag is not the publisher's. <see cref="ServerRelease"/> creates it, pushes it, and deletes it.</para>
/// </remarks>
internal abstract class ReleasePublisher
{
    private protected ReleasePublisher()
    {
    }

    /// <summary>
    /// Asynchronously checks that the token of the host can publish a release on the host.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">
    /// <para>The token cannot reach the repository.</para>
    /// <para>- or -</para>
    /// <para>The token lacks a permission that a release needs.</para>
    /// </exception>
    /// <remarks>
    /// <para>The method creates nothing on the host. A failure therefore leaves nothing to remove.</para>
    /// </remarks>
    public abstract Task EnsureAccessAsync();

    /// <summary>
    /// Checks that the host accepts a list of release assets, and fails the build when it does not.
    /// </summary>
    /// <param name="assets">The files to attach to the release.</param>
    /// <remarks>
    /// <para><see cref="ServerRelease"/> calls this before it pushes the commits and the tag, so that a refusal
    /// fails the release while nothing has left the clone. This implementation accepts every list.</para>
    /// </remarks>
    public virtual void EnsureAssetsAccepted(IReadOnlyList<ReleaseAsset> assets)
    {
    }

    /// <summary>
    /// Asynchronously creates on the host the parts of the release that precede its publication.
    /// </summary>
    /// <param name="tag">The name of the release tag, which must already exist on the host.</param>
    /// <param name="sha">The SHA of the release commit.</param>
    /// <param name="assets">The files to attach to the release.</param>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">The host refuses a part of the release.</exception>
    /// <remarks>
    /// <para>The release stays unpublished until <see cref="PublishAsync"/> publishes it.</para>
    /// <para>The method may fail after it has created a part of the release. Call <see cref="UndoAsync"/> to
    /// remove that part.</para>
    /// </remarks>
    public abstract Task StageAsync(string tag, string sha, IReadOnlyList<ReleaseAsset> assets);

    /// <summary>
    /// Asynchronously publishes the release that <see cref="StageAsync"/> staged.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    /// <exception cref="InvalidOperationException"><see cref="StageAsync"/> has not completed.</exception>
    /// <exception cref="Buildvana.Core.BuildFailedException">The host refuses the release.</exception>
    /// <remarks>
    /// <para>The method may fail after it has created a part of the release. Call <see cref="UndoAsync"/> to
    /// remove that part.</para>
    /// </remarks>
    public abstract Task PublishAsync();

    /// <summary>
    /// Asynchronously removes from the host what <see cref="StageAsync"/> and <see cref="PublishAsync"/> created.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the ongoing operation.</returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">The host refuses to remove a part of the release.</exception>
    /// <remarks>
    /// <para>When the host holds no part of the release, the method does nothing. A call before
    /// <see cref="StageAsync"/> is therefore safe.</para>
    /// </remarks>
    public abstract Task UndoAsync();

    /// <summary>
    /// Finds the values that occur more than once in a sequence, compared ordinally.
    /// </summary>
    /// <param name="values">The values to search.</param>
    /// <returns>Each value that occurs more than once, once, in the order of its first occurrence.</returns>
    private protected static IEnumerable<string> Duplicates(IEnumerable<string> values)
        => values.CountBy(static x => x, StringComparer.Ordinal).Where(static x => x.Value > 1).Select(static x => x.Key);
}
