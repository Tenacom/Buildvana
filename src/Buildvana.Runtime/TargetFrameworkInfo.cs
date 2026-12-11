// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Describes one target framework of a <see cref="ProjectInfo"/>, as MSBuild evaluates the project for it.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record TargetFrameworkInfo
{
    /// <summary>Gets the target framework, as the project states it, such as <c>net10.0</c>.</summary>
    public required string TargetFramework { get; init; }

    /// <summary>
    /// Gets the evaluated value of the <c>TargetFrameworkIdentifier</c> property, or <see langword="null"/> when it is empty.
    /// </summary>
    public required string? TargetFrameworkIdentifier { get; init; }

    /// <summary>
    /// Gets the evaluated value of the <c>TargetPlatformIdentifier</c> property, or <see langword="null"/> when it is empty.
    /// </summary>
    /// <remarks>
    /// <para>For a target framework of .NET 5 or later, the property is empty unless the target framework names a
    /// platform. For every other target framework, MSBuild defaults the property to <c>Windows</c>,
    /// <c>netstandard2.0</c> included. A value of <c>Windows</c> therefore does not mean that the assembly needs
    /// Windows.</para>
    /// </remarks>
    public required string? TargetPlatformIdentifier { get; init; }

    /// <summary>
    /// Gets the evaluated value of the <c>TargetPath</c> property: the absolute path of the built assembly.
    /// </summary>
    public required string TargetPath { get; init; }

    /// <summary>
    /// Gets the absolute path of the XML documentation file next to <see cref="TargetPath"/>,
    /// or <see langword="null"/> when the project generates none.
    /// </summary>
    public required string? DocumentationFile { get; init; }

    /// <summary>
    /// Gets the evaluated value of the <c>OutputType</c> property, or <see langword="null"/> when it is empty.
    /// </summary>
    public required string? OutputType { get; init; }

    /// <summary>
    /// Gets a value indicating whether the <c>IsTestProject</c> property evaluates to <c>true</c>.
    /// </summary>
    public required bool IsTestProject { get; init; }

    /// <summary>
    /// Gets a value indicating whether the <c>IsTestingPlatformApplication</c> property evaluates to <c>true</c>.
    /// </summary>
    public required bool IsTestingPlatformApplication { get; init; }
}
