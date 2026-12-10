// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core.Configuration;
using Buildvana.Core.HomeDirectory;
using Buildvana.Runtime;
using Buildvana.Tool.Infrastructure;
using Buildvana.Tool.Services.Dependencies;
using Buildvana.Tool.Services.Solution;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Hooks;

/// <summary>
/// Assembles the args for the <c>deps/post-update</c> hook (see <see cref="PostUpdateHookArgs"/>).
/// </summary>
/// <param name="home">The home directory provider.</param>
/// <param name="configProvider">The provider of the configuration file this run reads.</param>
/// <param name="configuration">The resolved configuration of the run.</param>
/// <param name="solutions">The reader of the model of the solution's projects.</param>
/// <param name="sidecars">The reader of the generated transitive override files.</param>
/// <remarks>
/// <para>The additional package groups are a section of their own here, where the resolution keeps their
/// pins among the package ones: a hook reads a group by the caption its configuration gives it.</para>
/// </remarks>
internal sealed class PostUpdateHookArgsFactory(
    IHomeDirectoryProvider home,
    BuildvanaJsonConfigProvider configProvider,
    BuildvanaConfig configuration,
    SolutionInfoReader solutions,
    SidecarReader sidecars)
    : HookArgsFactory<PostUpdateHookArgs>(home, configProvider, configuration, solutions)
{
    /// <summary>
    /// Creates the args for a <c>deps/post-update</c> hook run.
    /// </summary>
    /// <param name="resolution">What the run made of every pin.</param>
    /// <param name="check">Whether the run reports what it would do and changes nothing.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the evaluation of the
    /// projects.</param>
    /// <returns>A <see cref="Task{TResult}"/> representing the ongoing operation, whose result is a newly-created
    /// <see cref="PostUpdateHookArgs"/> instance.</returns>
    /// <remarks>
    /// <para>The command builds nothing, so the projects are evaluated in <see cref="DotNetConfig.Configuration"/>,
    /// the configuration of the build pipeline.</para>
    /// </remarks>
    public async Task<PostUpdateHookArgs> CreateAsync(
        DependencyResolution resolution,
        bool check,
        CancellationToken cancellationToken = default)
    {
        Guard.IsNotNull(resolution);
        var solution = await ReadSolutionAsync(Configuration.DotNet.Configuration, cancellationToken).ConfigureAwait(false);
        return new() {
            RuntimeInfo = CreateRuntimeInfo(CommonPaths.AllArtifacts),
            Solution = solution,
            Check = check,
            NetSdk = resolution.NetSdk is { } netSdk ? ResultOf(netSdk) : null,
            Sdks = ResultsOf(resolution.Sdks),
            Tools = ResultsOf(resolution.Tools),
            Packages = ResultsOf(resolution.Packages.Where(static package => package.Declaration.GroupCaption is null)),
            AdditionalPackages = [
                .. GroupedDeclarations(resolution.Packages)
                    .GroupBy(static grouped => grouped.Caption, static grouped => grouped.Resolution)
                    .Select(static group => new AdditionalPackagesResult { Caption = group.Key, Results = ResultsOf(group) }),
            ],

            // The files as they stand, whatever the run did to them: an apply run managing the packages
            // scope has just rewritten them, and every other run reports what the last one wrote.
            Overrides = OverridesOf(sidecars.Read()),
        };
    }

    private static IEnumerable<(string Caption, VersionResolution Resolution)> GroupedDeclarations(IEnumerable<VersionResolution> resolutions)
    {
        foreach (var resolution in resolutions)
        {
            if (resolution.Declaration.GroupCaption is { } caption)
            {
                yield return (caption, resolution);
            }
        }
    }

    private static IReadOnlyList<TransitiveOverride> OverridesOf(IReadOnlyList<TransitiveOverrideEntry> entries)
    {
        return [
            .. entries.Select(static entry => new TransitiveOverride {
                PackageId = entry.PackageId,
                Version = entry.Version,
                DeclaringFile = entry.DeclaringFile,
            }),
        ];
    }

    private static IReadOnlyList<DependencyResult> ResultsOf(IEnumerable<VersionResolution> resolutions) => [.. resolutions.Select(ResultOf)];

    private static DependencyResult ResultOf(VersionResolution resolution)
        => new() {
            Id = resolution.Declaration.Id,
            DeclaringFile = resolution.Declaration.DeclaringFile,
            CurrentVersion = resolution.Declaration.VersionText,
            Target = Text(resolution.Target),
            State = StateOf(resolution.State),
            LatestStable = Text(resolution.LatestStable),
            LatestPreview = Text(resolution.LatestPreview),
            Policy = resolution.Policy.ToString(),
        };

    private static DependencyResult ResultOf(NetSdkResolution netSdk)
        => new() {
            DeclaringFile = GlobalJsonDeclarationReader.RelativePath,
            CurrentVersion = netSdk.Baseline.VersionText,
            Target = Text(netSdk.Target),
            State = StateOf(netSdk.State),
            LatestStable = Text(netSdk.LatestStable),
            LatestPreview = Text(netSdk.LatestPreview),
            Policy = netSdk.Policy.ToString(),
        };

    private static string? Text(NuGetVersion? version) => version?.ToNormalizedString();

    private static DependencyResultState StateOf(VersionResolutionState state)
        => state switch {
            VersionResolutionState.UpToDate => DependencyResultState.UpToDate,
            VersionResolutionState.Updated => DependencyResultState.Updated,
            VersionResolutionState.Disabled => DependencyResultState.Disabled,
            VersionResolutionState.Unmanaged => DependencyResultState.Unmanaged,
            VersionResolutionState.Skipped => DependencyResultState.Skipped,
            _ => DependencyResultState.Held,
        };
}
