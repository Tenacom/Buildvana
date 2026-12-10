// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Provides the .NET SDK releases, and whether each belongs to a long-term support channel.
/// </summary>
internal interface INetSdkReleaseSource
{
    /// <summary>
    /// Asynchronously reads the .NET SDK releases of the channel of a version, and of every newer channel.
    /// </summary>
    /// <param name="version">A .NET SDK version.</param>
    /// <param name="cancellationToken">A token that, when signalled, abandons the reading.</param>
    /// <returns>The releases. A release of a channel older than the channel of <paramref name="version"/> is not in
    /// the list.</returns>
    /// <exception cref="BuildFailedException">The .NET release index could not be read.</exception>
    Task<IReadOnlyList<NetSdkRelease>> GetReleasesAsync(NuGetVersion version, CancellationToken cancellationToken = default);
}
