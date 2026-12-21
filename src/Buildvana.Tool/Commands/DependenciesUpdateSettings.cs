// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using Buildvana.Core;
using Buildvana.Tool.CommandLine;
using Buildvana.Tool.Services.Dependencies;
using Louis.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Commands;

/// <summary>
/// Represents the options and arguments of <c>bv dependencies update</c>.
/// </summary>
/// <remarks>
/// <para>The options that select scopes repeat those of <see cref="DependenciesSettings"/>. The help renderer
/// and the argument validator read only the properties declared by the settings type itself.</para>
/// </remarks>
internal sealed class DependenciesUpdateSettings
{
    /// <summary>Gets the package id patterns of the command line, or an empty list for every package id.</summary>
    [BvArgument("[ID...]")]
    [Description("Package ids, or globs, naming the pins to manage. Every pin, when none is given.")]
    public IReadOnlyList<string> Filters { get; init; } = [];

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

    /// <summary>Gets a value indicating whether the run reports what an apply run would change, and changes no file.</summary>
    [BvOption("--check")]
    [Description("Report what would change, change nothing, and exit 1 when anything would.")]
    public bool Check { get; init; }

    /// <summary>Gets a value indicating whether the report lists the up-to-date and skipped version declarations too.</summary>
    [BvOption("--all")]
    [Description("List every pin in the report, not only the ones with news. Only with --check.")]
    public bool All { get; init; }

    /// <summary>Gets the version stated with <c>--to</c>, or <see langword="null"/> for none.</summary>
    [BvOption("--to <VERSION>")]
    [Description("Set the named pins to this version, whatever their policy says. Downgrades included.")]
    public NuGetVersion? To { get; init; }

    /// <summary>Gets a value indicating whether the named pins move to the latest version, whatever the kind of their policy.</summary>
    [BvOption("--latest")]
    [Description("Move the named pins to the latest version, past their policy. Prereleases only under a policy ending in '-'.")]
    public bool Latest { get; init; }

    /// <summary>Gets the scopes named by the options that select scopes, such as <c>--netsdk</c>.</summary>
    public IReadOnlyList<DependencyScope> Included => DependencyScopeFlags.Of(NetSdk, Sdks, Tools, Packages);

    /// <summary>Gets the scopes named by the options that leave scopes out, such as <c>--no-netsdk</c>.</summary>
    public IReadOnlyList<DependencyScope> Excluded => DependencyScopeFlags.Of(NoNetSdk, NoSdks, NoTools, NoPackages);

    /// <summary>
    /// Creates the options and arguments of <c>bv dependencies update</c> from the tokens of the command line.
    /// </summary>
    /// <param name="positionals">The positional tokens of the command line.</param>
    /// <param name="options">The option tokens of the command line.</param>
    /// <returns>The options and arguments.</returns>
    /// <exception cref="BuildFailedException">
    /// <para><c>--to</c> has no value, or a value that is not a version.</para>
    /// <para>- or -</para>
    /// <para><c>--all</c> comes without <c>--check</c>.</para>
    /// <para>- or -</para>
    /// <para><c>--to</c> or <c>--latest</c> comes with <c>--check</c>.</para>
    /// <para>- or -</para>
    /// <para><c>--to</c> and <c>--latest</c> come together.</para>
    /// <para>- or -</para>
    /// <para><c>--netsdk</c> comes with a package id pattern.</para>
    /// <para>- or -</para>
    /// <para><c>--to</c> comes with more than one package id pattern, or with a pattern that holds <c>*</c>.</para>
    /// </exception>
    /// <remarks>
    /// <para>The method ignores a token of an unknown option. Reject unknown options before the call, as
    /// <c>CommandArgumentValidator</c> does.</para>
    /// </remarks>
    public static DependenciesUpdateSettings Parse(IReadOnlyList<string> positionals, IReadOnlyList<string> options)
    {
        Param.NotNull(positionals);
        Param.NotNull(options);
        var reader = new CliOptionReader(options);
        var settings = new DependenciesUpdateSettings {
            Filters = [.. positionals],
            NetSdk = reader.ReadFlag("--netsdk"),
            Sdks = reader.ReadFlag("--sdks"),
            Tools = reader.ReadFlag("--tools"),
            Packages = reader.ReadFlag("--packages"),
            NoNetSdk = reader.ReadFlag("--no-netsdk"),
            NoSdks = reader.ReadFlag("--no-sdks"),
            NoTools = reader.ReadFlag("--no-tools"),
            NoPackages = reader.ReadFlag("--no-packages"),
            Check = reader.ReadFlag("--check"),
            All = reader.ReadFlag("--all"),
            To = ParseVersion(reader.ReadValue("--to")),
            Latest = reader.ReadFlag("--latest"),
        };

        Validate(settings);
        return settings;
    }

    private static NuGetVersion? ParseVersion(string? text)
    {
        if (text is null)
        {
            return null;
        }

        return NuGetVersion.TryParse(text, out var version)
            ? version
            : BuildFailedException.ThrowNew<NuGetVersion>(ExitCodes.Usage, $"'{text}' is not a version.");
    }

    private static void Validate(DependenciesUpdateSettings settings)
    {
        if (settings is { All: true, Check: false })
        {
            BuildFailedException.ThrowNew(
                ExitCodes.Usage,
                "--all lists what a check run would otherwise leave out, so it goes with --check.");
        }

        if (settings.To is not null && settings.Check)
        {
            BuildFailedException.ThrowNew(ExitCodes.Usage, "--to states a version to write, so it does not go with --check.");
        }

        if (settings is { Latest: true, To: not null })
        {
            BuildFailedException.ThrowNew(
                ExitCodes.Usage,
                "--latest and --to each say where the named pins go, so they do not go together.");
        }

        if (settings is { Latest: true, Check: true })
        {
            BuildFailedException.ThrowNew(
                ExitCodes.Usage,
                "--latest moves the named pins past their policy, so it does not go with --check.");
        }

        if (settings is { NetSdk: true, Filters.Count: > 0 })
        {
            BuildFailedException.ThrowNew(
                ExitCodes.Usage,
                "The .NET SDK has no package id, so --netsdk does not go with an argument naming pins.");
        }

        if (settings.To is not null && settings.Filters.Count > 1)
        {
            BuildFailedException.ThrowNew(ExitCodes.Usage, "--to states the version of one package id, so it takes one argument at most.");
        }

        if (settings.To is not null && settings.Filters is [var filter] && filter.Contains('*', StringComparison.Ordinal))
        {
            BuildFailedException.ThrowNew(
                ExitCodes.Usage,
                $"--to states the version of one package, so '{filter}' must be an id, not a pattern.");
        }
    }
}
