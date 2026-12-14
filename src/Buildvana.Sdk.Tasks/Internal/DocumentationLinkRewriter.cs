// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Buildvana.Core;
using Buildvana.Sdk.Resources;

namespace Buildvana.Sdk.Internal;

// Replaces the path of a page with its URL, in the href attribute of each see and seealso element of an XML
// documentation file. The preview path is the path of the part of the site that the URLs point at, relative to the site.
internal sealed class DocumentationLinkRewriter(string homeDirectory, Func<string> getPreviewPath)
{
    // Returns the number of rewritten links, and the messages of the links that name no page, or no heading of their page.
    // docgen.json is read only when an href holds no URL, so a site that no link points at costs nothing.
    public (int RewrittenCount, IReadOnlyList<string> Errors) Rewrite(XDocument document)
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
        if (configuration.ContentDirectory is null || links.Count == 0)
        {
            return (0, []);
        }

        if (configuration.SiteUrl is not { } origin)
        {
            throw new BuildFailedException(
                string.Format(CultureInfo.InvariantCulture, Strings.XmlDocumentation.NoSiteUrlFmt, configuration.ConfigurationPath));
        }

        var siteUrl = $"{origin}{configuration.BasePath}{getPreviewPath()}";
        var site = new DocumentationSite(configuration);
        var errors = new List<string>();
        foreach (var link in links)
        {
            if (RewriteLink(link, configuration.LinkPrefix.Length, siteUrl, site) is { } error)
            {
                errors.Add(error);
            }
        }

        return (links.Count - errors.Count, errors);
    }

    // A path on Unix is an absolute file URI, and stays a path here.
    private static bool IsUrl(string href) => Uri.TryCreate(href, UriKind.Absolute, out var uri) && !uri.IsFile;

    private static string? RewriteLink(XAttribute link, int prefixLength, string siteUrl, DocumentationSite site)
    {
        var href = link.Value;
        var hashIndex = href.IndexOf('#', StringComparison.Ordinal);
        var path = hashIndex < 0 ? href[prefixLength..] : href[prefixLength..hashIndex];
        var anchor = hashIndex < 0 ? null : href[(hashIndex + 1)..];
        if (site.FindPage(path) is not { } page)
        {
            return FormatError(Strings.XmlDocumentation.PathToNoPageFmt, link);
        }

        if (anchor is not null && !page.Anchors.Contains(anchor))
        {
            return FormatError(Strings.XmlDocumentation.AnchorToNoHeadingFmt, link);
        }

        link.Value = anchor is null
            ? $"{siteUrl}{EncodePath(page.Route)}"
            : $"{siteUrl}{EncodePath(page.Route)}#{anchor}";

        return null;
    }

    // The generator percent-encodes every character of a path but the unreserved characters of RFC 3986 and '/':
    // https://github.com/meziantou/Meziantou.DocumentationGenerator/blob/main/src/Meziantou.DocumentationGenerator/Links/UrlBuilder.cs
    private static string EncodePath(string route) => string.Join('/', route.Split('/').Select(Uri.EscapeDataString));

    private static string FormatError(CompositeFormat format, XAttribute link)
    {
        var memberName = link.Parent?.Ancestors("member").FirstOrDefault()?.Attribute("name")?.Value ?? string.Empty;
        return string.Format(CultureInfo.InvariantCulture, format, link.Value, memberName);
    }
}
