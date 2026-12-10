// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.IO;
using System.Text;

namespace Buildvana.Core.IO;

partial class UserFile
{
    /// <summary>
    /// Opens an existing file for reading.
    /// </summary>
    /// <param name="path">The file to open for reading.</param>
    /// <returns>A read-only <see cref="FileStream"/> on the specified file.</returns>
    /// <exception cref="BuildFailedException">The file could not be opened.</exception>
    /// <remarks>
    /// <para>Only the opening of the file throws a <see cref="BuildFailedException"/>. A read from the returned
    /// stream throws the exceptions of <see cref="FileStream"/>, such as an <see cref="IOException"/>.</para>
    /// </remarks>
    public static FileStream OpenRead(string path)
        => Read(path, () => File.OpenRead(path));

    /// <summary>
    /// Opens an existing UTF-8 encoded text file for reading.
    /// </summary>
    /// <param name="path">The file to open for reading.</param>
    /// <returns>A <see cref="StreamReader"/> on the specified file.</returns>
    /// <exception cref="BuildFailedException">The file could not be opened.</exception>
    /// <remarks>
    /// <para>Only the opening of the file throws a <see cref="BuildFailedException"/>. A read from the returned
    /// reader throws the exceptions of <see cref="StreamReader"/>, such as an <see cref="IOException"/>.</para>
    /// </remarks>
    public static StreamReader OpenText(string path)
        => Read(path, () => new StreamReader(path));

    /// <summary>
    /// Opens an existing text file for reading with the specified encoding.
    /// </summary>
    /// <param name="path">The file to open for reading.</param>
    /// <param name="encoding">The encoding applied to the contents of the file.</param>
    /// <param name="detectEncodingFromByteOrderMarks"><see langword="true"/> to let a byte order mark at the
    /// beginning of the file override <paramref name="encoding"/>; otherwise, <see langword="false"/>.</param>
    /// <returns>A <see cref="StreamReader"/> on the specified file.</returns>
    /// <exception cref="BuildFailedException">The file could not be opened.</exception>
    /// <remarks>
    /// <para>Only the opening of the file throws a <see cref="BuildFailedException"/>. A read from the returned
    /// reader throws the exceptions of <see cref="StreamReader"/>, such as an <see cref="IOException"/>.</para>
    /// </remarks>
    public static StreamReader OpenText(string path, Encoding encoding, bool detectEncodingFromByteOrderMarks = true)
        => Read(path, () => new StreamReader(path, encoding, detectEncodingFromByteOrderMarks));
}
