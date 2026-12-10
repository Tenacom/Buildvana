// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Tool.Services.Dependencies;
using NuGet.Versioning;

/// <summary>
/// Provides scripted .NET SDK releases.
/// </summary>
/// <remarks>
/// <para><see cref="GetReleasesAsync"/> returns every scripted release, whatever the version passed to it.</para>
/// </remarks>
internal sealed class FakeNetSdkReleaseSource : INetSdkReleaseSource
{
    private readonly List<NetSdkRelease> _releases = [];

    /// <summary>
    /// Adds the releases of a channel.
    /// </summary>
    /// <param name="isLts"><see langword="true"/> to add releases of a long-term support channel; otherwise,
    /// <see langword="false"/>.</param>
    /// <param name="versions">The .NET SDK versions of the releases.</param>
    /// <returns>This instance.</returns>
    public FakeNetSdkReleaseSource Knows(bool isLts, params string[] versions)
    {
        _releases.AddRange(versions.Select(version => new NetSdkRelease(NuGetVersion.Parse(version), isLts)));
        return this;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<NetSdkRelease>> GetReleasesAsync(
        NuGetVersion version,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<NetSdkRelease>>(_releases);
}
