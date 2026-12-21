// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.HomeDirectory;
using Buildvana.Tool.Utilities;
using Louis.Collections;
using Louis.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Writes the new versions of the <c>packages</c> scope, and removes orphaned versions.
/// </summary>
internal sealed class PackageDeclarationWriter(IHomeDirectoryProvider home, IReporter reporter)
{
    /// <summary>
    /// Writes the target version of each package pin that moves.
    /// </summary>
    /// <param name="resolutions">The resolutions of the version declarations of the packages.</param>
    /// <exception cref="BuildFailedException">
    /// <para>A file could not be read or written.</para>
    /// <para>- or -</para>
    /// <para>A file no longer states any of the pins that move in it.</para>
    /// </exception>
    public void Write(IReadOnlyList<VersionResolution> resolutions)
    {
        Param.NotNull(resolutions);
        foreach (var file in DeclarationWriting.Moving(resolutions).GroupBy(static move => move.Pin.DeclaringFile))
        {
            var path = home.GetFullPath(file.Key);
            var items = file.Where(static move => move.Pin.ItemType is not null).ToArray();
            var directives = file.Where(static move => move.Pin.ItemType is null).ToArray();
            if (items.Length > 0)
            {
                var targets = DeclarationWriting.TargetsOf(items);
                var itemTypes = items
                    .Select(static move => move.Pin.ItemType)
                    .WhereNotNull()
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                var rewritten = MsBuildPackageItemEditor.RewriteVersions(
                    path,
                    itemTypes,
                    item => DeclarationWriting.Restate(targets, item.ItemType, item.Id, item.VersionText));

                EnsureEdited(rewritten, path, "moves");
            }

            if (directives.Length > 0)
            {
                var targets = DeclarationWriting.TargetsOf(directives);
                var rewritten = AppDirectiveEditor.RewriteVersions(
                    path,
                    (directive, versionText) => DeclarationWriting.Restate(targets, itemType: null, directive.Id, versionText));

                EnsureEdited(rewritten, path, "moves");
            }

            reporter.Detail($"Stated the new versions in {file.Key}.");
        }
    }

    /// <summary>
    /// Removes orphaned versions from the files that state them.
    /// </summary>
    /// <param name="declarations">The orphaned versions. A version declaration that is not an MSBuild item stays
    /// in place.</param>
    /// <exception cref="BuildFailedException">
    /// <para>A file could not be read or written.</para>
    /// <para>- or -</para>
    /// <para>A file no longer states any of the orphaned versions to remove from it.</para>
    /// </exception>
    public void Remove(IReadOnlyList<VersionDeclaration> declarations)
    {
        Param.NotNull(declarations);
        var items = declarations.Where(static declaration => declaration.ItemType is not null);
        foreach (var file in items.GroupBy(static declaration => declaration.DeclaringFile))
        {
            var path = home.GetFullPath(file.Key);
            var keys = DeclarationWriting.KeysOf(file);
            var itemTypes = file
                .Select(static declaration => declaration.ItemType)
                .WhereNotNull()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var removed = MsBuildPackageItemEditor.RemoveItems(
                path,
                itemTypes,
                item => DeclarationWriting.Names(keys, item.ItemType, item.Id, item.VersionText));

            EnsureEdited(removed, path, "removes");
            reporter.Detail($"Removed the orphaned versions stated in {file.Key}.");
        }
    }

    // The run read each version declaration from this file.
    // When an editor writes nothing, the file changed after that read.
    private static void EnsureEdited(bool edited, string path, string verb)
        => BuildFailedException.ThrowIfNot(edited, $"{path} no longer states a package version this run {verb}.");
}
