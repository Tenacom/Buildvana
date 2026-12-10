// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Provides the path of the <c>dotnet</c> executable.
/// </summary>
internal static class DotNetMuxer
{
    /// <summary>
    /// Gets the path of the <c>dotnet</c> executable to run as a child process.
    /// </summary>
    /// <remarks>
    /// <para>The path is the value of the <c>DOTNET_HOST_PATH</c> environment variable. The <c>dotnet</c>
    /// executable that started the current process sets this variable to its own path.</para>
    /// <para>When the variable is not set or is empty, the path is <c>dotnet</c>. The operating system then
    /// looks for the executable on the <c>PATH</c>.</para>
    /// </remarks>
    public static string Path { get; }
        = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } p ? p : "dotnet";
}
