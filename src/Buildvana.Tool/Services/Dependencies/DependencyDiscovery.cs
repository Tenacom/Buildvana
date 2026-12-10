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
/// Reads everything a repository pins, in the scopes an invocation selected.
/// </summary>
/// <remarks>
/// <para>Every reader answers for one kind of file, and this is where their answers meet. A scope that was
/// not selected costs nothing: the <c>packages</c> scope alone spawns MSBuild, and it does so only when it
/// is selected.</para>
/// <para>Nothing here resolves anything against a package source. What a repository states about itself is
/// readable offline, and <c>bv dependencies show</c> asks for no more than that.</para>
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
    /// Reads the pins of the selected scopes.
    /// </summary>
    /// <param name="scopes">The scopes to read.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates any spawned process.</param>
    /// <returns>What the repository pins.</returns>
    /// <exception cref="BuildFailedException">A file could not be read, or MSBuild could not evaluate the
    /// solution.</exception>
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

    // An additional group may name a file the solution's own evaluation already reached, and a pin found
    // twice is one pin: the group's policy does not apply to what the packages scope already manages.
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
        // The solution is read only when the packages scope is selected: a repository with no solution file
        // still has a global.json and a tool manifest, and `bv dependencies --netsdk` must work in it.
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
