// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;

namespace Buildvana.Tool.Services.SelfUpdate;

/// <summary>
/// Represents the summary of an update that <see cref="SelfVersionService.UpdateRepositoryAsync"/> made, as the
/// lines that <c>bv self-update</c> prints.
/// </summary>
/// <remarks>
/// <para>Each line says what happened to one Buildvana version, or to the schema reference.</para>
/// </remarks>
/// <param name="ToolManifestLine">The line about the bv entry of the tool manifest.</param>
/// <param name="GlobalJsonLine">The line about the Buildvana SDK version of <c>global.json</c>.</param>
/// <param name="OtherFileLines">One line per Buildvana version that an MSBuild file or a file-based app states.
/// The list includes the versions that the update did not change, so that the user can check that the update
/// found every version. The list is empty when no such file states a Buildvana version.</param>
/// <param name="ConfigFileLine">The line about the schema reference of <c>buildvana.jsonc</c>, or
/// <see langword="null"/> when the repository has no <c>buildvana.jsonc</c>.</param>
internal sealed record SelfUpdateSummary(
    string ToolManifestLine,
    string GlobalJsonLine,
    IReadOnlyList<string> OtherFileLines,
    string? ConfigFileLine);
