// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Buildvana.Sdk.Internal;

// The values of docgen.json that the URL of a page depends on.
// SiteUrl is the origin of site.url, or null when docgen.json states no absolute http or https URL.
// BasePath starts and ends with '/'.
// ContentDirectory is the full path of content.root, or null when docgen.json states no content root.
// LinkPrefix is the start of every path of a page: content.root relative to the home directory, followed by '/'.
internal sealed record DocumentationSiteConfiguration(
    string ConfigurationPath,
    string? SiteUrl,
    string BasePath,
    string? ContentDirectory,
    string LinkPrefix,
    IReadOnlyList<DocumentationGlob> Exclude)
{
    private const string FileName = "docgen.json";

    private static readonly JsonDocumentOptions JsonOptions = new() {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static DocumentationSiteConfiguration Load(string homeDirectory)
    {
        var path = Path.Combine(homeDirectory, FileName);
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path), JsonOptions);
            var root = document.RootElement;
            var site = GetProperty(root, "site", JsonValueKind.Object);
            var content = GetProperty(root, "content", JsonValueKind.Object);
            var contentRoot = GetString(content, "root");
            var contentDirectory = string.IsNullOrWhiteSpace(contentRoot)
                ? null
                : Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(homeDirectory, contentRoot)));

            return new(
                path,
                GetOrigin(GetString(site, "url")),
                NormalizeBasePath(GetString(site, "basePath")),
                contentDirectory,
                GetLinkPrefix(homeDirectory, contentDirectory),
                GetGlobs(content, "exclude"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // JsonException counts lines and bytes from 0. One that this class throws has no position.
            var diagnostic = DocumentationDiagnostic.UnreadableSiteConfiguration(FileName, e.Message) with { File = path };
            if (e is JsonException { LineNumber: { } line, BytePositionInLine: { } position })
            {
                diagnostic = diagnostic with { Line = (int)line + 1, Column = (int)position + 1 };
            }

            throw new DocumentationDiagnosticException(diagnostic, e);
        }
    }

    // The generator makes an absolute URL from the origin of site.url alone:
    // https://github.com/meziantou/Meziantou.DocumentationGenerator/blob/main/src/Meziantou.DocumentationGenerator/Links/UrlBuilder.cs
    private static string? GetOrigin(string? url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? uri.GetLeftPart(UriPartial.Authority)
            : null;

    // The generator trims the base path, and joins its non-empty segments between two slashes:
    // https://github.com/meziantou/Meziantou.DocumentationGenerator/blob/main/src/Meziantou.DocumentationGenerator/Configuration/UrlBasePath.cs
    private static string NormalizeBasePath(string? basePath)
    {
        var segments = basePath?.Trim().Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        return segments.Length == 0 ? "/" : $"/{string.Join('/', segments)}/";
    }

    // When the content directory is the home directory, every path is a path of the content directory.
    private static string GetLinkPrefix(string homeDirectory, string? contentDirectory)
    {
        if (contentDirectory is null)
        {
            return string.Empty;
        }

        var relativePath = Path.GetRelativePath(homeDirectory, contentDirectory).Replace('\\', '/');
        return relativePath == "." ? string.Empty : $"{relativePath}/";
    }

    private static List<DocumentationGlob> GetGlobs(JsonElement? element, string name)
    {
        var globs = new List<DocumentationGlob>();
        if (GetProperty(element, name, JsonValueKind.Array) is not { } array)
        {
            return globs;
        }

        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                throw new JsonException($"An item of '{name}' is not a string.");
            }

            globs.Add(new(item.GetString() ?? string.Empty));
        }

        return globs;
    }

    private static string? GetString(JsonElement? element, string name)
        => GetProperty(element, name, JsonValueKind.String)?.GetString();

    // A missing property and a null value are both null. A value of another kind is an error.
    private static JsonElement? GetProperty(JsonElement? element, string name, JsonValueKind kind)
    {
        if (element is not { ValueKind: JsonValueKind.Object } obj || !obj.TryGetProperty(name, out var property))
        {
            return null;
        }

        return property.ValueKind switch {
            JsonValueKind.Null => null,
            _ when property.ValueKind == kind => property,
            _ => throw new JsonException($"'{name}' is not of the expected type."),
        };
    }
}
