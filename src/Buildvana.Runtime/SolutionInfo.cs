// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the solution file of the home directory, with its projects as MSBuild evaluates them.
/// This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record SolutionInfo
{
    /// <summary>
    /// Gets the absolute path of the solution file in the home directory,
    /// or <see langword="null"/> when the home directory has none.
    /// </summary>
    public required string? SolutionFile { get; init; }

    /// <summary>
    /// Gets the build configuration of the evaluation, such as <c>Release</c>.
    /// </summary>
    public required string Configuration { get; init; }

    /// <summary>
    /// Gets the projects of the solution file, in the order stated in the solution file.
    /// </summary>
    public required IReadOnlyList<ProjectInfo> Projects { get; init; }
}
