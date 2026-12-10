// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Dependencies;
using Buildvana.Core.HomeDirectory;
using Buildvana.Tool.Utilities;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Reads the version declarations of the <c>packages</c> scope from package item dumps.
/// </summary>
/// <remarks>
/// <para>The reader gives one version declaration for each declaring file, item type, id, and version text.
/// An item evaluated in ten projects thus gives one version declaration.</para>
/// <para>An item gives no version declaration in these cases:</para>
/// <list type="bullet">
/// <item><description>it has <c>IsImplicitlyDefined</c> metadata set to <c>true</c>;</description></item>
/// <item><description>it has neither <c>Version</c> nor <c>VersionOverride</c> metadata;</description></item>
/// <item><description>it has the id of a Buildvana package;</description></item>
/// <item><description>its declaring file is outside the home directory.</description></item>
/// </list>
/// </remarks>
internal sealed class PackageDeclarationReader(IHomeDirectoryProvider home, IReporter reporter)
{
    private readonly VersionDeclarationIndex _declarations = new(home, PackageItemTypes.BuiltIn);

    /// <summary>
    /// Reads the version declarations of the <c>packages</c> scope from package item dumps.
    /// </summary>
    /// <param name="dumps">The package item dumps, one per evaluation.</param>
    /// <returns>The version declarations, ordered by declaring file and then by id.</returns>
    /// <exception cref="BuildFailedException">A declaring file could not be read.</exception>
    public IReadOnlyList<VersionDeclaration> Read(IReadOnlyList<PackageItemDump> dumps)
    {
        Guard.IsNotNull(dumps);

        // The version text tells apart two declarations of one id with different target framework conditions.
        var declarations = new Dictionary<(string DeclaringFile, string ItemType, string Id, string VersionText), VersionDeclaration>();
        var outsideHome = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in dumps.SelectMany(static dump => dump.Items))
        {
            AddDeclaration(declarations, outsideHome, item);
        }

        ReportItemsOutsideHome(outsideHome);
        return [
            .. declarations.Values.OrderBy(static declaration => declaration.DeclaringFile, StringComparer.Ordinal)
                .ThenBy(static declaration => declaration.Id, StringComparer.OrdinalIgnoreCase),
        ];
    }

    // A file outside the home directory is not the repository's to edit.
    // Examples are a Directory.Packages.props above the home directory, and a file that a package brings.
    // The message is a detail, because the default report is about what the repository can act on.
    private void ReportItemsOutsideHome(HashSet<string> files)
    {
        foreach (var file in files.Order(StringComparer.Ordinal))
        {
            reporter.Detail($"Package items declared in '{file}' are outside the repository and are left alone.");
        }
    }

    private void AddDeclaration(
        Dictionary<(string DeclaringFile, string ItemType, string Id, string VersionText), VersionDeclaration> declarations,
        HashSet<string> outsideHome,
        DumpedPackageItem item)
    {
        if (item.IsImplicitlyDefined || BuildvanaFamily.Contains(item.Id))
        {
            return;
        }

        // A reference under central package management has no version of its own, so it declares nothing.
        // A reference with VersionOverride declares an unmanaged version.
        var versionOverride = EvaluatedMetadata.Stated(item.VersionOverride);
        var versionText = EvaluatedMetadata.Stated(item.Version) ?? versionOverride;
        if (versionText is null)
        {
            return;
        }

        if (!home.TryGetRelativePath(item.DefiningProjectFullPath, out var declaringFile))
        {
            _ = outsideHome.Add(item.DefiningProjectFullPath);
            return;
        }

        var key = (declaringFile, item.ItemType, item.Id, versionText);
        if (declarations.ContainsKey(key))
        {
            return;
        }

        var declaration = VersionDeclaration.Create(DependencyScope.Packages, item.Id, versionText, declaringFile) with {
            ItemType = item.ItemType,
            MetadataPolicy = EvaluatedMetadata.Stated(item.UpdatePolicy),
        };

        declarations.Add(key, ClassifyDeclaration(declaration, item.ItemType, versionOverride is not null));
    }

    private VersionDeclaration ClassifyDeclaration(VersionDeclaration declaration, string itemType, bool statesVersionOverride)
    {
        if (statesVersionOverride)
        {
            return declaration with { Management = VersionManagement.VersionOverride };
        }

        if (declaration.Management != VersionManagement.Managed)
        {
            return declaration;
        }

        var management = _declarations.Classify(declaration.DeclaringFile, itemType, declaration.Id, declaration.VersionText);
        return declaration with { Management = management };
    }
}
