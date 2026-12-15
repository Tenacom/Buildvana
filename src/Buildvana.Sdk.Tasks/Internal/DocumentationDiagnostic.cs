// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Globalization;
using System.Text;
using Buildvana.Sdk.Resources;

namespace Buildvana.Sdk.Internal;

// A diagnostic about a link to a page of the documentation site, or about a file that the link depends on.
// Line and Column start at 1. A value of 0 means that the diagnostic has no line, or no column.
internal sealed record DocumentationDiagnostic(string Code, string Message)
{
    public string? File { get; init; }

    public int Line { get; init; }

    public int Column { get; init; }

    public static DocumentationDiagnostic InvalidName(string path)
        => Create("BVSDK1800", Strings.XmlDocumentation.InvalidNameFmt, path);

    public static DocumentationDiagnostic MissingEntry(string path)
        => Create("BVSDK1801", Strings.XmlDocumentation.MissingEntryFmt, path);

    public static DocumentationDiagnostic EntryInOtherCase(string path, string actualPath)
        => Create("BVSDK1802", Strings.XmlDocumentation.EntryInOtherCaseFmt, path, actualPath);

    public static DocumentationDiagnostic SkippedEntry(string path)
        => Create("BVSDK1803", Strings.XmlDocumentation.SkippedEntryFmt, path);

    public static DocumentationDiagnostic NotMarkdownFile(string path)
        => Create("BVSDK1804", Strings.XmlDocumentation.NotMarkdownFileFmt, path);

    public static DocumentationDiagnostic ExcludedPage(string path)
        => Create("BVSDK1805", Strings.XmlDocumentation.ExcludedPageFmt, path);

    public static DocumentationDiagnostic EmptyAnchor(string link)
        => Create("BVSDK1806", Strings.XmlDocumentation.EmptyAnchorFmt, link);

    public static DocumentationDiagnostic AnchorToNoHeading(string path, string anchor)
        => Create("BVSDK1807", Strings.XmlDocumentation.AnchorToNoHeadingFmt, path, anchor);

    public static DocumentationDiagnostic AnchorToRemovedHeading(string path, string anchor)
        => Create("BVSDK1808", Strings.XmlDocumentation.AnchorToRemovedHeadingFmt, path, anchor);

    public static DocumentationDiagnostic NoSiteUrl(string path)
        => Create("BVSDK1809", Strings.XmlDocumentation.NoSiteUrlFmt, path);

    public static DocumentationDiagnostic MissingContentRoot(string path)
        => Create("BVSDK1810", Strings.XmlDocumentation.MissingContentRootFmt, path);

    public static DocumentationDiagnostic UnreadableSiteConfiguration(string path, string reason)
        => Create("BVSDK1811", Strings.XmlDocumentation.UnreadableSiteConfigurationFmt, path, reason);

    public static DocumentationDiagnostic UnreadableFrontMatter(string path, string reason)
        => Create("BVSDK1812", Strings.XmlDocumentation.UnreadableFrontMatterFmt, path, reason);

    public static DocumentationDiagnostic UnreadableFolderMetadata(string path, string reason)
        => Create("BVSDK1813", Strings.XmlDocumentation.UnreadableFolderMetadataFmt, path, reason);

    private static DocumentationDiagnostic Create(string code, CompositeFormat format, params ReadOnlySpan<object?> args)
        => new(code, string.Format(CultureInfo.InvariantCulture, format, args));
}
