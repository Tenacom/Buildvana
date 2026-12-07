// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.SelfUpdate;

/// <summary>
/// Represents what an invocation of <c>bv self-update</c> asks for: how to choose the target version, and whether
/// the update may lower a version.
/// </summary>
/// <remarks>
/// <para><see cref="To"/>, <see cref="Preview"/>, and <see cref="Repair"/> each choose the target version in
/// another way, so at most one of them is set. When none of them is set, the request asks for the default
/// target version.</para>
/// </remarks>
internal sealed record SelfUpdateRequest
{
    /// <summary>Gets the request of an invocation without options.</summary>
    public static SelfUpdateRequest Default { get; } = new();

    /// <summary>
    /// Gets the target version that the invocation gives with <c>--to</c>, or <see langword="null"/> when it
    /// gives none.
    /// </summary>
    public NuGetVersion? To { get; init; }

    /// <summary>
    /// Gets a value indicating whether the target version is the latest version that the package sources list,
    /// prereleases included.
    /// </summary>
    public bool Preview { get; init; }

    /// <summary>
    /// Gets a value indicating whether the target version is the bv version of the tool manifest.
    /// </summary>
    public bool Repair { get; init; }

    /// <summary>
    /// Gets a value indicating whether the update may lower a Buildvana version that is above the target version.
    /// </summary>
    public bool Force { get; init; }
}
