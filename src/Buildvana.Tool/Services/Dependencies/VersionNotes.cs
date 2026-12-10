// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.Configuration;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Says in words what a reader must know about a pin beyond its version and its policy.
/// </summary>
/// <remarks>
/// <para>Every command says these things the same way. <c>show</c> states them offline and <c>update</c>
/// states them beside a target, so the words live here rather than in either report.</para>
/// </remarks>
internal static class VersionNotes
{
    /// <summary>
    /// The note of a pin whose version the sources know and have delisted.
    /// </summary>
    public const string Delisted = "Delisted version.";

    /// <summary>
    /// The note of a pin whose version is a prerelease under a policy that takes only stable versions.
    /// </summary>
    public const string PrereleaseNotAllowed = "Prerelease version, not allowed by update policy.";

    /// <summary>
    /// The note of the .NET SDK baseline whose <c>allowPrerelease</c> setting disagrees with the policy.
    /// </summary>
    public const string AllowPrereleaseMismatch = "allowPrerelease does not match update policy.";

    /// <summary>
    /// Says what a reader must know about a pin of an id-shaped scope.
    /// </summary>
    /// <param name="declaration">The pin.</param>
    /// <param name="policy">The pin's effective policy.</param>
    /// <returns>The note, or an empty string when the pin calls for none.</returns>
    /// <remarks>
    /// <para>A pin <c>bv</c> does not manage calls for none: its line states the reason, from
    /// <see cref="Unmanaged"/>.</para>
    /// </remarks>
    public static string For(VersionDeclaration declaration, PackageUpdatePolicy policy)
        => declaration.Management == VersionManagement.Managed ? ForVersion(declaration.Version, policy) : string.Empty;

    /// <summary>
    /// Says what a reader must know about a version a run states for a pin <c>bv</c> manages.
    /// </summary>
    /// <param name="version">The version, or <see langword="null"/> when there is none.</param>
    /// <param name="policy">The pin's effective policy.</param>
    /// <returns>The note, or an empty string when the version calls for none.</returns>
    /// <remarks>
    /// <para>A run that states a version of its own overrules the policy, and the note is then about the
    /// version the file ends up holding, rather than the one it held.</para>
    /// </remarks>
    public static string ForVersion(NuGetVersion? version, PackageUpdatePolicy policy)
        => version is { IsPrerelease: true } && !policy.AllowPrerelease ? PrereleaseNotAllowed : string.Empty;

    /// <summary>
    /// Says what a reader must know about the .NET SDK baseline.
    /// </summary>
    /// <param name="baseline">The pin.</param>
    /// <param name="policy">The scope's policy.</param>
    /// <returns>The note, or an empty string when the pin calls for none.</returns>
    /// <remarks>
    /// <para>The <c>allowPrerelease</c> setting is derived state: it must say what the policy says, and an
    /// apply run writes it. A disagreement is worth a word of its own, since nothing else shows it.</para>
    /// <para>A pin <c>bv</c> does not manage calls for none: its line states the reason, from
    /// <see cref="Unmanaged"/>.</para>
    /// </remarks>
    public static string ForNetSdk(NetSdkBaseline baseline, NetSdkUpdatePolicy policy)
    {
        var disagrees = baseline.Management == VersionManagement.Managed && baseline.AllowPrerelease != policy.AllowPrerelease;
        return disagrees ? AllowPrereleaseMismatch : string.Empty;
    }

    /// <summary>
    /// Says what a run writes to the <c>allowPrerelease</c> setting of the .NET SDK baseline.
    /// </summary>
    /// <param name="policy">The scope's policy.</param>
    /// <param name="applied"><see langword="true"/> to state the write as done; otherwise, <see langword="false"/>.</param>
    /// <returns>The note.</returns>
    public static string AllowPrereleaseSet(NetSdkUpdatePolicy policy, bool applied)
    {
        var value = policy.AllowPrerelease ? "true" : "false";
        return applied
            ? $"allowPrerelease set to {value} to match update policy."
            : $"allowPrerelease would be set to {value} to match update policy.";
    }

    /// <summary>
    /// Names the state of a version that <c>bv</c> does not manage.
    /// </summary>
    /// <param name="management">What the pin's version text makes of it.</param>
    /// <returns>The reason, or an empty string for a pin <c>bv</c> manages.</returns>
    /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="management"/> is not a valid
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
            _ => ThrowHelper.ThrowArgumentOutOfRangeException<string>(nameof(management), management, "Unknown pin management."),
        };
}
