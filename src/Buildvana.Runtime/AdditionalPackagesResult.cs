// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the results of a <c>bv dependencies</c> run for one additional package group.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record AdditionalPackagesResult
{
    /// <summary>Gets the caption of the group, as in <see cref="AdditionalPackagesConfig.Caption"/>.</summary>
    public required string Caption { get; init; }

    /// <summary>Gets the results for the version declarations of the group.</summary>
    public required IReadOnlyList<DependencyResult> Results { get; init; }
}
