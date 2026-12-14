// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Buildvana.Core;
using Buildvana.Sdk.Resources;
using Meziantou.Framework.Yaml;

namespace Buildvana.Sdk.Internal;

// Finds the pages of a documentation site, and computes their routes, as ContentProcessor of
// Meziantou.DocumentationGenerator does:
// https://github.com/meziantou/Meziantou.DocumentationGenerator/blob/main/src/Meziantou.DocumentationGenerator/Content/ContentProcessor.cs
internal sealed class DocumentationSite(DocumentationSiteConfiguration configuration)
{
    private const string FolderMetadataFileName = "_folder.yml";
    private const string HomePageFileName = "index.md";
    private const string PageExtension = ".md";

    // The generator does not enumerate these entries, so no page is under them.
    private const FileAttributes SkippedAttributes = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint;

    private readonly Dictionary<string, DocumentationSitePage?> _pages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _folderSegments = new(StringComparer.Ordinal);

    // The path is relative to the content directory, with '/' as separator. It matches the name of each entry with the
    // same case on every platform.
    public DocumentationSitePage? FindPage(string path)
    {
        if (!_pages.TryGetValue(path, out var page))
        {
            page = LoadPage(path);
            _pages.Add(path, page);
        }

        return page;
    }

    private static FileSystemInfo? FindEntry(DirectoryInfo directory, string name)
        => directory.EnumerateFileSystemInfos()
            .Where(entry => (entry.Attributes & SkippedAttributes) == 0)
            .FirstOrDefault(entry => string.Equals(entry.Name, name, StringComparison.Ordinal));

    private static DocumentationMarkdownPage ReadPage(FileInfo file)
    {
        try
        {
            return DocumentationMarkdownPage.Parse(File.ReadAllText(file.FullName));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or YamlException)
        {
            throw new BuildFailedException(
                string.Format(CultureInfo.InvariantCulture, Strings.XmlDocumentation.UnreadableFrontMatterFmt, file.FullName, e.Message),
                e);
        }
    }

    // A missing file, or one that holds no YAML mapping, gives neither a title nor a slug.
    // The generator takes a blank title for a missing one.
    private static (string? Title, string? Slug) ReadFolderMetadata(DirectoryInfo directory)
    {
        var path = Path.Combine(directory.FullName, FolderMetadataFileName);
        if (!File.Exists(path))
        {
            return (null, null);
        }

        try
        {
            if (DocumentationYaml.LoadMapping(File.ReadAllText(path)) is not { } mapping)
            {
                return (null, null);
            }

            var title = DocumentationYaml.GetString(mapping, "title");
            return (string.IsNullOrWhiteSpace(title) ? null : title, DocumentationYaml.GetString(mapping, "slug"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or YamlException)
        {
            throw new BuildFailedException(
                string.Format(CultureInfo.InvariantCulture, Strings.XmlDocumentation.UnreadableFolderMetadataFmt, path, e.Message),
                e);
        }
    }

    private DocumentationSitePage? LoadPage(string path)
    {
        var isExcluded = configuration.Exclude.Any(glob => glob.IsMatch(path));
        if (configuration.ContentDirectory is not { } contentDirectory || isExcluded)
        {
            return null;
        }

        var directory = new DirectoryInfo(contentDirectory);
        if (!directory.Exists)
        {
            return null;
        }

        var names = path.Split('/');
        var routeSegments = new List<string>();
        foreach (var name in names[..^1])
        {
            if (FindEntry(directory, name) is not DirectoryInfo subdirectory)
            {
                return null;
            }

            directory = subdirectory;
            routeSegments.Add(GetFolderSegment(directory));
        }

        if (FindEntry(directory, names[^1]) is not FileInfo file || !file.Name.EndsWith(PageExtension, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var page = ReadPage(file);
        if (string.Equals(path, HomePageFileName, StringComparison.OrdinalIgnoreCase))
        {
            return new(string.Empty, page.Anchors);
        }

        var fileName = Path.GetFileNameWithoutExtension(file.Name);
        var title = page.Title ?? DocumentationRouteNames.RemoveOrderPrefix(fileName);
        routeSegments.Add(DocumentationRouteNames.GetSegment(page.Slug, title, fileName));
        return new($"{string.Join('/', routeSegments)}.html", page.Anchors);
    }

    private string GetFolderSegment(DirectoryInfo directory)
    {
        if (!_folderSegments.TryGetValue(directory.FullName, out var segment))
        {
            var (title, slug) = ReadFolderMetadata(directory);
            title ??= DocumentationRouteNames.RemoveOrderPrefix(directory.Name);
            segment = DocumentationRouteNames.GetSegment(slug, title, directory.Name);
            _folderSegments.Add(directory.FullName, segment);
        }

        return segment;
    }
}
