// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the args of the <c>release/post-release</c> hook. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record PostReleaseHookArgs : HookArgs, IHookEvent
{
    /// <summary>
    /// Represents the context of the hook.
    /// </summary>
    public const string Context = "release";

    /// <summary>
    /// Represents the event of the hook.
    /// </summary>
    public const string Event = "post-release";

    /// <inheritdoc/>
    static string IHookEvent.Context => Context;

    /// <inheritdoc/>
    static string IHookEvent.Event => Event;

    /// <summary>
    /// Gets information about the versions of the release.
    /// </summary>
    public required ReleaseInfo Release { get; init; }

    /// <summary>
    /// Gets the packages produced by the release, from package id to version.
    /// </summary>
    public required IReadOnlyDictionary<string, string> ProducedPackages { get; init; }

    /// <summary>
    /// Gets a value indicating whether the release rewrites the references to the produced packages, after the hook ends.
    /// </summary>
    public required bool Dogfooding { get; init; }

    /// <summary>
    /// Reads the args that <c>bv</c> wrote for the hook.
    /// </summary>
    /// <param name="homeDirectory">The path of the home directory, or <see langword="null"/> or the empty string
    /// to use the current directory.</param>
    /// <returns>The args of the hook.</returns>
    /// <exception cref="BuildvanaRuntimeException">
    /// <para>The args file does not exist.</para>
    /// <para>- or -</para>
    /// <para>The args file could not be read.</para>
    /// <para>- or -</para>
    /// <para>The args file does not hold a JSON object.</para>
    /// <para>- or -</para>
    /// <para>The JSON object does not match the members of <see cref="PostReleaseHookArgs"/>.</para>
    /// </exception>
    public static PostReleaseHookArgs Load(string? homeDirectory = null)
        => Load(BuildvanaJsonContext.Default.PostReleaseHookArgs, homeDirectory);
}
