// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using Buildvana.Core.Json.Schema;
using JetBrains.Annotations;

namespace Buildvana.Core.Configuration;

/// <summary>
/// Represents the wire model of a <c>buildvana.jsonc</c> file.
/// </summary>
/// <remarks>
/// <para>A <see langword="null"/> member is a member not stated in the file. This type applies no default
/// value, so a <see langword="null"/> member says nothing about the effective setting.</para>
/// <para>A <c>required</c> member has a type that is not nullable, because the file always states it. The
/// schema rejects a file that omits such a member, and a file that states it as <c>null</c>.</para>
/// </remarks>
[JsonSchemaTitle("Buildvana configuration")]
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record BuildvanaJsonConfig
{
    /// <summary>
    /// Represents the name of the configuration file.
    /// </summary>
    public const string FileName = "buildvana.jsonc";

    /// <summary>Gets the URI of the JSON schema describing this file.</summary>
    /// <remarks>
    /// <para>This member exists only so that a <c>$schema</c> reference does not trip unmapped-member rejection;
    /// it carries no configuration meaning and — being wire-only — has no domain counterpart, so it opts out
    /// of default annotation.</para>
    /// </remarks>
    [JsonPropertyName("$schema")]
    [JsonSchemaNoDefault]
    [JsonSchemaExample("\"https://raw.githubusercontent.com/Tenacom/Buildvana/main/schemas/buildvana.schema.json\"")]
    [Description("URI of the JSON schema describing this file. Point it at the tag of the bv version you use.")]
    public string? Schema { get; init; }

    /// <summary>Gets the <c>repository</c> section.</summary>
    [Description("The repository that releases go to.")]
    public RepositoryJsonConfig? Repository { get; init; }

    /// <summary>Gets the <c>release</c> section.</summary>
    [Description("Configuration for the bv release workflow.")]
    public ReleaseJsonConfig? Release { get; init; }

    /// <summary>Gets the <c>versioning</c> section.</summary>
    [Description("Configuration for version computation.")]
    public VersioningJsonConfig? Versioning { get; init; }

    /// <summary>Gets the <c>dotnet</c> section.</summary>
    [JsonPropertyName("dotnet")]
    [Description("Configuration for invocations of the dotnet CLI.")]
    public DotNetJsonConfig? DotNet { get; init; }

    /// <summary>Gets the <c>nuget</c> section.</summary>
    [JsonPropertyName("nuget")]
    [Description("Configuration for NuGet package publishing.")]
    public NuGetJsonConfig? NuGet { get; init; }

    /// <summary>Gets the <c>hosts</c> section.</summary>
    [Description("Configuration for each kind of Git host.")]
    public HostsJsonConfig? Hosts { get; init; }

    /// <summary>Gets the <c>git</c> section.</summary>
    [Description("Configuration for Git-related behavior.")]
    public GitJsonConfig? Git { get; init; }

    /// <summary>Gets the <c>dependencies</c> section.</summary>
    [Description("Configuration for dependency management.")]
    public DependenciesJsonConfig? Dependencies { get; init; }

    /// <summary>Gets the <c>documentation</c> section.</summary>
    [Description("Configuration for the documentation site.")]
    public DocumentationJsonConfig? Documentation { get; init; }

    /// <summary>Gets the <c>fileBasedApps</c> patterns.</summary>
    [JsonSchemaExample("""["/tools/"]""")]
    [Description("Gitignore-syntax patterns naming the repository's file-based C# apps.")]
    [JsonSchemaNoDefault] // The stated patterns add to the built-in scope; a default would read as replacing it.
    public IReadOnlyList<string>? FileBasedApps { get; init; }
}
