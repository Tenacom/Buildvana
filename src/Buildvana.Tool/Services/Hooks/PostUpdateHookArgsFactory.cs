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
/// Creates the <see cref="PostUpdateHookArgs"/> of the <c>deps/post-update</c> hook.
/// </summary>
/// <param name="home">The provider of the home directory.</param>
/// <param name="configProvider">The provider of <c>buildvana.jsonc</c>.</param>
/// <param name="configuration">The resolved configuration of the run.</param>
/// <param name="solutions">The reader of the projects of the solution.</param>
/// <param name="sidecars">The reader of the transitive override files.</param>
internal sealed class PostUpdateHookArgsFactory(
    IHomeDirectoryProvider home,
    BuildvanaJsonConfigProvider configProvider,
    BuildvanaConfig configuration,
    SolutionInfoReader solutions,
    SidecarReader sidecars)
    : HookArgsFactory<PostUpdateHookArgs>(home, configProvider, configuration, solutions)
{
    /// <summary>
    /// Asynchronously creates the args of a run of the hook.
    /// </summary>
    /// <param name="resolution">The resolutions of the version declarations.</param>
    /// <param name="check"><see langword="true"/> for a check run; otherwise, <see langword="false"/>.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the evaluation of the
    /// projects.</param>
    /// <returns>A task whose result is the args.</returns>
    /// <exception cref="Buildvana.Core.BuildFailedException">
    /// <para>The solution file could not be parsed.</para>
    /// <para>- or -</para>
    /// <para>MSBuild could not evaluate the projects.</para>
    /// <para>- or -</para>
    /// <para>A file could not be read, or a directory could not be enumerated.</para>
    /// </exception>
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
