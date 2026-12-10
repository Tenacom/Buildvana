// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Core.Configuration;

/// <summary>
/// Specifies how far an automatic update may move the .NET SDK version stated in <c>global.json</c>.
/// </summary>
/// <remarks>
/// <para>The patch field of a .NET SDK version is <c>featureBand * 100 + patch</c>. For example, <c>10.0.402</c>
/// has feature band 4 and patch 2.</para>
/// <para>The members are in order of how far they let the version move. <see cref="Lts"/> comes last, because it
/// limits the candidates and not the distance.</para>
/// </remarks>
public enum NetSdkUpdatePolicyKind
{
    /// <summary>Do not update, and do not manage the <c>netsdk</c> scope.</summary>
    Disable,

    /// <summary>Update to the latest patch within the same feature band.</summary>
    Patch,

    /// <summary>Update to the latest feature band within the same major and minor.</summary>
    Feature,

    /// <summary>Update to the latest minor within the same major.</summary>
    Minor,

    /// <summary>Update to the latest version.</summary>
    Major,

    /// <summary>Like <see cref="Major"/>, but only long-term support releases qualify.</summary>
    Lts,
}
