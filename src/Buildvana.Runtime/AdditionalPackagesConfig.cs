// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents an additional package group, a set of package versions declared as MSBuild items in files of
/// their own.
/// </summary>
/// <remarks>
/// <para>An item of the group states its version in <c>Version</c> metadata, as a <c>PackageVersion</c> item
/// does. The item may also have <c>UpdatePolicy</c> metadata.</para>
/// </remarks>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record AdditionalPackagesConfig
{
    /// <summary>
    /// Gets the caption of the group, unique among the groups.
    /// </summary>
    /// <remarks>
    /// <para>The caption is the name of the member of <c>dependencies.additionalPackages</c> that states the
    /// group.</para>
    /// </remarks>
    public required string Caption { get; init; }

    /// <summary>
    /// Gets the glob of the files of the group, relative to the home directory.
    /// </summary>
    public required string Files { get; init; }

    /// <summary>Gets the MSBuild item type of the versions of the group, such as <c>BV_PackageVersion</c>.</summary>
    public required string Items { get; init; }

    /// <summary>
    /// Gets the update policy of the group, as a policy string (see <see cref="DependencyScopesConfig"/>).
    /// </summary>
    /// <remarks>
    /// <para>When <c>buildvana.jsonc</c> states no policy for the group, the value is the policy of the
    /// <c>packages</c> scope.</para>
    /// <para>A matching <see cref="UpdatePolicyRule"/> outranks the policy of the group for a package. So does
    /// <c>UpdatePolicy</c> metadata on an item.</para>
    /// </remarks>
    public required string Policy { get; init; }
}
