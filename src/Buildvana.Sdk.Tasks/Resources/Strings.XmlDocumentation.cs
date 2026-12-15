// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;

namespace Buildvana.Sdk.Resources;

// The codes of these messages are in DocumentationDiagnostic, because the task logs a code apart from its message.
partial class Strings
{
    public static class XmlDocumentation
    {
        public static readonly CompositeFormat InvalidNameFmt = CompositeFormat.Parse(
            "'{0}' contains an empty path segment, '.', or '..'.");

        public static readonly CompositeFormat MissingEntryFmt = CompositeFormat.Parse("'{0}' does not exist.");

        public static readonly CompositeFormat EntryInOtherCaseFmt = CompositeFormat.Parse("'{0}' does not exist. Did you mean '{1}'?");

        public static readonly CompositeFormat SkippedEntryFmt = CompositeFormat.Parse(
            "'{0}' is hidden, a system entry, or a link. The documentation site skips such entries.");

        public static readonly CompositeFormat NotMarkdownFileFmt = CompositeFormat.Parse("'{0}' is not a Markdown file.");

        public static readonly CompositeFormat ExcludedPageFmt = CompositeFormat.Parse(
            "'{0}' is excluded by 'content.exclude' in 'docgen.json'.");

        public static readonly CompositeFormat EmptyAnchorFmt = CompositeFormat.Parse("'{0}' has an empty anchor.");

        public static readonly CompositeFormat AnchorToNoHeadingFmt = CompositeFormat.Parse("'{0}' has no heading '{1}'.");

        public static readonly CompositeFormat AnchorToRemovedHeadingFmt = CompositeFormat.Parse(
            "The anchor '{1}' names the title of '{0}', which has no anchor. Link the page without '#{1}'.");

        public static readonly CompositeFormat NoSiteUrlFmt = CompositeFormat.Parse("'site.url' should be an absolute URL.");

        public static readonly CompositeFormat MissingContentRootFmt = CompositeFormat.Parse("The content root '{0}' does not exist.");

        public static readonly CompositeFormat UnreadableSiteConfigurationFmt = CompositeFormat.Parse("Could not read '{0}'. {1}");

        public static readonly CompositeFormat UnreadableFrontMatterFmt = CompositeFormat.Parse(
            "Could not read the front matter of '{0}'. {1}");

        public static readonly CompositeFormat UnreadableFolderMetadataFmt = CompositeFormat.Parse("Could not read '{0}'. {1}");
    }
}
