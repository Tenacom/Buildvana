// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents a target framework of a project, as MSBuild evaluates the project for it.
/// This class cannot be inherited.
/// </summary>
/// <remarks>
/// <para>The evaluation receives the build configuration, and none of the other arguments of a build.
/// An argument that moves the output, such as <c>-p:OutputPath=...</c>, makes both paths wrong.</para>
/// </remarks>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record TargetFrameworkInfo
{
    /// <summary>
    /// Gets the target framework, as stated in the project, such as <c>net10.0</c>.
    /// </summary>
    public required string TargetFramework { get; init; }

    /// <summary>
    /// Gets the value of the <c>TargetFrameworkIdentifier</c> property, such as <c>.NETCoreApp</c>,
    /// or <see langword="null"/> when the property is empty.
    /// </summary>
    public required string? TargetFrameworkIdentifier { get; init; }

    /// <summary>
    /// Gets the value of the <c>TargetPlatformIdentifier</c> property, such as <c>Windows</c>,
    /// or <see langword="null"/> when the property is empty.
    /// </summary>
    /// <remarks>
    /// <para>The property is empty for a target framework of .NET 5 or later that names no platform, such as
    /// <c>net10.0</c>.</para>
    /// <para>For any other target framework that names no platform, MSBuild sets the property to <c>Windows</c>,
    /// as for <c>netstandard2.0</c>. A value of <c>Windows</c> therefore does not mean that the assembly needs
    /// Windows.</para>
    /// </remarks>
    public required string? TargetPlatformIdentifier { get; init; }

    /// <summary>
    /// Gets the absolute path of the assembly built for the target framework.
    /// </summary>
    public required string TargetPath { get; init; }

    /// <summary>
    /// Gets the absolute path of the XML documentation file next to the assembly,
    /// or <see langword="null"/> when the build generates no documentation file.
    /// </summary>
    public required string? DocumentationFile { get; init; }

    /// <summary>
    /// Gets the value of the <c>OutputType</c> property, such as <c>Exe</c>,
    /// or <see langword="null"/> when the property is empty.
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
