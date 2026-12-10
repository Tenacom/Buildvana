// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Specifies the outcome of the resolution of a version declaration.
/// </summary>
/// <remarks>
/// <para>A check run and an apply run give the same state for the same version declaration.</para>
/// </remarks>
internal enum VersionResolutionState
{
    /// <summary>The pin is already at the version selected for it.</summary>
    UpToDate,

    /// <summary>The pin has a target version, which an apply run writes.</summary>
    Updated,

    /// <summary>The effective policy is <c>disable</c>, and the run resolved no version.</summary>
    Disabled,

    /// <summary>The version declaration is an unmanaged version, and the run resolved no version.</summary>
    Unmanaged,

    /// <summary>The run did not resolve the version declaration.</summary>
    Skipped,

    /// <summary>The effective policy allows no available version at or above the pin, so the pin keeps its version.</summary>
    Held,
}
