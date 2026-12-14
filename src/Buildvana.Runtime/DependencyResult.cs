// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents what a run of <c>bv dependencies</c> made of one version declaration.
/// This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record DependencyResult
{
    /// <summary>
    /// Gets the package id, or <see langword="null"/> for the .NET SDK version stated in <c>global.json</c>.
    /// </summary>
    public string? Id { get; init; }

    /// <summary>
    /// Gets the path of the file that states the version, relative to the home directory, with forward slashes.
    /// </summary>
    public required string DeclaringFile { get; init; }

    /// <summary>
    /// Gets the version text stated in the file before the run.
    /// </summary>
    public required string CurrentVersion { get; init; }

    /// <summary>
    /// Gets the new version of the pin, or <see langword="null"/> when <see cref="State"/> is not
    /// <see cref="DependencyResultState.Updated"/>.
    /// </summary>
    public string? Target { get; init; }

    /// <summary>
    /// Gets what the run made of the version declaration.
    /// </summary>
    public required DependencyResultState State { get; init; }

    /// <summary>
    /// Gets the highest stable version available, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    /// <para>The value is also <see langword="null"/> when the run looked up no version, as for an unmanaged version.</para>
    /// <para>The policy may not allow this version.</para>
    /// </remarks>
    public string? LatestStable { get; init; }

    /// <summary>
    /// Gets the highest prerelease version above <see cref="LatestStable"/> available, or <see langword="null"/>
    /// for none.
    /// </summary>
    /// <remarks>
    /// <para>The value is also <see langword="null"/> when the run looked up no version, as for an unmanaged version.</para>
    /// <para>The policy may not allow this version.</para>
    /// </remarks>
    public string? LatestPreview { get; init; }

    /// <summary>
    /// Gets the policy of the version declaration, as a policy string such as <c>minor-</c>.
    /// </summary>
    /// <seealso cref="DependencyScopesConfig"/>
    public required string Policy { get; init; }
}
