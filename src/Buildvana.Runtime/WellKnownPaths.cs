// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Runtime;

/// <summary>
/// Provides the paths of the directories and files of Buildvana, relative to the home directory.
/// </summary>
/// <remarks>
/// <para>A path uses <c>/</c> as the separator, on every operating system.</para>
/// </remarks>
public static class WellKnownPaths
{
    /// <summary>
    /// Represents the path of the scratch directory of <c>bv</c>.
    /// </summary>
    /// <remarks>
    /// <para>A file written by a hook in the directory joins neither the release commit nor the post-release commit.</para>
    /// <para><c>bv</c> deletes the directory at the start of every run of a release or build pipeline command.</para>
    /// </remarks>
    public const string ScratchDirectory = ".buildvana-temp";

    /// <summary>
    /// Represents the path of the directory that groups the Buildvana files of the home directory, such as the hooks.
    /// </summary>
    public const string BuildvanaDirectory = ".buildvana";

    /// <summary>
    /// Represents the path of the directory that holds the hooks.
    /// </summary>
    public const string HooksDirectory = BuildvanaDirectory + "/hooks";

    /// <summary>
    /// Represents the path of the directory that holds the args files of hooks.
    /// </summary>
    public const string HookArgsDirectory = ScratchDirectory + "/hook-args";

    /// <summary>
    /// Returns the path of the hook for a context and an event.
    /// </summary>
    /// <param name="context">The context of the hook, such as <c>release</c>.</param>
    /// <param name="event">The event of the hook, such as <c>post-pack</c>.</param>
    /// <returns>The path of the hook, such as <c>.buildvana/hooks/release/post-pack.cs</c>.</returns>
    /// <seealso cref="IHookEvent"/>
    public static string GetHookFile(string context, string @event)
        => $"{HooksDirectory}/{context}/{@event}.cs";

    /// <summary>
    /// Returns the path of the args file for the hook of a context and an event.
    /// </summary>
    /// <param name="context">The context of the hook, such as <c>release</c>.</param>
    /// <param name="event">The event of the hook, such as <c>post-pack</c>.</param>
    /// <returns>The path of the args file, such as <c>.buildvana-temp/hook-args/release/post-pack.json</c>.</returns>
    /// <remarks>
    /// <para><c>bv</c> writes the file before each run of the hook, and leaves it in place after the run.</para>
    /// </remarks>
    /// <seealso cref="IHookEvent"/>
    public static string GetHookArgsFile(string context, string @event)
        => $"{HookArgsDirectory}/{context}/{@event}.json";
}
