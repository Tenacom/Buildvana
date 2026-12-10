// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Core.HomeDirectory;

/// <summary>
/// Provides the absolute path of the home directory, either discovered or received from an MSBuild task.
/// </summary>
/// <remarks>
/// <para>Implementations are required to defer any work that may fail (such as filesystem discovery)
/// until <see cref="HomeDirectory"/> is read for the first time, and to cache the result thereafter.
/// Use <see cref="HomeDirectoryProvider"/> as a base class to obtain those semantics for free.</para>
/// </remarks>
public interface IHomeDirectoryProvider
{
    /// <summary>
    /// Gets the absolute path of the home directory.
    /// </summary>
    /// <remarks>
    /// <para>If the home directory cannot be resolved, a <see cref="BuildFailedException"/> is thrown.</para>
    /// </remarks>
    string HomeDirectory { get; }
}
