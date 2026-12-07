// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.SelfUpdate;

/// <summary>
/// Represents the target version of a <c>bv self-update</c> run, with a description of where it came from.
/// </summary>
/// <param name="Version">The target version.</param>
/// <param name="Description">A clause that states the version and where it came from, such as
/// <c>The version given with --to is 2.1.0</c>. A message starts with the clause when it has to say why the
/// target version is what it is.</param>
internal sealed record SelfUpdateTarget(NuGetVersion Version, string Description);
