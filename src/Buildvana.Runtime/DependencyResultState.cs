// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Specifies the result of a <c>bv dependencies</c> run for one version declaration.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public enum DependencyResultState
{
    /// <summary>The pin already has the version selected by the run.</summary>
    UpToDate,

    /// <summary>The pin has a target version, which an apply run writes.</summary>
    Updated,

    /// <summary>The effective policy is <c>disable</c>, and the run resolved no version.</summary>
    Disabled,

    /// <summary>The version declaration is an unmanaged version, and the run resolved no version.</summary>
    Unmanaged,

    /// <summary>The run did not resolve the version declaration.</summary>
    /// <remarks>
    /// <para>A run of <c>bv dependencies update</c> skips a package not named on its command line. A run of
    /// <c>bv dependencies prune</c> skips every version declaration.</para>
    /// </remarks>
    Skipped,

    /// <summary>The effective policy allows no available version at or above the pin, so the pin keeps its version.</summary>
    Held,
}
