// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.IO;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Represents the file-based apps of a repository, as declared in
/// <see cref="Buildvana.Runtime.BuildvanaConfig.FileBasedApps"/>.
/// </summary>
/// <remarks>
/// <para>The scope tests the path of a file alone. A <c>.cs</c> file outside the patterns is not a file-based
/// app, even when it has <c>#:</c> directives.</para>
/// </remarks>
internal sealed class FileBasedAppScope
{
    private readonly PathPatternSet _patterns;

    private FileBasedAppScope(PathPatternSet patterns)
    {
        _patterns = patterns;
    }

    /// <summary>
    /// Creates a scope from its patterns.
    /// </summary>
    /// <param name="patterns">The patterns of the file-based apps, in gitignore syntax.</param>
    /// <returns>The scope.</returns>
    public static FileBasedAppScope Parse(IReadOnlyList<string> patterns) => new(PathPatternSet.Parse(patterns));

    /// <summary>
    /// Determines whether a file is a file-based app of the scope.
    /// </summary>
    /// <param name="relativePath">The path of the file, relative to the home directory, with forward slashes.</param>
    /// <returns><see langword="true"/> if the file is a <c>.cs</c> file selected by the patterns; otherwise,
    /// <see langword="false"/>.</returns>
    public bool Contains(string relativePath)
    {
        Guard.IsNotNull(relativePath);

        // The patterns may also select files that are not C# files. Only a .cs file can be a file-based app.
        return string.Equals(Path.GetExtension(relativePath), ".cs", StringComparison.OrdinalIgnoreCase)
            && _patterns.Contains(relativePath);
    }
}
