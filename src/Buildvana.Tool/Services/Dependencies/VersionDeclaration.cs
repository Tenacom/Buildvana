// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents a version declaration of a package, a .NET local tool, or an MSBuild project SDK.
/// </summary>
/// <remarks>
/// <para>An instance holds what one file states for one id. A package declared in two files gives two
/// instances. A file may also state one id at two versions, such as one per target framework. Each version
/// text then gives an instance of its own.</para>
/// <para>An instance has the id of a Buildvana package only when it comes from a tool manifest in a
/// subdirectory of the home directory.</para>
/// </remarks>
internal sealed record VersionDeclaration
{
    /// <summary>Gets the scope of the version declaration.</summary>
    public required DependencyScope Scope { get; init; }

    /// <summary>Gets the package id.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the version text stated in the declaring file, with the whitespace around it removed.</summary>
    public required string VersionText { get; init; }

    /// <summary>Gets whether <c>bv</c> manages the version, or the reason for an unmanaged version.</summary>
    public required VersionManagement Management { get; init; }

    /// <summary>
    /// Gets the version, if <see cref="VersionText"/> parses as a <see cref="NuGetVersion"/>; otherwise,
    /// <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// <para>An unmanaged version may have a version too, such as one with <c>VersionOverride</c> metadata.
    /// Check <see cref="Management"/> to find a pin.</para>
    /// </remarks>
    public NuGetVersion? Version { get; init; }

    /// <summary>
    /// Gets the path of the declaring file, relative to the home directory, with forward slashes.
    /// </summary>
    public required string DeclaringFile { get; init; }

    /// <summary>
    /// Gets the MSBuild item type of the version declaration, or <see langword="null"/> for a version
    /// declaration that is not an MSBuild item.
    /// </summary>
    public string? ItemType { get; init; }

    /// <summary>
    /// Gets the policy stated in the <c>UpdatePolicy</c> metadata of the item, or <see langword="null"/> when
    /// none is stated.
    /// </summary>
    public string? MetadataPolicy { get; init; }

    /// <summary>
    /// Gets the caption of the additional package group that holds the version declaration, or
    /// <see langword="null"/> for none.
    /// </summary>
    public string? GroupCaption { get; init; }

    /// <summary>
    /// Creates a version declaration from a version text.
    /// </summary>
    /// <param name="scope">The scope of the version declaration.</param>
    /// <param name="id">The package id.</param>
    /// <param name="versionText">The version text, as stated in the declaring file.</param>
    /// <param name="declaringFile">The path of the declaring file, relative to the home directory.</param>
    /// <returns>The version declaration, with a <see cref="Management"/> read from the version text
    /// alone.</returns>
    public static VersionDeclaration Create(DependencyScope scope, string id, string versionText, string declaringFile)
    {
        var management = VersionTextReader.Read(versionText, out var version);
        return new VersionDeclaration {
            Scope = scope,
            Id = id,
            VersionText = versionText.Trim(),
            Management = management,
            Version = version,
            DeclaringFile = declaringFile,
        };
    }
}
