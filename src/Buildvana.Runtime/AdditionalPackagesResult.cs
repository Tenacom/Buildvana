// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// What a run of <c>bv dependencies</c> made of the versions of one additional package group.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record AdditionalPackagesResult
{
    /// <summary>Gets the group's caption, as configuration states it.</summary>
    public required string Caption { get; init; }

    /// <summary>Gets what the run made of the group's versions.</summary>
    public required IReadOnlyList<DependencyResult> Results { get; init; }
}
