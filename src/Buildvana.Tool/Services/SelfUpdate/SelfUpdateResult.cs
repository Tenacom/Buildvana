// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Services.SelfUpdate;

/// <summary>
/// Represents the outcome of <see cref="SelfVersionService.UpdateRepositoryAsync"/>.
/// </summary>
/// <param name="ExitCode">The exit code of the run. It is 0 when the running bv made the whole update, and the
/// exit code of the handed-off run otherwise.</param>
/// <param name="Summary">The summary of the update, or <see langword="null"/> when the run was handed off. A
/// handed-off run prints its own summary.</param>
internal sealed record SelfUpdateResult(int ExitCode, SelfUpdateSummary? Summary)
{
    /// <summary>
    /// Creates the result of an update that the running bv made as a whole.
    /// </summary>
    /// <param name="summary">The summary of the update.</param>
    /// <returns>The result, with 0 as its exit code.</returns>
    public static SelfUpdateResult InPlace(SelfUpdateSummary summary) => new(0, summary);

    /// <summary>
    /// Creates the result of a run that was handed off to the target version.
    /// </summary>
    /// <param name="exitCode">The exit code of the handed-off run.</param>
    /// <returns>The result.</returns>
    public static SelfUpdateResult HandedOff(int exitCode) => new(exitCode, null);
}
