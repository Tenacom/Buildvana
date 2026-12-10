// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents one entry of a transitive override file.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record TransitiveOverride
{
    /// <summary>Gets the package id.</summary>
    public required string PackageId { get; init; }

    /// <summary>
    /// Gets the version stated by the entry, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    /// <para>An entry without a version takes its version from a <c>PackageVersion</c> item of the
    /// repository.</para>
    /// </remarks>
    public string? Version { get; init; }

    /// <summary>
    /// Gets the path of the transitive override file, relative to the home directory, with forward slashes.
    /// </summary>
    public required string DeclaringFile { get; init; }
}
