// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Specifies the kind of a directive of a file-based app.
/// </summary>
internal enum AppDirectiveKind
{
    /// <summary>
    /// A <c>#:package</c> directive, which references a NuGet package.
    /// </summary>
    Package,

    /// <summary>
    /// A <c>#:sdk</c> directive, which references an MSBuild project SDK.
    /// </summary>
    Sdk,
}
