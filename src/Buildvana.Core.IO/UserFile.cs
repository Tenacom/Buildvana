// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.IO;
using System.Security;
using System.Threading.Tasks;
using Buildvana.Core.Diagnostics;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Core.IO;

/// <summary>
/// Provides file operations that throw a <see cref="BuildFailedException"/> when the file system fails them.
/// </summary>
/// <remarks>
/// <para>Use this class for a file that Buildvana does not control, such as a file of the repository or a build
/// output.</para>
/// <para>Each method works as its counterpart in <see cref="File"/> or <see cref="StreamReader"/>. When the file
/// system fails the operation, the method throws a <see cref="BuildFailedException"/>, with a message that names
/// the operation and the path. Such a failure is an <see cref="IOException"/>, an
/// <see cref="UnauthorizedAccessException"/>, or a <see cref="SecurityException"/>, for example.</para>
/// <para>A method still throws an <see cref="ArgumentNullException"/> for a <see langword="null"/> argument that
/// it does not accept. An empty path throws an <see cref="ArgumentException"/>.</para>
/// </remarks>
public static partial class UserFile
{
    private static T Read<T>(string path, Func<T> read)
    {
        Guard.IsNotNullOrEmpty(path);
        try
        {
            return read();
        }
        catch (Exception e) when (e.IsIORelatedException)
        {
            throw new BuildFailedException($"Could not read from {path}: {e.Message}", e);
        }
    }

    private static Task<T> ReadAsync<T>(string path, Func<Task<T>> read)
    {
        // Validate before the async state machine starts, so that a bad path throws synchronously,
        // like the BCL async File methods do.
        Guard.IsNotNullOrEmpty(path);
        return ReadAsyncCore(path, read);
    }

    private static async Task<T> ReadAsyncCore<T>(string path, Func<Task<T>> read)
    {
        try
        {
            return await read().ConfigureAwait(false);
        }
        catch (Exception e) when (e.IsIORelatedException)
        {
            throw new BuildFailedException($"Could not read from {path}: {e.Message}", e);
        }
    }

    private static void Write(string path, Action write)
    {
        Guard.IsNotNullOrEmpty(path);
        try
        {
            write();
        }
        catch (Exception e) when (e.IsIORelatedException)
        {
            throw new BuildFailedException($"Could not write to {path}: {e.Message}", e);
        }
    }

    private static Task WriteAsync(string path, Func<Task> write)
    {
        // Validate before the async state machine starts, so that a bad path throws synchronously,
        // like the BCL async File methods do.
        Guard.IsNotNullOrEmpty(path);
        return WriteAsyncCore(path, write);
    }

    private static async Task WriteAsyncCore(string path, Func<Task> write)
    {
        try
        {
            await write().ConfigureAwait(false);
        }
        catch (Exception e) when (e.IsIORelatedException)
        {
            throw new BuildFailedException($"Could not write to {path}: {e.Message}", e);
        }
    }
}
