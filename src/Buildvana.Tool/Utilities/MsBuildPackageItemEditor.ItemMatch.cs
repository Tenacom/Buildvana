// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Utilities;

partial class MsBuildPackageItemEditor
{
    // ElementEnd is -1 for an element without an end tag.
    private readonly record struct ItemMatch(MsBuildPackageItem Item, int VersionStart, int ElementStart, int ElementEnd);
}
