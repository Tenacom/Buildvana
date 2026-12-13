// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents a project of a solution file, as MSBuild evaluates it. This class cannot be inherited.
/// </summary>
/// <remarks>
/// <para>When Buildvana SDK does not reach a project, the project is not evaluated.</para>
/// </remarks>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record ProjectInfo
{
    /// <summary>
    /// Gets the absolute path of the project file.
    /// </summary>
    public required string ProjectFile { get; init; }

    /// <summary>
    /// Gets a value indicating whether the project sets the <c>TargetFrameworks</c> property and not the
    /// <c>TargetFramework</c> property, or <see langword="null"/> when the project was not evaluated.
    /// </summary>
    /// <remarks>
    /// <para>The value is <see langword="true"/> even when <c>TargetFrameworks</c> holds one target framework.</para>
    /// </remarks>
    public required bool? IsMultiTargeting { get; init; }

    /// <summary>
    /// Gets a value indicating whether the <c>IsPackable</c> property evaluates to <c>true</c>,
    /// or <see langword="null"/> when the project was not evaluated.
    /// </summary>
    public required bool? IsPackable { get; init; }

    /// <summary>
    /// Gets a value indicating whether the <c>PackAsTool</c> property evaluates to <c>true</c>,
    /// or <see langword="null"/> when the project was not evaluated.
    /// </summary>
    public required bool? PackAsTool { get; init; }

    /// <summary>
    /// Gets the value of the <c>PackageId</c> property,
    /// or <see langword="null"/> when the property is empty or the project was not evaluated.
    /// </summary>
    public required string? PackageId { get; init; }

    /// <summary>
    /// Gets the target frameworks of the project, in the order stated in the project.
    /// </summary>
    /// <remarks>
    /// <para>The list is empty when the project was not evaluated.</para>
    /// </remarks>
    public required IReadOnlyList<TargetFrameworkInfo> TargetFrameworks { get; init; }
}
