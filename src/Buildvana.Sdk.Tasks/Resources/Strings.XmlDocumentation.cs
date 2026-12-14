// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;

namespace Buildvana.Sdk.Resources;

partial class Strings
{
    public static class XmlDocumentation
    {
        public static readonly CompositeFormat PathToNoPageFmt = CompositeFormat.Parse(
            "BVSDK1800: The link '{0}' in the documentation of '{1}' names no page of the documentation site.");

        public static readonly CompositeFormat AnchorToNoHeadingFmt = CompositeFormat.Parse(
            "BVSDK1801: The link '{0}' in the documentation of '{1}' names no heading of its page.");

        public static readonly CompositeFormat NoSiteUrlFmt = CompositeFormat.Parse(
            "BVSDK1802: '{0}' states no absolute URL in 'site.url', so a link to a page of the documentation site has no URL.");

        public static readonly CompositeFormat UnreadableSiteConfigurationFmt = CompositeFormat.Parse(
            "BVSDK1803: The configuration of the documentation site, '{0}', could not be read. {1}");

        public static readonly CompositeFormat UnreadableFrontMatterFmt = CompositeFormat.Parse(
            "BVSDK1804: The front matter of '{0}' could not be read. {1}");

        public static readonly CompositeFormat UnreadableFolderMetadataFmt = CompositeFormat.Parse(
            "BVSDK1805: The folder metadata '{0}' could not be read. {1}");
    }
}
