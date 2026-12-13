// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the settings of the <c>dotnet</c> commands that <c>bv</c> runs. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record DotNetConfig
{
    // The single source of the built-in build configuration: ReleaseConfig.Configuration initializes from it
    // too, so the two defaults cannot drift apart.
    internal const string DefaultConfiguration = "Release";

    /// <summary>
    /// Gets the build configuration of every command except <c>bv release</c>, such as <c>Release</c>.
    /// </summary>
    public string Configuration { get; init; } = DefaultConfiguration;

    /// <summary>
    /// Gets the arguments and environment variables common to every <c>dotnet</c> command of the build pipeline,
    /// and to <c>dotnet nuget push</c>.
    /// </summary>
    /// <remarks>
    /// <para>The property of each command already holds these arguments and variables.</para>
    /// </remarks>
    public DotNetInvocationConfig All { get; init; } = new();

    /// <summary>
    /// Gets the arguments and environment variables of <c>dotnet restore</c>.
    /// </summary>
    /// <value>
    /// <para>The arguments of <see cref="All"/>, then the arguments stated for <c>dotnet restore</c>, then the
    /// forwarded arguments.</para>
    /// <para>A variable stated for <c>dotnet restore</c> replaces the variable of the same name in
    /// <see cref="All"/>.</para>
    /// </value>
    public DotNetInvocationConfig Restore { get; init; } = new();

    /// <summary>
    /// Gets the arguments and environment variables of <c>dotnet build</c>.
    /// </summary>
    /// <value>
    /// <para>The arguments of <see cref="All"/>, then the arguments stated for <c>dotnet build</c>, then the
    /// forwarded arguments.</para>
    /// <para>A variable stated for <c>dotnet build</c> replaces the variable of the same name in
    /// <see cref="All"/>.</para>
    /// </value>
    public DotNetInvocationConfig Build { get; init; } = new();

    /// <summary>
    /// Gets the arguments and environment variables of <c>dotnet test</c>.
    /// </summary>
    /// <value>
    /// <para>The arguments of <see cref="All"/>, then the arguments stated for <c>dotnet test</c>, then the
    /// forwarded arguments.</para>
    /// <para>A variable stated for <c>dotnet test</c> replaces the variable of the same name in
    /// <see cref="All"/>.</para>
    /// </value>
    public DotNetInvocationConfig Test { get; init; } = new();

    /// <summary>
    /// Gets the arguments and environment variables of <c>dotnet pack</c>.
    /// </summary>
    /// <value>
    /// <para>The arguments of <see cref="All"/>, then the arguments stated for <c>dotnet pack</c>, then the
    /// forwarded arguments.</para>
    /// <para>A variable stated for <c>dotnet pack</c> replaces the variable of the same name in
    /// <see cref="All"/>.</para>
    /// </value>
    public DotNetInvocationConfig Pack { get; init; } = new();

    /// <summary>
    /// Gets the arguments and environment variables of <c>dotnet nuget push</c>.
    /// </summary>
    /// <value>
    /// <para>The arguments of <see cref="All"/>, then the arguments stated for <c>dotnet nuget push</c>.</para>
    /// <para>A variable stated for <c>dotnet nuget push</c> replaces the variable of the same name in
    /// <see cref="All"/>.</para>
    /// </value>
    public DotNetInvocationConfig NugetPush { get; init; } = new();
}
