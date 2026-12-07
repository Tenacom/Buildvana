// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Infrastructure.Delegation;

/// <summary>
/// The kind of installation the running bv executes from, inferred from its base directory by
/// <see cref="InstallLayoutDetector"/>. The layouts are not contractual SDK surface, so detection degrades to
/// <see cref="Unknown"/> for anything unrecognized; see each member for how the delegation decision treats it.
/// </summary>
/// <remarks>
/// <para>The layout matters only when the version of the running bv equals the version of the local bv. With two
/// different versions, the running bv always delegates.</para>
/// <para>Equal versions do not mean equal files. A version comparison ignores build metadata, so a bv built from
/// a working tree has the version of the published package it descends from. A private feed can also publish a
/// version a second time.</para>
/// <para>Only <see cref="PackageCache"/> therefore runs in place on an equal version. With that layout, the
/// running bv executes from the files that <c>dotnet tool run</c> would start. Every other layout
/// delegates.</para>
/// </remarks>
internal enum InstallLayout
{
    /// <summary>
    /// bv executes from an extracted NuGet package (<c>…/bv/&lt;version&gt;/tools/&lt;tfm&gt;/&lt;rid&gt;/</c>),
    /// as a bv started with <c>dotnet bv</c> or with <c>dnx</c> does. When its version equals the version of the
    /// local bv, it is the local bv, and it runs in place. A delegation would start the same files again.
    /// </summary>
    PackageCache,

    /// <summary>
    /// bv executes from a tool store (<c>…/.store/bv/&lt;version&gt;/…</c>), as a global install
    /// (<c>dotnet tool install -g</c>) and a <c>--tool-path</c> install do. It is never the local bv, so it
    /// always delegates.
    /// </summary>
    ToolStore,

    /// <summary>
    /// The base directory matches no known layout. bv delegates, as it does from a tool store. When the running
    /// bv was the local bv after all, the delegation costs one more process, and the delegated run never
    /// delegates again.
    /// </summary>
    Unknown,
}
