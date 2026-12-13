// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents a transitive override, as one transitive override file states it.
/// This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record TransitiveOverride
{
    /// <summary>
    /// Gets the package id.
    /// </summary>
    public required string PackageId { get; init; }

    /// <summary>
    /// Gets the version stated in the file, or <see langword="null"/> for an entry without a version.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    /// Gets the path of the transitive override file, relative to the home directory, with forward slashes.
    /// </summary>
    public required string DeclaringFile { get; init; }
}
