// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Text;
using Louis.Text;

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

    /// <summary>
    /// Gets the encoding that decodes the redirected output of the <c>dotnet</c> executable.
    /// </summary>
    /// <value>
    /// UTF-8 without a byte order mark.
    /// </value>
    /// <remarks>
    /// <para>Set this encoding as <see cref="Louis.Processes.ProcessRunOptions.OutputEncoding"/> for a run of <c>dotnet</c> that
    /// captures its output. On Windows, a run without this setting decodes the output with the OEM code page of the system.</para>
    /// </remarks>
    public static Encoding OutputEncoding => Utf8Utility.Utf8NoBomEncoding;
}
