// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace Buildvana.Sdk.Internal;

// Replaces the path of a page with its URL, in the href attribute of each see and seealso element of an XML
// documentation file. The preview path is the path of the part of the site that the URLs point at, relative to the site.
internal sealed class DocumentationLinkRewriter(string homeDirectory, Func<string> getPreviewPath)
{
    // Returns the number of rewritten links, and each link that names no page, or no heading of its page, with the reason.
    // The diagnostic of a link has no file and no line.
    // docgen.json is read only when an href holds no URL, so a site that no link points at costs nothing.
    // Throws DocumentationDiagnosticException when the configuration of the site, or a file of the site, is unusable.
    public (int RewrittenCount, IReadOnlyList<(XAttribute Link, DocumentationDiagnostic Diagnostic)> Failures) Rewrite(
        XDocument document)
    {
        var hrefs = document.Descendants()
            .Where(element => element.Name.LocalName is "see" or "seealso")
            .Select(element => element.Attribute("href"))
            .OfType<XAttribute>()
            .Where(href => !IsUrl(href.Value))
            .ToList();
        if (hrefs.Count == 0)
        {
            return (0, []);
        }

        var configuration = DocumentationSiteConfiguration.Load(homeDirectory);
        var links = hrefs.Where(href => href.Value.StartsWith(configuration.LinkPrefix, StringComparison.Ordinal)).ToList();
        if (configuration.ContentDirectory is not { } contentDirectory || links.Count == 0)
        {
            return (0, []);
        }

        if (configuration.SiteUrl is not { } origin)
        {
            var diagnostic = DocumentationDiagnostic.NoSiteUrl(DocumentationSiteConfiguration.FileName) with {
                File = configuration.ConfigurationPath,
            };
            throw new DocumentationDiagnosticException(diagnostic);
        }

        if (!Directory.Exists(contentDirectory))
        {
            var diagnostic = DocumentationDiagnostic.MissingContentRoot(configuration.LinkPrefix.TrimEnd('/')) with {
                File = configuration.ConfigurationPath,
            };
            throw new DocumentationDiagnosticException(diagnostic);
        }

        var siteUrl = $"{origin}{configuration.BasePath}{getPreviewPath()}";
        var site = new DocumentationSite(configuration, contentDirectory);
        var failures = new List<(XAttribute Link, DocumentationDiagnostic Diagnostic)>();
        foreach (var link in links)
        {
            if (RewriteLink(link, configuration.LinkPrefix, siteUrl, site) is { } diagnostic)
            {
                failures.Add((link, diagnostic));
            }
        }

        return (links.Count - failures.Count, failures);
    }

    // A path on Unix is an absolute file URI, and stays a path here.
    private static bool IsUrl(string href) => Uri.TryCreate(href, UriKind.Absolute, out var uri) && !uri.IsFile;

    private static DocumentationDiagnostic? RewriteLink(XAttribute link, string linkPrefix, string siteUrl, DocumentationSite site)
    {
        var href = link.Value;
        var hashIndex = href.IndexOf('#', StringComparison.Ordinal);
        var path = hashIndex < 0 ? href[linkPrefix.Length..] : href[linkPrefix.Length..hashIndex];
        var anchor = hashIndex < 0 ? null : href[(hashIndex + 1)..];
        if (!site.TryFindPage(path, out var page, out var failure))
        {
            return failure;
        }

        var pagePath = $"{linkPrefix}{path}";
        var anchorFailure = anchor switch {
            null => null,
            "" => DocumentationDiagnostic.EmptyAnchor(href),
            _ when anchor == page.RemovedAnchor => DocumentationDiagnostic.AnchorToRemovedHeading(pagePath, anchor),
            _ when !page.Anchors.Contains(anchor) => DocumentationDiagnostic.AnchorToNoHeading(pagePath, anchor),
            _ => null,
        };
        if (anchorFailure is not null)
        {
            return anchorFailure;
        }

        link.Value = anchor is null
            ? $"{siteUrl}{EncodePath(page.Route)}"
            : $"{siteUrl}{EncodePath(page.Route)}#{anchor}";

        return null;
    }

    // The generator percent-encodes every character of a path but the unreserved characters of RFC 3986 and '/':
    // https://github.com/meziantou/Meziantou.DocumentationGenerator/blob/main/src/Meziantou.DocumentationGenerator/Links/UrlBuilder.cs
    private static string EncodePath(string route) => string.Join('/', route.Split('/').Select(Uri.EscapeDataString));
}
