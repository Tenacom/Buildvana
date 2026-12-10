// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.Dependencies;
using Buildvana.Tool.Services.Solution;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Reads the version declarations of a repository in the selected scopes.
/// </summary>
/// <remarks>
/// <para>Only the <c>packages</c> scope runs MSBuild and needs a solution file.</para>
/// <para>The class resolves no version against a package source.</para>
/// </remarks>
internal sealed class DependencyDiscovery(
    Lazy<SolutionContext> solution,
    GlobalJsonDeclarationReader globalJson,
    ToolDeclarationReader tools,
    DirectiveDeclarationReader directives,
    SolutionPackageItemReader solutionItems,
    PackageDeclarationReader packages,
    AdditionalGroupDeclarationReader groups)
{
    /// <summary>
    /// Asynchronously reads the version declarations in a set of scopes.
    /// </summary>
    /// <param name="scopes">The scopes to read.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates any spawned process.</param>
    /// <returns>The version declarations of the repository in <paramref name="scopes"/>.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>A file could not be read or parsed.</para>
    /// <para>- or -</para>
    /// <para>MSBuild could not evaluate the solution, or a file of an additional package group.</para>
    /// <para>- or -</para>
    /// <para>A tool manifest is in a <c>.config</c> directory.</para>
    /// </exception>
    public async Task<DependencyInventory> DiscoverAsync(
        IReadOnlySet<DependencyScope> scopes,
        CancellationToken cancellationToken = default)
    {
        Guard.IsNotNull(scopes);
        var wantsSdks = scopes.Contains(DependencyScope.Sdks);
        var wantsPackages = scopes.Contains(DependencyScope.Packages);
        var globalJsonDeclarations = scopes.Contains(DependencyScope.NetSdk) || wantsSdks
            ? globalJson.Read()
            : new GlobalJsonDeclarations(null, []);

        // One scan of the repository's file-based apps answers for both scopes that read directives.
        var directiveDeclarations = wantsSdks || wantsPackages ? directives.Read() : DirectiveDeclarations.None;
        var packageScope = wantsPackages
            ? await ReadPackagesAsync(directiveDeclarations.Declarations, cancellationToken).ConfigureAwait(false)
            : ([], []);

        return new DependencyInventory {
            NetSdk = scopes.Contains(DependencyScope.NetSdk) ? globalJsonDeclarations.NetSdk : null,
            Sdks = wantsSdks ? [.. globalJsonDeclarations.Sdks, .. OfScope(directiveDeclarations.Declarations, DependencyScope.Sdks)] : [],
            Tools = scopes.Contains(DependencyScope.Tools) ? tools.Read() : [],
            Packages = packageScope.Declarations,
            DirectiveReferences = wantsPackages ? directiveDeclarations.References : [],
            Evaluations = packageScope.Evaluations,
        };
    }

    private static IEnumerable<VersionDeclaration> OfScope(
        IReadOnlyList<VersionDeclaration> declarations,
        DependencyScope scope)
        => declarations.Where(declaration => declaration.Scope == scope);

    // An additional package group may name a file that the evaluation of the solution already read.
    // The version declarations read from the solution win, and the policy of the group does not apply to them.
    private static IEnumerable<VersionDeclaration> WithoutDuplicates(
        IReadOnlyList<VersionDeclaration> groupDeclarations,
        IReadOnlyList<VersionDeclaration> solutionDeclarations)
    {
        var known = new HashSet<(string DeclaringFile, string Id)>();
        foreach (var declaration in solutionDeclarations)
        {
            _ = known.Add((declaration.DeclaringFile, declaration.Id.ToUpperInvariant()));
        }

        return groupDeclarations.Where(declaration => !known.Contains((declaration.DeclaringFile, declaration.Id.ToUpperInvariant())));
    }

    private async Task<(IReadOnlyList<VersionDeclaration> Declarations, IReadOnlyList<PackageItemDump> Evaluations)> ReadPackagesAsync(
        IReadOnlyList<VersionDeclaration> directiveDeclarations,
        CancellationToken cancellationToken)
    {
        // The solution is read here alone, because `bv dependencies --netsdk` must work without a solution file.
        var dumps = await solutionItems.ReadAsync(solution.Value, cancellationToken).ConfigureAwait(false);
        var solutionDeclarations = packages.Read(dumps);
        var groupDeclarations = await groups.ReadAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<VersionDeclaration> declarations = [
            .. solutionDeclarations,
            .. WithoutDuplicates(groupDeclarations, solutionDeclarations),
            .. OfScope(directiveDeclarations, DependencyScope.Packages),
        ];

        return (declarations, dumps);
    }
}
