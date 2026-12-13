// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Specifies what a run of <c>bv dependencies</c> made of a version declaration.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public enum DependencyResultState
{
    /// <summary>The pin is already at the version selected for it.</summary>
    UpToDate,

    /// <summary>The pin has a new version, which an apply run writes.</summary>
    Updated,

    /// <summary>The policy of the pin is <c>disable</c>.</summary>
    Disabled,

    /// <summary>The version declaration is an unmanaged version.</summary>
    Unmanaged,

    /// <summary>The run did not resolve the version declaration, as for a pin not named on the command line.</summary>
    Skipped,

    /// <summary>The policy allows no available version at or above the pin, so the pin keeps its version.</summary>
    Held,
}
