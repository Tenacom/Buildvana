// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Utilities;

partial class MsBuildPackageItemEditor
{
    // VersionStart is -1 for a tag without a Version attribute. End is the index just past the closing '>'.
    private readonly record struct StartTag(
        string Name,
        string? IncludeValue,
        int VersionStart,
        int VersionLength,
        bool SelfClosing,
        int End);
}
