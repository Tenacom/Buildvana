// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Specifies the outcome of the selection of a target version by <see cref="UpdatePolicyEngine"/>.
/// </summary>
internal enum TargetSelectionOutcome
{
    /// <summary>The update policy is <c>disable</c>, and the selection has no target version.</summary>
    Disabled,

    /// <summary>The pin is already at the best version allowed by the update policy.</summary>
    UpToDate,

    /// <summary>The update policy allows a version above the pin, and <see cref="TargetSelection.Target"/> holds it.</summary>
    Update,

    /// <summary>The update policy allows no candidate at or above the pin, so the pin keeps its version.</summary>
    Held,
}
