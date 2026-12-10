// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.HomeDirectory;
using Buildvana.Tool.Utilities;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Writes the package pins a run moves, in the files that declare them.
/// </summary>
/// <remarks>
/// <para>An MSBuild item is edited by splicing its version value, and a file-based app's directive by
/// splicing the text after its <c>@</c>. Neither file is round-tripped through a writer, so formatting,
/// comments and encoding survive byte for byte.</para>
/// <para>A pin is found by item type, id and version text, which is what tells apart two declarations of one
/// id conditioned per target framework. Two declarations that state the same version are one pin, and the
/// splice moves both, because MSBuild evaluated them as one.</para>
/// </remarks>
internal sealed class PackageDeclarationWriter(IHomeDirectoryProvider home, IReporter reporter)
{
    /// <summary>
    /// Writes the pins that move.
    /// </summary>
    /// <param name="resolutions">What the run made of the package pins. Only the ones that move are written.</param>
    /// <exception cref="BuildFailedException">A file could not be read or written, or no longer states a pin
    /// the run moves.</exception>
    public void Write(IReadOnlyList<VersionResolution> resolutions)
    {
        Guard.IsNotNull(resolutions);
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
                    .OfType<string>()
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
    /// Removes pins, in the files that declare them.
    /// </summary>
    /// <param name="declarations">The pins to remove. Only MSBuild items are removed: a directive is a reference,
    /// and a reference is removed by whoever wrote it.</param>
    /// <exception cref="BuildFailedException">A file could not be read or written, or no longer states a pin
    /// the run removes.</exception>
    public void Remove(IReadOnlyList<VersionDeclaration> declarations)
    {
        Guard.IsNotNull(declarations);
        var items = declarations.Where(static declaration => declaration.ItemType is not null);
        foreach (var file in items.GroupBy(static declaration => declaration.DeclaringFile))
        {
            var path = home.GetFullPath(file.Key);
            var keys = DeclarationWriting.KeysOf(file);
            var itemTypes = file
                .Select(static declaration => declaration.ItemType)
                .OfType<string>()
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

    // An editor says whether it wrote anything, and a writer that ignored the answer would report a run it
    // did not make. The file was read moments ago, so a refusal means it changed under us.
    private static void EnsureEdited(bool edited, string path, string verb)
        => BuildFailedException.ThrowIfNot(edited, $"{path} no longer states a package version this run {verb}.");
}
