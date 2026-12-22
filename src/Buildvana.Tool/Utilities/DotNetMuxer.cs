// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Text;
using Louis.Text;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Provides the values needed to run the <c>dotnet</c> executable as a child process.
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
    /// Gets the encoding that decodes the output of a <c>dotnet</c> command whose output is written by MSBuild.
    /// </summary>
    /// <value>
    /// UTF-8 without a byte order mark.
    /// </value>
    /// <remarks>
    /// <para>To capture the output of such a command, set this encoding as
    /// <see cref="Louis.Processes.ProcessRunOptions.OutputEncoding"/>. Examples of these commands are <c>dotnet msbuild</c>,
    /// <c>dotnet build</c>, <c>dotnet restore</c>, and <c>dotnet pack</c>.</para>
    /// <para>These commands write with this encoding whatever the encoding of the console is. The caller need not change the
    /// encoding of the console.</para>
    /// <para>For any other command, such as <c>dotnet run</c> or <c>dotnet test</c>, leave
    /// <see cref="Louis.Processes.ProcessRunOptions.OutputEncoding"/> unset. Otherwise, characters outside ASCII come out wrong
    /// when the console is not set to UTF-8.</para>
    /// </remarks>
    public static Encoding MSBuildOutputEncoding => Utf8Utility.Utf8NoBomEncoding;
}
