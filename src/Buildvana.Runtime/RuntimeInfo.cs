// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the facts about the run of <c>bv</c> that started a hook. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record RuntimeInfo
{
    /// <summary>
    /// Gets the version of the <c>bv</c> that started the hook, without build metadata.
    /// </summary>
    public required string Version { get; init; }

    /// <summary>
    /// Gets the version of the <c>bv</c> that delegated the run to the local <c>bv</c>,
    /// or <see langword="null"/> when the run was not delegated.
    /// </summary>
    public string? DelegatingVersion { get; init; }

    /// <summary>
    /// Gets the absolute path of the home directory, without a trailing separator.
    /// </summary>
    public required string HomeDirectory { get; init; }

    /// <summary>
    /// Gets the absolute path of the directory of the build artifacts.
    /// </summary>
    public required string ArtifactsDirectory { get; init; }

    /// <summary>
    /// Gets the absolute path of the scratch directory of <c>bv</c>.
    /// </summary>
    /// <seealso cref="WellKnownPaths.ScratchDirectory"/>
    public required string ScratchDirectory { get; init; }

    /// <summary>
    /// Gets the absolute path of <c>buildvana.jsonc</c> in the home directory,
    /// or <see langword="null"/> when the home directory has no such file.
    /// </summary>
    /// <seealso cref="Configuration"/>
    public required string? ConfigFile { get; init; }

    /// <summary>
    /// Gets the configuration of the run, with every setting at its effective value.
    /// </summary>
    /// <remarks>
    /// <para>A value stated on the command line of <c>bv</c> overrides <c>buildvana.jsonc</c>.</para>
    /// <para>A setting stated in neither place has its default value.</para>
    /// <para>The value is a copy taken by <c>bv</c> at the start of the run.
    /// A change to <c>buildvana.jsonc</c> after that does not show in the value.</para>
    /// </remarks>
    public required BuildvanaConfig Configuration { get; init; }
}
