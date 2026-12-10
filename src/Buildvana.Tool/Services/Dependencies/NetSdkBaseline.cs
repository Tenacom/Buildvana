// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the version declaration of the .NET SDK in <c>global.json</c>.
/// </summary>
internal sealed record NetSdkBaseline
{
    /// <summary>Gets the version text, exactly as stated in <c>global.json</c>.</summary>
    public required string VersionText { get; init; }

    /// <summary>Gets whether <c>bv</c> manages the version, or the reason for an unmanaged version.</summary>
    public required VersionManagement Management { get; init; }

    /// <summary>
    /// Gets the version, if <see cref="VersionText"/> parses as a <see cref="NuGetVersion"/>; otherwise,
    /// <see langword="null"/>.
    /// </summary>
    public NuGetVersion? Version { get; init; }

    /// <summary>
    /// Gets the value of <c>sdk.allowPrerelease</c>, or <see langword="null"/> when <c>global.json</c> does
    /// not state it.
    /// </summary>
    public bool? AllowPrerelease { get; init; }

    /// <summary>
    /// Creates a .NET SDK baseline from a version text.
    /// </summary>
    /// <param name="versionText">The version text, as stated in <c>global.json</c>.</param>
    /// <param name="allowPrerelease">The value of <c>sdk.allowPrerelease</c>, or <see langword="null"/>.</param>
    /// <returns>The .NET SDK baseline.</returns>
    public static NetSdkBaseline Create(string versionText, bool? allowPrerelease)
    {
        var management = VersionTextReader.Read(versionText, out var version);
        return new NetSdkBaseline {
            VersionText = versionText,
            Management = management,
            Version = version,
            AllowPrerelease = allowPrerelease,
        };
    }
}
