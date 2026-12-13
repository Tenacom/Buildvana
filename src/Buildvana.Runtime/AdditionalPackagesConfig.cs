// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents an additional package group, a set of package version declarations in files of their own.
/// This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record AdditionalPackagesConfig
{
    /// <summary>
    /// Gets the caption that names the group in reports.
    /// </summary>
    /// <remarks>
    /// <para>No two groups of a configuration have the same caption.</para>
    /// </remarks>
    public required string Caption { get; init; }

    /// <summary>
    /// Gets the gitignore-syntax pattern of the files that declare the versions of the group.
    /// </summary>
    /// <value>A pattern relative to the home directory, such as <c>path/to/MyPackages.props</c>.</value>
    public required string Files { get; init; }

    /// <summary>
    /// Gets the name of the MSBuild items that declare the versions of the group, such as <c>MyPackageVersion</c>.
    /// </summary>
    public required string Items { get; init; }

    /// <summary>
    /// Gets the policy string of the group.
    /// </summary>
    /// <value>
    /// <para>A policy string, such as <c>minor</c>.</para>
    /// <para>A trailing <c>-</c>, as in <c>minor-</c>, allows prerelease versions.</para>
    /// <para>When <c>buildvana.jsonc</c> states no policy for the group, the value is the policy of the
    /// <c>packages</c> scope.</para>
    /// </value>
    /// <seealso cref="DependenciesConfig"/>
    public required string Policy { get; init; }
}
