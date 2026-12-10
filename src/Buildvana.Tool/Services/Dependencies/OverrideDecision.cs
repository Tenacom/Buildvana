// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents a decision of <see cref="OverrideSelector"/> about one vulnerable package of one project.
/// </summary>
/// <param name="Outcome">What to do about the package.</param>
/// <param name="Version">The version to write, for <see cref="OverrideOutcome.Override"/>; otherwise,
/// <see langword="null"/>.</param>
/// <param name="Reason">The reason for writing nothing, for <see cref="OverrideOutcome.NoFix"/> and
/// <see cref="OverrideOutcome.Blocked"/>; otherwise, <see langword="null"/>. The reason is a lowercase clause
/// with no full stop.</param>
internal sealed record OverrideDecision(OverrideOutcome Outcome, NuGetVersion? Version, string? Reason);
