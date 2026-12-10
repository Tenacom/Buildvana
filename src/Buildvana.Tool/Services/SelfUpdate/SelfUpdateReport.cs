// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;

namespace Buildvana.Tool.Services.SelfUpdate;

/// <summary>
/// Represents the report of <c>bv self-update</c>, as lines of text.
/// </summary>
/// <param name="ToolManifestLine">The line about the bv entry of the tool manifest.</param>
/// <param name="GlobalJsonLine">The line about the Buildvana SDK entry of <c>global.json</c>.</param>
/// <param name="OtherFileLines">One line per Buildvana version stated in an MSBuild file, a file of an
/// additional package group, or a file-based app. A version left unchanged has a line too.</param>
/// <param name="ConfigFileLine">The line about the schema reference of <c>buildvana.jsonc</c>, or
/// <see langword="null"/> when the repository has no <c>buildvana.jsonc</c>.</param>
internal sealed record SelfUpdateReport(
    string ToolManifestLine,
    string GlobalJsonLine,
    IReadOnlyList<string> OtherFileLines,
    string? ConfigFileLine);
