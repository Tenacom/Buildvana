// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents a pin that moves, with its target version.
/// </summary>
/// <param name="Pin">The version declaration of the pin.</param>
/// <param name="Target">The target version of the pin.</param>
internal readonly record struct PinMove(VersionDeclaration Pin, NuGetVersion Target);
