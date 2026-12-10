// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.ComponentModel;
using Buildvana.Tool.CommandLine;
using Buildvana.Tool.Services.Dependencies;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Commands;

/// <summary>
/// Represents the options of <c>bv dependencies prune</c>.
/// </summary>
/// <remarks>
/// <para>The options that select scopes repeat those of <see cref="DependenciesSettings"/>. The help renderer
/// and the argument validator read only the properties declared by the settings type itself.</para>
/// </remarks>
internal sealed class DependenciesPruneSettings
{
    /// <summary>Gets a value indicating whether the command line selects the <c>netsdk</c> scope.</summary>
    [BvOption("--netsdk")]
    [Description("Manage the .NET SDK version stated in global.json.")]
    public bool NetSdk { get; init; }

    /// <summary>Gets a value indicating whether the command line selects the <c>sdks</c> scope.</summary>
    [BvOption("--sdks")]
    [Description("Manage the MSBuild project SDKs.")]
    public bool Sdks { get; init; }

    /// <summary>Gets a value indicating whether the command line selects the <c>tools</c> scope.</summary>
    [BvOption("--tools")]
    [Description("Manage the .NET local tools.")]
    public bool Tools { get; init; }

    /// <summary>Gets a value indicating whether the command line selects the <c>packages</c> scope.</summary>
    [BvOption("--packages")]
    [Description("Manage the NuGet packages.")]
    public bool Packages { get; init; }

    /// <summary>Gets a value indicating whether the command line leaves out the <c>netsdk</c> scope.</summary>
    [BvOption("--no-netsdk")]
    [Description("Leave the .NET SDK version alone.")]
    public bool NoNetSdk { get; init; }

    /// <summary>Gets a value indicating whether the command line leaves out the <c>sdks</c> scope.</summary>
    [BvOption("--no-sdks")]
    [Description("Leave the MSBuild project SDKs alone.")]
    public bool NoSdks { get; init; }

    /// <summary>Gets a value indicating whether the command line leaves out the <c>tools</c> scope.</summary>
    [BvOption("--no-tools")]
    [Description("Leave the .NET local tools alone.")]
    public bool NoTools { get; init; }

    /// <summary>Gets a value indicating whether the command line leaves out the <c>packages</c> scope.</summary>
    [BvOption("--no-packages")]
    [Description("Leave the NuGet packages alone.")]
    public bool NoPackages { get; init; }

    /// <summary>Gets a value indicating whether the run reports the orphaned versions and removes none.</summary>
    [BvOption("--check")]
    [Description("Report the orphaned versions, remove none, and exit 1 when there is at least one.")]
    public bool Check { get; init; }

    /// <summary>Gets the scopes named by the options that select scopes, such as <c>--netsdk</c>.</summary>
    public IReadOnlyList<DependencyScope> Included => DependencyScopeFlags.Of(NetSdk, Sdks, Tools, Packages);

    /// <summary>Gets the scopes named by the options that leave scopes out, such as <c>--no-netsdk</c>.</summary>
    public IReadOnlyList<DependencyScope> Excluded => DependencyScopeFlags.Of(NoNetSdk, NoSdks, NoTools, NoPackages);

    /// <summary>
    /// Creates the options of <c>bv dependencies prune</c> from the option tokens of the command line.
    /// </summary>
    /// <param name="options">The option tokens of the command line.</param>
    /// <returns>The options.</returns>
    /// <remarks>
    /// <para>The method ignores a token of an unknown option. Reject unknown options before the call, as
    /// <c>CommandArgumentValidator</c> does.</para>
    /// </remarks>
    public static DependenciesPruneSettings Parse(IReadOnlyList<string> options)
    {
        Guard.IsNotNull(options);
        var reader = new CliOptionReader(options);
        return new DependenciesPruneSettings {
            NetSdk = reader.ReadFlag("--netsdk"),
            Sdks = reader.ReadFlag("--sdks"),
            Tools = reader.ReadFlag("--tools"),
            Packages = reader.ReadFlag("--packages"),
            NoNetSdk = reader.ReadFlag("--no-netsdk"),
            NoSdks = reader.ReadFlag("--no-sdks"),
            NoTools = reader.ReadFlag("--no-tools"),
            NoPackages = reader.ReadFlag("--no-packages"),
            Check = reader.ReadFlag("--check"),
        };
    }
}
