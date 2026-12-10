// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.IO;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Core.IO;

partial class UserFile
{
    /// <summary>
    /// Determines whether the given path refers to an existing file.
    /// </summary>
    /// <param name="path">The path to test.</param>
    /// <returns><see langword="true"/> if <paramref name="path"/> refers to an existing file; otherwise,
    /// <see langword="false"/>.</returns>
    /// <remarks>
    /// <para>When the file system cannot complete the check, the method returns <see langword="false"/>, and throws
    /// no <see cref="BuildFailedException"/>.</para>
    /// </remarks>
    public static bool Exists(string path)
    {
        Guard.IsNotNullOrEmpty(path);
        return File.Exists(path);
    }
}
