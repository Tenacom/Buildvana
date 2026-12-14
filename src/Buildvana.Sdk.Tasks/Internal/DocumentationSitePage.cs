// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Frozen;

namespace Buildvana.Sdk.Internal;

// Route is the path of the page relative to the site, such as "bv/commands/build.html", or the empty string for the home page.
// RemovedAnchor is the id of the heading that the generator removes from the page, if any.
internal sealed record DocumentationSitePage(string Route, FrozenSet<string> Anchors, string? RemovedAnchor);
