// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the args of the <c>deps/post-update</c> hook.
/// </summary>
/// <remarks>
/// <para><c>bv dependencies update</c> and <c>bv dependencies prune</c> run the hook, in a check run too. The
/// hook runs even when the run changes nothing. <c>bv dependencies prune</c> runs no hook when it leaves out the
/// <c>packages</c> scope.</para>
/// <para>In an apply run, the files hold every change of the run when the hook runs, except the <c>sdk</c>
/// section of <c>global.json</c>. That section still states the old .NET SDK version, and <see cref="NetSdk"/>
/// holds the target version.</para>
/// <para>A later version of <c>bv</c> may add a property, but does not remove a property or change its meaning.
/// An added property may be required. An args file written by an earlier version then fails to load, until the
/// command runs again and rewrites the file.</para>
/// </remarks>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record PostUpdateHookArgs : HookArgs, IHookEvent
{
    /// <summary>The name of the context this hook's event belongs to.</summary>
    public const string Context = "deps";

    /// <summary>The name of the event that triggers this hook.</summary>
    public const string Event = "post-update";

    /// <inheritdoc/>
    static string IHookEvent.Context => Context;

    /// <inheritdoc/>
    static string IHookEvent.Event => Event;

    /// <summary>
    /// Gets a value indicating whether the run reports what an apply run would change, and changes no file.
    /// </summary>
    /// <remarks>
    /// <para>In a check run, the hook exits with 1 when it would change a file. The command then returns 1.</para>
    /// <para>Any other nonzero exit code is a failure of the hook, and so is 1 in an apply run.</para>
    /// </remarks>
    public required bool Check { get; init; }

    /// <summary>
    /// Gets the result for the .NET SDK version stated in <c>global.json</c>, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    /// <para>The value is <see langword="null"/> when the run leaves out the <c>netsdk</c> scope. It is also
    /// <see langword="null"/> when <c>global.json</c> states no .NET SDK version.</para>
    /// </remarks>
    public DependencyResult? NetSdk { get; init; }

    /// <summary>Gets the results for the MSBuild project SDKs.</summary>
    public required IReadOnlyList<DependencyResult> Sdks { get; init; }

    /// <summary>Gets the results for the .NET local tools.</summary>
    public required IReadOnlyList<DependencyResult> Tools { get; init; }

    /// <summary>
    /// Gets the results for the NuGet packages outside the additional package groups.
    /// </summary>
    public required IReadOnlyList<DependencyResult> Packages { get; init; }

    /// <summary>
    /// Gets the results for the additional package groups, one entry per group with a version declaration.
    /// </summary>
    /// <remarks>
    /// <para>Find a group by its <see cref="AdditionalPackagesResult.Caption"/>. The order of the entries may
    /// differ from the order in <c>buildvana.jsonc</c>.</para>
    /// </remarks>
    public required IReadOnlyList<AdditionalPackagesResult> AdditionalPackages { get; init; }

    /// <summary>
    /// Gets the entries of the transitive override files, as the files stand when the hook runs.
    /// </summary>
    /// <remarks>
    /// <para>An apply run with the <c>packages</c> scope rewrites the files before the hook runs. Any other run
    /// leaves the files as the last such apply run wrote them.</para>
    /// </remarks>
    public IReadOnlyList<TransitiveOverride> Overrides { get; init; } = [];

    /// <summary>
    /// Loads the args of the current run of the hook from its args file.
    /// </summary>
    /// <param name="homeDirectory">The home directory, or <see langword="null"/> for the current directory.
    /// A hook runs from the home directory.</param>
    /// <returns>The args of the hook.</returns>
    /// <exception cref="BuildvanaRuntimeException">
    /// <para>The args file does not exist, because <c>bv</c> has not run the hook in this repository, or the
    /// home directory is wrong.</para>
    /// <para>- or -</para>
    /// <para>The args file cannot be read.</para>
    /// <para>- or -</para>
    /// <para>The args file does not hold valid args.</para>
    /// </exception>
    public static PostUpdateHookArgs Load(string? homeDirectory = null)
        => Load(BuildvanaJsonContext.Default.PostUpdateHookArgs, homeDirectory);
}
