// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using Buildvana.Core;
using Buildvana.Core.Configuration;
using Buildvana.Runtime;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Resolves the effective policy of a version declaration.
/// </summary>
/// <remarks>
/// <para>The first policy found wins, in this order: the <c>UpdatePolicy</c> metadata of the item, the first
/// matching pattern of <c>dependencies.policies</c>, the policy of the additional package group, and the policy
/// of the scope.</para>
/// </remarks>
internal sealed class EffectivePolicyResolver
{
    private readonly DependenciesConfig _config;
    private readonly Dictionary<string, string> _groupPolicies = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="EffectivePolicyResolver"/> class.
    /// </summary>
    /// <param name="config">The dependency configuration of <c>buildvana.jsonc</c>.</param>
    public EffectivePolicyResolver(DependenciesConfig config)
    {
        Guard.IsNotNull(config);
        _config = config;
        foreach (var group in config.AdditionalPackages)
        {
            _groupPolicies[group.Caption] = group.Policy;
        }
    }

    /// <summary>
    /// Resolves the effective policy of a version declaration of the <c>sdks</c>, <c>tools</c>, or <c>packages</c>
    /// scope.
    /// </summary>
    /// <param name="declaration">The version declaration.</param>
    /// <returns>The effective policy.</returns>
    /// <exception cref="BuildFailedException">The <c>UpdatePolicy</c> metadata of <paramref name="declaration"/> is
    /// not a policy string.</exception>
    public PackageUpdatePolicy Resolve(VersionDeclaration declaration)
    {
        Guard.IsNotNull(declaration);
        if (declaration.MetadataPolicy is { } metadataPolicy)
        {
            // The schema validates the policy strings of buildvana.jsonc, and nothing validates UpdatePolicy
            // metadata before this point.
            return PackageUpdatePolicy.TryParse(metadataPolicy, out var stated)
                ? stated
                : throw new BuildFailedException(
                    $"'{metadataPolicy}' is not an update policy. {declaration.Id} states it as UpdatePolicy metadata in {declaration.DeclaringFile}.");
        }

        return Parse(MatchingPattern(declaration.Id) ?? GroupPolicy(declaration) ?? ScopeDefault(declaration.Scope));
    }

    /// <summary>
    /// Resolves the effective policy of a package with no version declaration, such as a transitive dependency.
    /// </summary>
    /// <param name="packageId">The package id.</param>
    /// <returns>The policy of the first matching pattern of <c>dependencies.policies</c>, or the policy of the
    /// <c>packages</c> scope.</returns>
    public PackageUpdatePolicy ResolveTransitive(string packageId)
    {
        Guard.IsNotNullOrWhiteSpace(packageId);
        return Parse(MatchingPattern(packageId) ?? _config.Scopes.Packages);
    }

    /// <summary>
    /// Resolves the update policy of the .NET SDK baseline.
    /// </summary>
    /// <returns>The policy of the <c>netsdk</c> scope.</returns>
    public NetSdkUpdatePolicy ResolveNetSdk()
    {
        // The schema accepts only policy strings, so the parse succeeds.
        _ = NetSdkUpdatePolicy.TryParse(_config.Scopes.NetSdk, out var policy);
        return policy;
    }

    // The schema accepts only policy strings, so the parse succeeds.
    private static PackageUpdatePolicy Parse(string text)
    {
        _ = PackageUpdatePolicy.TryParse(text, out var policy);
        return policy;
    }

    private string? MatchingPattern(string id)
    {
        foreach (var rule in _config.Policies)
        {
            if (PackageIdPattern.Matches(rule.Pattern, id))
            {
                return rule.Policy;
            }
        }

        return null;
    }

    private string? GroupPolicy(VersionDeclaration declaration)
        => declaration.GroupCaption is { } caption && _groupPolicies.TryGetValue(caption, out var policy) ? policy : null;

    private string ScopeDefault(DependencyScope scope)
        => scope switch {
            DependencyScope.Sdks => _config.Scopes.Sdks,
            DependencyScope.Tools => _config.Scopes.Tools,
            _ => _config.Scopes.Packages,
        };
}
