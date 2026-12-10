// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Specifies the kinds of dependency managed by <c>bv dependencies</c>.
/// </summary>
internal enum DependencyScope
{
    /// <summary>The .NET SDK, in the <c>sdk</c> section of <c>global.json</c>.</summary>
    NetSdk,

    /// <summary>
    /// The MSBuild project SDKs, in the <c>msbuild-sdks</c> section of <c>global.json</c> and in the
    /// <c>#:sdk</c> directives of file-based apps.
    /// </summary>
    Sdks,

    /// <summary>The .NET local tools, in the tool manifests.</summary>
    Tools,

    /// <summary>
    /// The NuGet packages, in the MSBuild files of the solution and of the additional package groups, and in the
    /// <c>#:package</c> directives of file-based apps.
    /// </summary>
    Packages,
}
