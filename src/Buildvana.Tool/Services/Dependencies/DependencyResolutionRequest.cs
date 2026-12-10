// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the package ids and the version requested by an invocation of <c>bv dependencies update</c>.
/// </summary>
internal sealed record DependencyResolutionRequest
{
    /// <summary>Gets a request with no filter, no stated version, and no request for the latest version.</summary>
    public static DependencyResolutionRequest None { get; } = new();

    /// <summary>Gets the package id patterns named by the invocation, or an empty list to name every package id.</summary>
    public IReadOnlyList<string> Filters { get; init; } = [];

    /// <summary>Gets the version stated by the invocation, or <see langword="null"/> for none.</summary>
    /// <remarks>
    /// <para>A stated version overrules the effective policy, <c>disable</c> included. It may also lower a pin.</para>
    /// </remarks>
    public NuGetVersion? To { get; init; }

    /// <summary>
    /// Gets a value indicating whether the named pins move to the latest version, whatever the kind of their
    /// effective policy.
    /// </summary>
    /// <remarks>
    /// <para>The kind <c>disable</c> is overruled too. The prerelease flag of the policy still holds, so a pin
    /// under <c>patch</c> moves to the latest stable version.</para>
    /// </remarks>
    public bool Latest { get; init; }

    /// <summary>
    /// Gets the package id of the pins to set to <see cref="To"/>, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    /// <para>The value is the one filter of an invocation that states a version. With no filter, a stated
    /// version is for the .NET SDK baseline, and the value is <see langword="null"/>.</para>
    /// </remarks>
    public string? TargetId => To is not null && Filters.Count == 1 ? Filters[0] : null;

    /// <summary>
    /// Determines whether the invocation names a package id.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <returns><see langword="true"/> if a filter matches <paramref name="id"/>, or the invocation has no filter;
    /// otherwise, <see langword="false"/>.</returns>
    public bool Names(string id) => Filters.Count == 0 || Filters.Any(filter => PackageIdPattern.Matches(filter, id));
}
