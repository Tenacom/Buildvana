// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using Buildvana.Core;
using Buildvana.Core.Configuration;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Runtime;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Selects the scopes of an invocation of <c>bv dependencies</c>, from <c>buildvana.jsonc</c> and the command line.
/// </summary>
internal static class DependencyScopeSelection
{
    /// <summary>
    /// Selects the scopes to manage.
    /// </summary>
    /// <param name="included">The scopes named by the options that select scopes, such as <c>--netsdk</c>.</param>
    /// <param name="excluded">The scopes named by the options that leave scopes out, such as <c>--no-netsdk</c>.</param>
    /// <param name="config">The dependency configuration of <c>buildvana.jsonc</c>.</param>
    /// <param name="reporter">The reporter for warnings.</param>
    /// <returns>The scopes to manage. The set may be empty.</returns>
    /// <exception cref="BuildFailedException">Both <paramref name="included"/> and <paramref name="excluded"/> hold
    /// a scope.</exception>
    /// <remarks>
    /// <para>A scope whose policy in <c>buildvana.jsonc</c> is <c>disable</c> is never selected. An option that
    /// selects such a scope gives a warning.</para>
    /// </remarks>
    public static IReadOnlySet<DependencyScope> Resolve(
        IReadOnlyList<DependencyScope> included,
        IReadOnlyList<DependencyScope> excluded,
        DependenciesConfig config,
        IReporter reporter)
    {
        Guard.IsNotNull(included);
        Guard.IsNotNull(excluded);
        Guard.IsNotNull(config);
        Guard.IsNotNull(reporter);
        if (included.Count > 0 && excluded.Count > 0)
        {
            throw new BuildFailedException(
                ExitCodes.Usage,
                "The options naming the scopes to manage and the options naming the scopes to leave out cannot be mixed.");
        }

        var managed = ManagedScopes(config);
        if (included.Count > 0)
        {
            return ApplyIncluded(included, managed, reporter);
        }

        foreach (var scope in excluded)
        {
            // Excluding a scope disabled in buildvana.jsonc needs no warning.
            _ = managed.Remove(scope);
        }

        return managed;
    }

    /// <summary>
    /// Narrows a selection of scopes to the arguments of <c>bv dependencies update</c>.
    /// </summary>
    /// <param name="selected">The selected scopes.</param>
    /// <param name="namesPackages"><see langword="true"/> if the command line names package ids; otherwise,
    /// <see langword="false"/>.</param>
    /// <param name="statesVersion"><see langword="true"/> if the command line states a version with <c>--to</c>;
    /// otherwise, <see langword="false"/>.</param>
    /// <returns><paramref name="selected"/> without the <c>netsdk</c> scope, if <paramref name="namesPackages"/> is
    /// <see langword="true"/>; otherwise, <paramref name="selected"/>.</returns>
    /// <exception cref="BuildFailedException">The command line states a version and names no package id, and
    /// <paramref name="selected"/> is not the <c>netsdk</c> scope alone.</exception>
    /// <remarks>
    /// <para>With no package id, a stated version is for the .NET SDK baseline.</para>
    /// </remarks>
    public static IReadOnlySet<DependencyScope> Narrow(IReadOnlySet<DependencyScope> selected, bool namesPackages, bool statesVersion)
    {
        Guard.IsNotNull(selected);
        if (namesPackages)
        {
            return selected.Where(static scope => scope != DependencyScope.NetSdk).ToHashSet();
        }

        const string message = "--to with no argument states the version of the .NET SDK, so that scope must be the only one "
            + "selected. Name a package id, or select the .NET SDK alone with --netsdk.";

        var isNetSdkOnly = selected.Count == 1 && selected.Contains(DependencyScope.NetSdk);
        if (statesVersion && !isNetSdkOnly)
        {
            throw new BuildFailedException(ExitCodes.Usage, message);
        }

        return selected;
    }

    private static HashSet<DependencyScope> ManagedScopes(DependenciesConfig config)
    {
        var scopes = new HashSet<DependencyScope>();
        AddIfManaged(scopes, DependencyScope.Sdks, config.Scopes.Sdks);
        AddIfManaged(scopes, DependencyScope.Tools, config.Scopes.Tools);
        AddIfManaged(scopes, DependencyScope.Packages, config.Scopes.Packages);
        if (NetSdkUpdatePolicy.TryParse(config.Scopes.NetSdk, out var netSdk) && netSdk.Kind != NetSdkUpdatePolicyKind.Disable)
        {
            _ = scopes.Add(DependencyScope.NetSdk);
        }

        return scopes;
    }

    private static void AddIfManaged(HashSet<DependencyScope> scopes, DependencyScope scope, string policy)
    {
        if (PackageUpdatePolicy.TryParse(policy, out var parsed) && parsed.Kind != PackageUpdatePolicyKind.Disable)
        {
            _ = scopes.Add(scope);
        }
    }

    // A flag does not enable a scope disabled in buildvana.jsonc.
    // The warning tells a disabled scope from a scope with no version declaration.
    private static HashSet<DependencyScope> ApplyIncluded(
        IReadOnlyList<DependencyScope> included,
        HashSet<DependencyScope> managed,
        IReporter reporter)
    {
        var selected = new HashSet<DependencyScope>();
        foreach (var scope in included)
        {
            if (managed.Contains(scope))
            {
                _ = selected.Add(scope);
            }
            else
            {
                reporter.Warning($"The {DependencyScopeNames.Of(scope)} scope is disabled by configuration and is not managed.");
            }
        }

        return selected;
    }
}
