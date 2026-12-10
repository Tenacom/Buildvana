// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.Configuration;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Provides the notes written beside a version declaration in the reports of <c>bv dependencies</c>.
/// </summary>
internal static class VersionNotes
{
    /// <summary>
    /// The note for a pin at a delisted version.
    /// </summary>
    public const string Delisted = "Delisted version.";

    /// <summary>
    /// The note for a prerelease version under a policy that allows stable versions alone.
    /// </summary>
    public const string PrereleaseNotAllowed = "Prerelease version, not allowed by update policy.";

    /// <summary>
    /// The note for a .NET SDK baseline whose <c>allowPrerelease</c> setting disagrees with the policy.
    /// </summary>
    public const string AllowPrereleaseMismatch = "allowPrerelease does not match update policy.";

    /// <summary>
    /// Returns the note for a version declaration.
    /// </summary>
    /// <param name="declaration">The version declaration.</param>
    /// <param name="policy">The effective policy of the version declaration.</param>
    /// <returns>The note, or an empty string when the version declaration needs none.</returns>
    /// <remarks>
    /// <para>An unmanaged version needs no note. Call <see cref="Unmanaged"/> for its reason.</para>
    /// </remarks>
    public static string For(VersionDeclaration declaration, PackageUpdatePolicy policy)
        => declaration.Management == VersionManagement.Managed ? ForVersion(declaration.Version, policy) : string.Empty;

    /// <summary>
    /// Returns the note for a version of a pin.
    /// </summary>
    /// <param name="version">The version, or <see langword="null"/> when there is none.</param>
    /// <param name="policy">The effective policy of the pin.</param>
    /// <returns>The note, or an empty string when the version needs none.</returns>
    public static string ForVersion(NuGetVersion? version, PackageUpdatePolicy policy)
        => version is { IsPrerelease: true } && !policy.AllowPrerelease ? PrereleaseNotAllowed : string.Empty;

    /// <summary>
    /// Returns the note for the .NET SDK baseline.
    /// </summary>
    /// <param name="baseline">The .NET SDK baseline.</param>
    /// <param name="policy">The policy of the <c>netsdk</c> scope.</param>
    /// <returns>The note, or an empty string when the .NET SDK baseline needs none.</returns>
    /// <remarks>
    /// <para>An unmanaged version needs no note. Call <see cref="Unmanaged"/> for its reason.</para>
    /// </remarks>
    public static string ForNetSdk(NetSdkBaseline baseline, NetSdkUpdatePolicy policy)
    {
        var disagrees = baseline.Management == VersionManagement.Managed && baseline.AllowPrerelease != policy.AllowPrerelease;
        return disagrees ? AllowPrereleaseMismatch : string.Empty;
    }

    /// <summary>
    /// Returns the note for a change of the <c>allowPrerelease</c> setting of the .NET SDK baseline.
    /// </summary>
    /// <param name="policy">The policy of the <c>netsdk</c> scope.</param>
    /// <param name="applied"><see langword="true"/> to describe the change as done; otherwise,
    /// <see langword="false"/>.</param>
    /// <returns>The note.</returns>
    public static string AllowPrereleaseSet(NetSdkUpdatePolicy policy, bool applied)
    {
        var value = policy.AllowPrerelease ? "true" : "false";
        return applied
            ? $"allowPrerelease set to {value} to match update policy."
            : $"allowPrerelease would be set to {value} to match update policy.";
    }

    /// <summary>
    /// Returns the reason for an unmanaged version.
    /// </summary>
    /// <param name="management">The management of the version declaration.</param>
    /// <returns>The reason, or an empty string for <see cref="VersionManagement.Managed"/>.</returns>
    /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="management"/> is not a defined
    /// <see cref="VersionManagement"/> value.</exception>
    public static string Unmanaged(VersionManagement management)
        => management switch {
            VersionManagement.Managed => string.Empty,
            VersionManagement.BracketExactVersion => "exact version match",
            VersionManagement.VersionRange => "version range",
            VersionManagement.FloatingVersion => "floating version",
            VersionManagement.UnreadableVersion => "not a version",
            VersionManagement.VersionOverride => "VersionOverride",
            VersionManagement.IndirectVersion => "not a literal",
            VersionManagement.UnknownOrigin => "unknown origin",
            _ => ThrowHelper.ThrowArgumentOutOfRangeException<string>(nameof(management), management, "Unknown version management."),
        };
}
