// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Core.Configuration;

/// <summary>
/// Specifies how far an automatic update may move the version of a package, a .NET local tool, or an MSBuild
/// project SDK.
/// </summary>
/// <remarks>
/// <para>The members are in order of how far they let a version move.</para>
/// </remarks>
public enum PackageUpdatePolicyKind
{
    /// <summary>Do not update.</summary>
    /// <remarks>
    /// <para>A pin under this kind is still in the reports. A scope under this kind is not managed.</para>
    /// </remarks>
    Disable,

    /// <summary>
    /// Update a prerelease version to the stable release of the same version, such as <c>1.2.0-preview.1</c> to
    /// <c>1.2.0</c>.
    /// </summary>
    /// <remarks>
    /// <para>No numeric field moves. With <see cref="PackageUpdatePolicy.AllowPrerelease"/>, a version may also
    /// move to a later prerelease of the same version.</para>
    /// </remarks>
    Exact,

    /// <summary>
    /// Update to the latest revision within the same major, minor, and patch, such as <c>1.2.3.4</c> to
    /// <c>1.2.3.5</c>.
    /// </summary>
    /// <remarks>
    /// <para>The revision is the fourth numeric field. A version with three fields has revision zero.</para>
    /// </remarks>
    Revision,

    /// <summary>Update to the latest patch within the same major and minor.</summary>
    Patch,

    /// <summary>Update to the latest minor or patch within the same major.</summary>
    Minor,

    /// <summary>Update to the latest version.</summary>
    Major,
}
