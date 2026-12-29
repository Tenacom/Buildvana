// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

namespace Buildvana.Sdk.Internal;

// Finds the pages of a documentation site, and computes their routes, as ContentProcessor of
// Meziantou.DocumentationGenerator does:
// https://github.com/meziantou/Meziantou.DocumentationGenerator/blob/main/src/Meziantou.DocumentationGenerator/Content/ContentProcessor.cs
// The content directory must exist.
internal sealed class DocumentationSite(DocumentationSiteConfiguration configuration, string contentDirectory)
{
    private const string FolderMetadataFileName = "_folder.yml";
    private const string HomePageFileName = "index.md";
    private const string PageExtension = ".md";

    // The generator does not enumerate these entries, so no page is under them.
    private const FileAttributes SkippedAttributes = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint;

    private readonly Dictionary<string, DocumentationSitePage> _pages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DocumentationDiagnostic> _failures = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _folderSegments = new(StringComparer.Ordinal);

    // The path is relative to the content directory, with '/' as separator. It matches the name of each entry with the
    // same case on every platform.
    // When the path names no page, failure says why, with no file and no line.
    // Throws DocumentationDiagnosticException when the page, or a _folder.yml file above it, cannot be read.
    public bool TryFindPage(
        string path,
        [NotNullWhen(true)] out DocumentationSitePage? page,
        [NotNullWhen(false)] out DocumentationDiagnostic? failure)
    {
        if (_pages.TryGetValue(path, out page))
        {
            failure = null;
            return true;
        }

        if (_failures.TryGetValue(path, out failure))
        {
            page = null;
            return false;
        }

        if (TryLoadPage(path, out page, out failure))
        {
            _pages.Add(path, page);
            return true;
        }

        _failures.Add(path, failure);
        return false;
    }

    private static bool IsSkipped(FileSystemInfo entry) => (entry.Attributes & SkippedAttributes) != 0;

    private static DocumentationMarkdownPage ReadPage(FileInfo file, string linkPath)
    {
        string text;
        try
        {
            text = File.ReadAllText(file.FullName);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new DocumentationDiagnosticException(CreateDiagnostic(e.Message), e);
        }

        return DocumentationMarkdownPage.Parse(text, CreateDiagnostic);

        DocumentationDiagnostic CreateDiagnostic(string reason)
            => DocumentationDiagnostic.UnreadableFrontMatter(linkPath, reason) with { File = file.FullName };
    }

    private bool TryLoadPage(
        string path,
        [NotNullWhen(true)] out DocumentationSitePage? page,
        [NotNullWhen(false)] out DocumentationDiagnostic? failure)
    {
        page = null;
        var names = path.Split('/');

        // An empty name is valid at the end alone, after a final '/'. The path then names a folder.
        var hasInvalidName = names.Any(name => name is "." or "..") || names.AsSpan(..^1).Contains(string.Empty);
        if (hasInvalidName)
        {
            failure = DocumentationDiagnostic.InvalidName(GetLinkPath(names));
            return false;
        }

        var directories = new List<DirectoryInfo>();
        var directory = new DirectoryInfo(contentDirectory);
        for (var i = 0; i < names.Length - 1; i++)
        {
            if (!TryFindEntry(directory, names, i, out var entry, out failure))
            {
                return false;
            }

            // A file in place of a folder holds nothing, so the next entry of the path does not exist.
            if (entry is not DirectoryInfo subdirectory)
            {
                failure = DocumentationDiagnostic.MissingEntry(GetLinkPath(names[..(i + 2)]));
                return false;
            }

            directory = subdirectory;
            directories.Add(directory);
        }

        if (names[^1].Length == 0)
        {
            failure = DocumentationDiagnostic.NotMarkdownFile(GetLinkPath(names));
            return false;
        }

        if (!TryFindEntry(directory, names, names.Length - 1, out var lastEntry, out failure))
        {
            return false;
        }

        var linkPath = GetLinkPath(names);
        if (lastEntry is not FileInfo file || !file.Name.EndsWith(PageExtension, StringComparison.OrdinalIgnoreCase))
        {
            failure = DocumentationDiagnostic.NotMarkdownFile(linkPath);
            return false;
        }

        if (configuration.Exclude.Any(glob => glob.IsMatch(path)))
        {
            failure = DocumentationDiagnostic.ExcludedPage(linkPath);
            return false;
        }

        page = CreatePage(path, file, linkPath, directories);
        failure = null;
        return true;
    }

