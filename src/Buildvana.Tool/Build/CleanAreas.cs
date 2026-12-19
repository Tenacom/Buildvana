// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;

namespace Buildvana.Tool.Build;

/// <summary>
/// Specifies the areas that a clean of a repository wipes. This enumeration supports a bitwise combination of its member values.
/// </summary>
[Flags]
internal enum CleanAreas
{
    /// <summary>No area.</summary>
    None = 0,

    /// <summary>The <c>bin</c> and <c>obj</c> directories of every project of the solution in the home directory.</summary>
    Build = 1 << 0,

    /// <summary>The <c>artifacts</c> directory in the home directory.</summary>
    Artifacts = 1 << 1,

    /// <summary>The <c>.buildvana-temp</c> directory in the home directory.</summary>
    Scratch = 1 << 2,

    /// <summary>The <c>TestResults</c> directory in the home directory.</summary>
    Test = 1 << 3,

    /// <summary>The build cache of every hook.</summary>
    Hooks = 1 << 4,

    /// <summary>The <c>.vs</c> directory in the home directory.</summary>
    VisualStudio = 1 << 5,

    /// <summary>The <c>_ReSharper.Caches</c> directory in the home directory.</summary>
    ReSharper = 1 << 6,

    /// <summary>
    /// The areas cleaned by default.
    /// </summary>
    Default = Build | Artifacts | Scratch | Test | Hooks,

    /// <summary>All areas.</summary>
    All = Default | VisualStudio | ReSharper,
}
