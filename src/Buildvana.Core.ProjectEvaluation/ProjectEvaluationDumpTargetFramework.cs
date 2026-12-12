// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Core.ProjectEvaluation;

/// <summary>
/// The evaluated facts of one target framework of a <see cref="ProjectEvaluationDump"/>.
/// </summary>
public sealed record ProjectEvaluationDumpTargetFramework
{
    /// <summary>Gets the target framework, as the project states it.</summary>
    public required string TargetFramework { get; init; }

    /// <summary>
    /// Gets the evaluated value of the <c>TargetFrameworkIdentifier</c> property,
    /// or <see langword="null"/> when it is empty.
    /// </summary>
    public string? TargetFrameworkIdentifier { get; init; }

    /// <summary>
    /// Gets the evaluated value of the <c>TargetPlatformIdentifier</c> property,
    /// or <see langword="null"/> when it is empty.
    /// </summary>
    /// <remarks>
    /// <para>For a target framework of .NET 5 or later, the property is empty unless the target framework names a
    /// platform. For every other target framework, MSBuild defaults the property to <c>Windows</c>,
    /// <c>netstandard2.0</c> included. A value of <c>Windows</c> therefore does not mean that the assembly needs
    /// Windows.</para>
    /// </remarks>
    public string? TargetPlatformIdentifier { get; init; }

    /// <summary>Gets the evaluated value of the <c>TargetPath</c> property: the full path of the built assembly.</summary>
    public required string TargetPath { get; init; }

    /// <summary>
    /// Gets the full path the build copies the XML documentation file to, next to <see cref="TargetPath"/>,
    /// or <see langword="null"/> when the evaluation generates no documentation file.
    /// </summary>
    public string? DocumentationFile { get; init; }

    /// <summary>
    /// Gets the evaluated value of the <c>OutputType</c> property, or <see langword="null"/> when it is empty.
    /// </summary>
    public string? OutputType { get; init; }

    /// <summary>
    /// Gets a value indicating whether the <c>IsTestProject</c> property evaluates to <c>true</c>.
    /// </summary>
    public bool IsTestProject { get; init; }

    /// <summary>
    /// Gets a value indicating whether the <c>IsTestingPlatformApplication</c> property evaluates to <c>true</c>.
    /// </summary>
    public bool IsTestingPlatformApplication { get; init; }
}
