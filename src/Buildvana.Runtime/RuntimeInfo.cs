// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Run-time information about the <c>bv</c> run a hook belongs to: the running version, how the run was
/// launched, the absolute paths of the run's well-known directories and configuration file, and the
/// resolved configuration itself. Shared by every hook's args.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record RuntimeInfo
{
    /// <summary>
    /// Gets the version of the running bv, in semantic version form without build metadata.
    /// </summary>
    public required string Version { get; init; }

    /// <summary>
    /// Gets the version of the bv that delegated the run to the version stated in the repository's tool
    /// manifest, or <see langword="null"/> when the run was not delegated.
    /// </summary>
    public string? DelegatingVersion { get; init; }

    /// <summary>
    /// Gets the absolute path of the home directory, without a trailing directory separator.
    /// This is also the working directory of hooks.
    /// </summary>
    public required string HomeDirectory { get; init; }

    /// <summary>
    /// Gets the absolute path of the directory containing the build artifacts.
    /// </summary>
    public required string ArtifactsDirectory { get; init; }

    /// <summary>
    /// Gets the absolute path of bv's scratch directory (<see cref="WellKnownPaths.ScratchDirectory"/>),
    /// where hooks can write temporary files without affecting working-tree change detection.
    /// </summary>
    public required string ScratchDirectory { get; init; }

    /// <summary>
    /// Gets the absolute path of the configuration file read by the run, or <see langword="null"/> when the
    /// home directory holds no <c>buildvana.jsonc</c> file.
    /// </summary>
    /// <remarks>
    /// <para>A hook that changes the configuration file, or adds it to the post-release commit, uses this path.
    /// A hook that reads a setting uses <see cref="Configuration"/> instead.</para>
    /// </remarks>
    public required string? ConfigFile { get; init; }

    /// <summary>
    /// Gets the resolved configuration of the run: every setting at its effective value, with the
    /// configuration file, the command line, and the built-in defaults already composed.
    /// </summary>
    /// <remarks>
    /// <para>This is a snapshot, taken when the args are written and embedded in every args file
    /// deliberately: args files can be re-run by hand after the fact, and a hook must see the settings of
    /// the run its args belong to, not whatever the configuration file happens to say by then.</para>
    /// </remarks>
    public required BuildvanaConfig Configuration { get; init; }
}
