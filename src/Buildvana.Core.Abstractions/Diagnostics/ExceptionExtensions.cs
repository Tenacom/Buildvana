// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.IO;
using System.Security;

namespace Buildvana.Core.Diagnostics;

/// <summary>
/// Provides extension members for <see cref="Exception"/> instances: classification of exceptions
/// as I/O-related.
/// </summary>
#pragma warning disable CA1034 // Nested types should not be visible — false positive on C# 14 extension blocks; fixed in .NET 11, backport to .NET 10 requested in https://github.com/dotnet/sdk/issues/53984
#pragma warning disable CA1708 // Identifiers should differ by more than case — false positive on classes with C# 14 extension blocks; fixed in .NET 11, https://github.com/dotnet/sdk/issues/51716
public static class ExceptionExtensions
{
    extension(Exception @this)
    {
        /// <summary>
        /// <para>Gets a value indicating whether the exception is one the environment raises when it
        /// denies or fails an I/O operation: an <see cref="IOException"/>, an
        /// <see cref="UnauthorizedAccessException"/>, a <see cref="SecurityException"/>, a
        /// <see cref="NotSupportedException"/>, or an <see cref="ArgumentException"/> other than
        /// <see cref="ArgumentNullException"/>.</para>
        /// <para>The last three account for malformed paths, which reach I/O operations through
        /// user-authored input and deserve the same clean failure as a denied access.</para>
        /// </summary>
        /// <remarks>
        /// <para>Several common I/O failure types need no explicit mention because they derive from
        /// <see cref="IOException"/>: <see cref="DirectoryNotFoundException"/>,
        /// <c>DriveNotFoundException</c>, <see cref="EndOfStreamException"/>, <c>FileLoadException</c>,
        /// <see cref="FileNotFoundException"/>, <see cref="PathTooLongException"/>, and
        /// <c>PipeException</c>.</para>
        /// </remarks>
        public bool IsIORelatedException
            => @this is UnauthorizedAccessException
                or NotSupportedException
                or (ArgumentException and not ArgumentNullException)
                or SecurityException
                or IOException;
    }
}
