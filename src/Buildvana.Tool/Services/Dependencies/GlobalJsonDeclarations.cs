// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the version declarations of <c>global.json</c>.
/// </summary>
/// <param name="NetSdk">The .NET SDK baseline, or <see langword="null"/> when the file states none.</param>
/// <param name="Sdks">The version declarations of the <c>msbuild-sdks</c> section, in file order. Buildvana SDK
/// is not among them.</param>
internal sealed record GlobalJsonDeclarations(NetSdkBaseline? NetSdk, IReadOnlyList<VersionDeclaration> Sdks);
