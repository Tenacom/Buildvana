// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the results for the version declarations of an additional package group.
/// This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record AdditionalPackagesResult
{
    /// <summary>
    /// Gets the caption of the group.
    /// </summary>
    /// <seealso cref="AdditionalPackagesConfig.Caption"/>
    public required string Caption { get; init; }

    /// <summary>
    /// Gets the result for each version declaration of the group.
    /// </summary>
    public required IReadOnlyList<DependencyResult> Results { get; init; }
}
