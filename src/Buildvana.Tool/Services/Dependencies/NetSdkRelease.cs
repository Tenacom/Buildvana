// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents a .NET SDK version of the .NET release index.
/// </summary>
/// <param name="Version">The .NET SDK version.</param>
/// <param name="IsLts"><see langword="true"/> if the release belongs to a long-term support channel; otherwise,
/// <see langword="false"/>.</param>
internal sealed record NetSdkRelease(NuGetVersion Version, bool IsLts);
