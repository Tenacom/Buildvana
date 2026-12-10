// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Core;
using Buildvana.Core.HomeDirectory;
using Buildvana.Tool.Utilities;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Looks in the declaring file of a package item for the text that sets its version, and finds a literal, an
/// MSBuild expression, or neither.
/// </summary>
/// <remarks>
/// <para>An evaluated version says nothing about the text that sets it. A literal, such as
/// <c>Version="2.11.0"</c>, evaluates to an exact version. So does an MSBuild expression, such as
/// <c>Version="$(SerilogVersion)"</c>.</para>
/// <para><c>bv</c> rewrites a literal alone. A literal in place of an expression would remove an indirection
/// its author wanted.</para>
/// <para>Comparing the evaluated version with the text of the declaring file tells a literal from an
/// expression, and needs no property evaluation of bv's own.</para>
/// <para>The comparison may find neither, and <c>bv</c> then has no text to rewrite. The usual cause is an
/// item with an <c>Update</c> attribute that sets the version, such as
/// <c>&lt;PackageReference Update="Serilog" Version="2.11.0" /&gt;</c>.</para>
/// <para>A file is read once, however many pins it declares: one <c>Directory.Packages.props</c> answers
/// for all of them.</para>
/// </remarks>
internal sealed class VersionDeclarationIndex(IHomeDirectoryProvider home, IReadOnlyList<string> itemTypes)
{
    private readonly Dictionary<string, IReadOnlyList<MsBuildPackageItem>> _declarations = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Looks in a file for the text that sets an evaluated version, and finds a literal, an MSBuild expression, or
    /// neither.
    /// </summary>
    /// <param name="declaringFile">The path of the file, relative to the home directory.</param>
    /// <param name="itemType">The MSBuild item type the pin is declared as.</param>
    /// <param name="id">The package id.</param>
    /// <param name="versionText">The evaluated version.</param>
    /// <returns>
    /// <para><see cref="VersionManagement.Managed"/> if the file has an item of that type whose <c>Include</c>
    /// attribute is <paramref name="id"/>, and whose version text is <paramref name="versionText"/>.</para>
    /// <para>Otherwise, <see cref="VersionManagement.IndirectVersion"/> if the file has an item of that type whose
    /// <c>Include</c> attribute is <paramref name="id"/>, and whose version text holds an MSBuild expression.</para>
    /// <para>Otherwise, <see cref="VersionManagement.UnknownOrigin"/>.</para>
    /// </returns>
    /// <exception cref="BuildFailedException">The file could not be read.</exception>
    /// <remarks>
    /// <para>Whitespace on either side of a version is the file's layout, not the version: a
    /// <c>&lt;Version&gt;</c> child element carries it into both the text the file states and the value
    /// MSBuild evaluates. Both sides are trimmed here, so that a caller may pass either.</para>
    /// <para>The method returns <see cref="VersionManagement.UnknownOrigin"/> when it finds no text that sets the
    /// evaluated version. The cases that lead there include these:</para>
    /// <list type="bullet">
    /// <item><description>an item with an <c>Update</c> attribute sets the version, in the file or in another
    /// one;</description></item>
    /// <item><description>an <c>ItemDefinitionGroup</c> sets the version as a default;</description></item>
    /// <item><description>the <c>Include</c> attribute of the item holds an MSBuild expression, such as
    /// <c>Include="$(LoggerPackage)"</c>, which the method does not evaluate.</description></item>
    /// </list>
    /// <para>MSBuild does not record which item set a metadata value, so the method cannot tell these cases
    /// apart.</para>
    /// <para>An item whose version text holds an MSBuild expression gives
    /// <see cref="VersionManagement.IndirectVersion"/>, even when an item with an <c>Update</c> attribute sets the
    /// evaluated version.</para>
    /// </remarks>
    public VersionManagement Classify(string declaringFile, string itemType, string id, string versionText)
    {
        Guard.IsNotNullOrEmpty(declaringFile);
        var trimmed = versionText.Trim();
        var declarations = Read(declaringFile)
            .Where(declaration => string.Equals(declaration.ItemType, itemType, StringComparison.OrdinalIgnoreCase)
                && string.Equals(declaration.Id, id, StringComparison.OrdinalIgnoreCase))
            .ToList();

        // MSBuild does not record which item set a metadata value. An item with an Update attribute, the default
        // of an ItemDefinitionGroup, and an Include attribute that holds an expression all leave the file with
        // no declaration that states the evaluated version.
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
        if (!_declarations.TryGetValue(declaringFile, out var declarations))
        {
            declarations = MsBuildPackageItemEditor.ReadItems(home.GetFullPath(declaringFile), itemTypes);
            _declarations.Add(declaringFile, declarations);
        }

        return declarations;
    }
}
