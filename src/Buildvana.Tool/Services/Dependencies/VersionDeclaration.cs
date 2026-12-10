// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// One pin of an id-shaped scope: a package, a .NET local tool, or an MSBuild project SDK, as the
/// repository states it.
/// </summary>
/// <remarks>
/// <para>A pin is what one file says about one id. The same package pinned in two files is two pins, each
/// governed on its own, and a package the same file states twice — once per target framework — is two pins
/// as well, told apart by their version text.</para>
/// <para>A family pin becomes an instance of this record only as the <c>bv</c> entry of a tool manifest below
/// the home directory, which is a tool pin like any other. Every other reader filters family ids out, so that
/// no later step can act on one: <c>bv self-update</c> moves them.</para>
/// </remarks>
internal sealed record VersionDeclaration
{
    /// <summary>Gets the scope the pin belongs to.</summary>
    public required DependencyScope Scope { get; init; }

    /// <summary>Gets the package id.</summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets the version text the declaring file states, with the whitespace around it removed. MSBuild
    /// carries the layout of a <c>&lt;Version&gt;</c> child element into the value it evaluates, and that
    /// whitespace belongs to the file rather than to the version.
    /// </summary>
    public required string VersionText { get; init; }

    /// <summary>Gets whether <c>bv</c> manages the pin, and what stops it when it does not.</summary>
    public required VersionManagement Management { get; init; }

    /// <summary>
    /// Gets the version, when <see cref="VersionText"/> states exactly one; otherwise,
    /// <see langword="null"/>. A pin can have a version and still be unmanaged, as one carrying
    /// <c>VersionOverride</c> metadata is.
    /// </summary>
    public NuGetVersion? Version { get; init; }

    /// <summary>
    /// Gets the path of the file that declares the pin, relative to the home directory, with forward
    /// slashes: what the report groups by, and what an update would edit.
    /// </summary>
    public required string DeclaringFile { get; init; }

    /// <summary>
    /// Gets the MSBuild item type the pin is declared as, or <see langword="null"/> for a pin that is not an
    /// MSBuild item.
    /// </summary>
    public string? ItemType { get; init; }

    /// <summary>
    /// Gets the policy the pin states for itself through <c>UpdatePolicy</c> metadata, or
    /// <see langword="null"/> when it states none. Only the <c>packages</c> scope has a carrier for it.
    /// </summary>
    public string? MetadataPolicy { get; init; }

    /// <summary>
    /// Gets the caption of the additional pin group the pin belongs to, or <see langword="null"/> for a pin
    /// that belongs to none.
    /// </summary>
    public string? GroupCaption { get; init; }

    /// <summary>
    /// Creates a pin, reading the version and what may be done with it out of the version text.
    /// </summary>
    /// <param name="scope">The scope the pin belongs to.</param>
    /// <param name="id">The package id.</param>
    /// <param name="versionText">The version text, as the declaring file states it. Its surrounding
    /// whitespace is removed here, once for every reader.</param>
    /// <param name="declaringFile">The path of the declaring file, relative to the home directory.</param>
    /// <returns>The pin.</returns>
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
