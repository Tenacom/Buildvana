// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using Buildvana.Core;
using Buildvana.Core.HomeDirectory;
using Buildvana.Runtime;
using Buildvana.Tool.Utilities;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Reads the <c>#:package</c> and <c>#:sdk</c> directives of the file-based apps in a repository.
/// </summary>
/// <remarks>
/// <para>The reader looks at the file-based apps matched by the <c>fileBasedApps</c> patterns of
/// <c>buildvana.jsonc</c>.</para>
/// </remarks>
internal sealed class DirectiveDeclarationReader(IHomeDirectoryProvider home, BuildvanaConfig config)
{
    /// <summary>
    /// Reads the directives of the file-based apps.
    /// </summary>
    /// <returns>The version declarations, and the package ids of the <c>#:package</c> directives without a
    /// version, in the order of <see cref="RepositoryFiles"/>. Neither list holds the id of a Buildvana
    /// package.</returns>
    /// <exception cref="BuildFailedException">A directory or file could not be read.</exception>
    public DirectiveDeclarations Read()
    {
        Guard.IsNotNull(config);
        var scope = FileBasedAppScope.Parse(config.FileBasedApps);
        var declarations = new List<VersionDeclaration>();
        var references = new List<string>();
        var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var relativePath in RepositoryFiles.CreateFinder(home).GetFiles())
        {
            if (!scope.Contains(relativePath))
            {
                continue;
            }

            foreach (var directive in AppDirectiveEditor.ReadDirectives(home.GetFullPath(relativePath)))
            {
                // bv self-update moves the directives of a Buildvana package, with or without a version.
                if (BuildvanaFamily.Contains(directive.Id))
                {
                    continue;
                }

                if (directive.VersionText is { } versionText)
                {
                    declarations.Add(VersionDeclaration.Create(ScopeOf(directive.Kind), directive.Id, versionText, relativePath));
                }
                else if (directive.Kind == AppDirectiveKind.Package && named.Add(directive.Id))
                {
                    references.Add(directive.Id);
                }
            }
        }

        return new DirectiveDeclarations(declarations, references);
    }

    private static DependencyScope ScopeOf(AppDirectiveKind kind)
        => kind == AppDirectiveKind.Sdk ? DependencyScope.Sdks : DependencyScope.Packages;
}
