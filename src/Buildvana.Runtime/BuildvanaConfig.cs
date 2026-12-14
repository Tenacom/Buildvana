// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the configuration of a run of <c>bv</c>. This class cannot be inherited.
/// </summary>
/// <remarks>
/// <para>A hook gets the configuration of its run from <see cref="RuntimeInfo.Configuration"/>.</para>
/// <para>Do not deserialize <c>buildvana.jsonc</c> into this type, because the file and the type differ in shape.</para>
/// </remarks>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record BuildvanaConfig
{
    /// <summary>
    /// Gets the settings of the repository that <c>bv release</c> publishes to.
    /// </summary>
    public RepositoryConfig Repository { get; init; } = new();

    /// <summary>
    /// Gets the settings of the releases of the repository.
    /// </summary>
    public ReleaseConfig Release { get; init; } = new();

    /// <summary>
    /// Gets the settings of the version computation.
    /// </summary>
    public VersioningConfig Versioning { get; init; } = new();

    /// <summary>
    /// Gets the settings of the <c>dotnet</c> commands that <c>bv</c> runs.
    /// </summary>
    [JsonPropertyName("dotnet")]
    public DotNetConfig DotNet { get; init; } = new();

    /// <summary>
    /// Gets the settings of the NuGet feeds that <c>bv release</c> pushes packages to.
    /// </summary>
    [JsonPropertyName("nuget")]
    public NuGetConfig NuGet { get; init; } = new();

    /// <summary>
    /// Gets the settings of each kind of Git host.
    /// </summary>
    public HostsConfig Hosts { get; init; } = new();

    /// <summary>
    /// Gets the settings of the commits of <c>bv release</c>.
    /// </summary>
    public GitConfig Git { get; init; } = new();

    /// <summary>
    /// Gets the settings of <c>bv dependencies</c>.
    /// </summary>
    public DependenciesConfig Dependencies { get; init; } = new();

    /// <summary>
    /// Gets the settings of the documentation site.
    /// </summary>
    public DocumentationConfig Documentation { get; init; } = new();

    /// <summary>
    /// Gets the gitignore-syntax patterns of the file-based apps of the repository.
    /// </summary>
    /// <value>
    /// <para>The patterns, relative to the home directory.</para>
    /// <para>A <c>.cs</c> file is a file-based app when the patterns select it.</para>
    /// </value>
    /// <remarks>
    /// <para>The last pattern always selects the directory of the hooks, so every hook is a file-based app.</para>
    /// </remarks>
    public IReadOnlyList<string> FileBasedApps { get; init; } = [WellKnownPaths.HooksDirectory + "/"];
}
