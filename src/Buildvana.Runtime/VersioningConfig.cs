// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the settings of the version computation. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record VersioningConfig
{
    /// <summary>
    /// Gets the prerelease tag of a prerelease version, such as <c>preview</c>, or <see langword="null"/> when none
    /// is configured.
    /// </summary>
    /// <remarks>
    /// <para>When the value is <see langword="null"/>, the computation of a prerelease version fails.</para>
    /// </remarks>
    public string? PrereleaseTag { get; init; }

    /// <summary>
    /// Gets a value that specifies how many components of the version the assembly version carries.
    /// </summary>
    public AssemblyVersionPrecision AssemblyVersionPrecision { get; init; } = AssemblyVersionPrecision.Major;
}
