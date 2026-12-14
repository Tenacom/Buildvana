// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the args of the <c>deps/post-update</c> hook. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record PostUpdateHookArgs : HookArgs, IHookEvent
{
    /// <summary>
    /// Represents the context of the hook.
    /// </summary>
    public const string Context = "deps";

    /// <summary>
    /// Represents the event of the hook.
    /// </summary>
    public const string Event = "post-update";

    /// <inheritdoc/>
    static string IHookEvent.Context => Context;

    /// <inheritdoc/>
    static string IHookEvent.Event => Event;

    /// <summary>
    /// Gets a value indicating whether the run is a check run, which reports its changes without making them.
    /// </summary>
    /// <remarks>
    /// <para>When the value is <see langword="true"/>, exit code 1 from the hook means that the hook would change
    /// something. Otherwise, exit code 1 is a failure.</para>
    /// </remarks>
    public required bool Check { get; init; }

    /// <summary>
    /// Gets the result for the .NET SDK version stated in <c>global.json</c>, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    /// <para>The value is <see langword="null"/> when the run did not select the <c>netsdk</c> scope.</para>
    /// <para>The value is also <see langword="null"/> when <c>global.json</c> states no .NET SDK version.</para>
    /// </remarks>
    public DependencyResult? NetSdk { get; init; }

    /// <summary>
    /// Gets the results for the version declarations of the MSBuild project SDKs, or an empty list when the run did
    /// not select the <c>sdks</c> scope.
    /// </summary>
    public required IReadOnlyList<DependencyResult> Sdks { get; init; }

    /// <summary>
    /// Gets the results for the version declarations of the .NET local tools, or an empty list when the run did not
    /// select the <c>tools</c> scope.
    /// </summary>
    public required IReadOnlyList<DependencyResult> Tools { get; init; }

    /// <summary>
    /// Gets the results for the version declarations of the packages outside the additional package groups, or an
    /// empty list when the run did not select the <c>packages</c> scope.
    /// </summary>
    public required IReadOnlyList<DependencyResult> Packages { get; init; }

    /// <summary>
    /// Gets the results for the additional package groups, or an empty list when the run did not select the
    /// <c>packages</c> scope.
    /// </summary>
    /// <remarks>
    /// <para>A group without a version declaration has no entry.</para>
    /// <para>The order of the entries may differ from the order of the groups in the configuration file, so find a group
    /// by its caption.</para>
    /// </remarks>
    public required IReadOnlyList<AdditionalPackagesResult> AdditionalPackages { get; init; }

    /// <summary>
    /// Gets the transitive overrides stated in the transitive override files, as the files stand when the hook runs.
    /// </summary>
    public IReadOnlyList<TransitiveOverride> Overrides { get; init; } = [];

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
    /// <para>The JSON object does not match the members of <see cref="PostUpdateHookArgs"/>.</para>
    /// </exception>
    public static PostUpdateHookArgs Load(string? homeDirectory = null)
        => Load(BuildvanaJsonContext.Default.PostUpdateHookArgs, homeDirectory);
}
