// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.SelfUpdate;

/// <summary>
/// Represents the target version of a <c>bv self-update</c> run, with its origin.
/// </summary>
/// <param name="Version">The target version.</param>
/// <param name="Description">A clause that states the version and its origin, such as
/// <c>The version given with --to is 2.1.0</c>. The clause has no full stop, so that a message can start with
/// it.</param>
internal sealed record SelfUpdateTarget(NuGetVersion Version, string Description);
