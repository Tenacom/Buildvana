// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;

namespace Buildvana.Sdk.Resources;

// The codes of these messages are in DocumentationDiagnostic, because the task logs a code apart from its message.
partial class Strings
{
    public static class XmlDocumentation
    {
        public static readonly CompositeFormat InvalidNameFmt = CompositeFormat.Parse("'{0}' holds an empty name, '.', or '..'.");

        public static readonly CompositeFormat MissingEntryFmt = CompositeFormat.Parse("'{0}' does not exist.");

        public static readonly CompositeFormat EntryInOtherCaseFmt = CompositeFormat.Parse("'{0}' differs in case from '{1}'.");

        public static readonly CompositeFormat SkippedEntryFmt = CompositeFormat.Parse("The documentation site skips '{0}'.");

        public static readonly CompositeFormat NotMarkdownFileFmt = CompositeFormat.Parse("'{0}' is not a Markdown file.");

        public static readonly CompositeFormat ExcludedPageFmt = CompositeFormat.Parse("'content.exclude' excludes '{0}'.");

        public static readonly CompositeFormat EmptyAnchorFmt = CompositeFormat.Parse("The link '{0}' has an empty anchor.");

        public static readonly CompositeFormat AnchorToNoHeadingFmt = CompositeFormat.Parse("'{0}' has no heading '{1}'.");

        public static readonly CompositeFormat AnchorToRemovedHeadingFmt = CompositeFormat.Parse(
            "The documentation site removes the heading '{1}' from '{0}'.");

        public static readonly CompositeFormat NoSiteUrlFmt = CompositeFormat.Parse("'{0}' states no absolute URL in 'site.url'.");

        public static readonly CompositeFormat MissingContentRootFmt = CompositeFormat.Parse("The content root '{0}' does not exist.");

        public static readonly CompositeFormat UnreadableSiteConfigurationFmt = CompositeFormat.Parse("Could not read '{0}'. {1}");

        public static readonly CompositeFormat UnreadableFrontMatterFmt = CompositeFormat.Parse(
            "Could not read the front matter of '{0}'. {1}");

        public static readonly CompositeFormat UnreadableFolderMetadataFmt = CompositeFormat.Parse("Could not read '{0}'. {1}");
    }
}
