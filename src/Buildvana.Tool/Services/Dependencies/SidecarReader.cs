// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Diagnostics;
using Buildvana.Core.HomeDirectory;
using Buildvana.Tool.Utilities;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Reads the transitive override files of the repository.
/// </summary>
/// <remarks>
/// <para>The reader runs no restore and needs no network. It returns the overrides stated by the files on
/// disk.</para>
/// </remarks>
internal sealed class SidecarReader(IHomeDirectoryProvider home, IReporter reporter)
{
    private const string CentralItemType = "PackageVersion";
    private const string ProjectItemType = "PackageReference";

    /// <summary>
    /// Reads every transitive override file of the repository.
    /// </summary>
    /// <returns>The entries of the files, file by file, and by package id within each file. A file that cannot
    /// be read adds no entry. The reader reports a warning for it.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>A directory of the repository could not be enumerated.</para>
    /// <para>- or -</para>
    /// <para>A <c>.gitignore</c> file could not be read.</para>
    /// </exception>
    public IReadOnlyList<TransitiveOverrideEntry> Read()
    {
        var entries = new List<TransitiveOverrideEntry>();
        foreach (var path in RepositoryFiles.CreateFinder(home).GetFiles())
        {
            var isCentral = string.Equals(path, TransitiveOverrides.CentralFileName, StringComparison.OrdinalIgnoreCase);
            var isProject = path.EndsWith(TransitiveOverrides.ProjectFileSuffix, StringComparison.OrdinalIgnoreCase);
            if (isCentral || isProject)
            {
                ReadFile(entries, path, isCentral ? CentralItemType : ProjectItemType);
            }
        }

        return entries;
    }

    // SidecarWriter writes the id and the version as attributes, and nothing else writes these files.
    private static IEnumerable<TransitiveOverrideEntry> EntriesOf(
        XDocument document,
        string relativePath,
        string itemType)
    {
        foreach (var element in document.Descendants())
        {
            var isItem = string.Equals(element.Name.LocalName, itemType, StringComparison.Ordinal);
            if (isItem && (string?)element.Attribute("Include") is { Length: > 0 } id)
            {
                yield return new TransitiveOverrideEntry(id, (string?)element.Attribute("Version"), relativePath);
            }
        }
    }

    private void ReadFile(List<TransitiveOverrideEntry> entries, string relativePath, string itemType)
    {
        var document = Load(relativePath);
        if (document is null)
        {
            return;
        }

        var fileEntries = EntriesOf(document, relativePath, itemType)
            .OrderBy(static entry => entry.PackageId, StringComparer.OrdinalIgnoreCase);

        entries.AddRange(fileEntries);
    }

    // An unreadable file does not fail the command, because the next apply run rewrites it whole.
    private XDocument? Load(string relativePath)
    {
        try
        {
            return XDocument.Load(home.GetFullPath(relativePath));
        }
        catch (Exception exception) when (exception is XmlException || exception.IsIORelatedException)
        {
            reporter.Warning($"{relativePath} could not be read, so the overrides it states are left out of this report.");
            return null;
        }
    }
}
