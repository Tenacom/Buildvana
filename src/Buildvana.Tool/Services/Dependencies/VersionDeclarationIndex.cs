// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Core;
using Buildvana.Core.HomeDirectory;
using Buildvana.Tool.Utilities;
using Louis.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Determines how the declaring file of an MSBuild item states the version of the item.
/// </summary>
/// <remarks>
/// <para>An instance reads each file once, and keeps its items for later calls.</para>
/// </remarks>
internal sealed class VersionDeclarationIndex(IHomeDirectoryProvider home, IReadOnlyList<string> itemTypes)
{
    private readonly Dictionary<string, IReadOnlyList<MsBuildPackageItem>> _declarations = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Determines how a file states the evaluated version of an MSBuild item.
    /// </summary>
    /// <param name="declaringFile">The path of the file, relative to the home directory.</param>
    /// <param name="itemType">The MSBuild item type.</param>
    /// <param name="id">The package id.</param>
    /// <param name="versionText">The evaluated version text.</param>
    /// <returns>
    /// <para><see cref="VersionManagement.Managed"/> if a matching item states <paramref name="versionText"/>.</para>
    /// <para>Otherwise, <see cref="VersionManagement.IndirectVersion"/> if a matching item states its version with
    /// an MSBuild expression.</para>
    /// <para>Otherwise, <see cref="VersionManagement.UnknownOrigin"/>.</para>
    /// </returns>
    /// <exception cref="BuildFailedException">The file could not be read.</exception>
    /// <remarks>
    /// <para>A matching item has the type <paramref name="itemType"/>, and <paramref name="id"/> as its
    /// <c>Include</c> attribute. The method evaluates no MSBuild expression, so an <c>Include</c> attribute with
    /// an expression never matches.</para>
    /// <para>The method ignores the whitespace around both version texts.</para>
    /// </remarks>
    public VersionManagement Classify(string declaringFile, string itemType, string id, string versionText)
    {
        Param.NotNullOrEmpty(declaringFile);
        var trimmed = versionText.Trim();
        var declarations = Read(declaringFile)
            .Where(declaration => string.Equals(declaration.ItemType, itemType, StringComparison.OrdinalIgnoreCase)
                && string.Equals(declaration.Id, id, StringComparison.OrdinalIgnoreCase))
            .ToList();

        // MSBuild does not record which item set a metadata value, so the method compares version texts.
        // An item with an Update attribute or an ItemDefinitionGroup default leaves no text that matches.
        var statesVersion = declarations.Any(
            declaration => string.Equals(declaration.VersionText.Trim(), trimmed, StringComparison.Ordinal));
        return statesVersion ? VersionManagement.Managed
            : declarations.Any(static declaration => IsExpression(declaration.VersionText)) ? VersionManagement.IndirectVersion
            : VersionManagement.UnknownOrigin;
    }

    private static bool IsExpression(string text)
        => text.Contains("$(", StringComparison.Ordinal)
        || text.Contains("@(", StringComparison.Ordinal)
        || text.Contains("%(", StringComparison.Ordinal);

    private IReadOnlyList<MsBuildPackageItem> Read(string declaringFile)
    {
        if (_declarations.TryGetValue(declaringFile, out var declarations))
        {
            return declarations;
        }

        declarations = MsBuildPackageItemEditor.ReadItems(home.GetFullPath(declaringFile), itemTypes);
        _declarations.Add(declaringFile, declarations);

        return declarations;
    }
}
