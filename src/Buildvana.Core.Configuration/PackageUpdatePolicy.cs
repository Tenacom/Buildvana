// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Core.Configuration;

/// <summary>
/// Represents an update policy for a package, a .NET local tool, or an MSBuild project SDK.
/// </summary>
/// <param name="Kind">How far an automatic update may move a version.</param>
/// <param name="AllowPrerelease"><see langword="true"/> to allow a prerelease version as a target; otherwise,
/// <see langword="false"/>.</param>
public readonly record struct PackageUpdatePolicy(PackageUpdatePolicyKind Kind, bool AllowPrerelease)
{
    /// <summary>
    /// Converts a policy string to a policy.
    /// </summary>
    /// <param name="text">A <see cref="PackageUpdatePolicyKind"/> name in any case, optionally followed by <c>-</c> to
    /// allow prerelease versions.</param>
    /// <param name="result">When this method returns <see langword="true"/>, the policy; otherwise, the default
    /// policy, whose kind is <see cref="PackageUpdatePolicyKind.Disable"/>.</param>
    /// <returns><see langword="true"/> if <paramref name="text"/> is a policy string; otherwise,
    /// <see langword="false"/>.</returns>
    public static bool TryParse(string? text, out PackageUpdatePolicy result)
    {
        if (!UpdatePolicySyntax.TryParse<PackageUpdatePolicyKind>(text, out var kind, out var allowPrerelease))
        {
            result = default;
            return false;
        }

        result = new PackageUpdatePolicy(kind, allowPrerelease);
        return true;
    }

    /// <summary>
    /// Returns the policy string of this policy, such as <c>minor</c> or <c>minor-</c>.
    /// </summary>
    /// <returns>The policy string, in lower case.</returns>
    /// <remarks>
    /// <para>An undefined <see cref="Kind"/> gives a number. <see cref="TryParse"/> rejects a number.</para>
    /// </remarks>
    public override string ToString() => UpdatePolicySyntax.Format(Kind, AllowPrerelease);
}