    // An entry is found when its name matches with the same case, and the generator does not skip it.
    private bool TryFindEntry(
        DirectoryInfo directory,
        string[] names,
        int index,
        [NotNullWhen(true)] out FileSystemInfo? entry,
        [NotNullWhen(false)] out DocumentationDiagnostic? failure)
    {
        var name = names[index];
        var entries = directory.EnumerateFileSystemInfos().ToList();
        var linkPath = GetLinkPath(names[..(index + 1)]);
        entry = entries.FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.Ordinal));
        if (entry is not null)
        {
            if (!IsSkipped(entry))
            {
                failure = null;
                return true;
            }

            entry = null;
            failure = DocumentationDiagnostic.SkippedEntry(linkPath);
            return false;
        }

        var otherName = entries
            .Where(candidate => !IsSkipped(candidate) && string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase))
            .Select(candidate => candidate.Name)
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();
        failure = otherName is null
            ? DocumentationDiagnostic.MissingEntry(linkPath)
            : DocumentationDiagnostic.EntryInOtherCase(linkPath, GetLinkPath([.. names[..index], otherName]));
        return false;
    }

    // The path of a link: the content root, relative to the home directory, followed by the names of the entries.
    private string GetLinkPath(IEnumerable<string> names) => $"{configuration.LinkPrefix}{string.Join('/', names)}";

    private DocumentationSitePage CreatePage(string path, FileInfo file, string linkPath, List<DirectoryInfo> directories)
    {
        var markdown = ReadPage(file, linkPath);
        if (string.Equals(path, HomePageFileName, StringComparison.OrdinalIgnoreCase))
        {
            return new(string.Empty, markdown.Anchors, markdown.RemovedAnchor);
        }

        var fileName = Path.GetFileNameWithoutExtension(file.Name);
        var title = markdown.Title ?? DocumentationRouteNames.RemoveOrderPrefix(fileName);
        var routeSegments = directories.Select(GetFolderSegment).Append(DocumentationRouteNames.GetSegment(markdown.Slug, title, fileName));
        return new($"{string.Join('/', routeSegments)}.html", markdown.Anchors, markdown.RemovedAnchor);
    }

    private string GetFolderSegment(DirectoryInfo directory)
    {
        if (_folderSegments.TryGetValue(directory.FullName, out var segment))
        {
            return segment;
        }

        var (title, slug) = ReadFolderMetadata(directory);
        title ??= DocumentationRouteNames.RemoveOrderPrefix(directory.Name);
        segment = DocumentationRouteNames.GetSegment(slug, title, directory.Name);
        _folderSegments.Add(directory.FullName, segment);

        return segment;
    }

    // A missing file, or one that holds no YAML mapping, gives neither a title nor a slug.
    // The generator takes a blank title for a missing one.
    private (string? Title, string? Slug) ReadFolderMetadata(DirectoryInfo directory)
    {
        var path = Path.Combine(directory.FullName, FolderMetadataFileName);
        if (!File.Exists(path))
        {
            return (null, null);
        }

        var linkPath = $"{configuration.LinkPrefix}{Path.GetRelativePath(contentDirectory, path).Replace('\\', '/')}";
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new DocumentationDiagnosticException(CreateDiagnostic(e.Message), e);
        }

        if (DocumentationYaml.LoadMapping(text, 1, CreateDiagnostic) is not { } mapping)
        {
            return (null, null);
        }

        var title = DocumentationYaml.GetString(mapping, "title");
        return (string.IsNullOrWhiteSpace(title) ? null : title, DocumentationYaml.GetString(mapping, "slug"));

        DocumentationDiagnostic CreateDiagnostic(string reason)
            => DocumentationDiagnostic.UnreadableFolderMetadata(linkPath, reason) with { File = path };
    }
}
