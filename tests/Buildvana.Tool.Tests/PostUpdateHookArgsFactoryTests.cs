// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;
using Buildvana.Core.Configuration;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Process;
using Buildvana.Core.Testing;
using Buildvana.Runtime;
using Buildvana.Tool.Services.Dependencies;
using Buildvana.Tool.Services.Hooks;
using Buildvana.Tool.Services.Solution;
using NuGet.Versioning;

internal sealed class PostUpdateHookArgsFactoryTests
{
    [Test]
    public async Task Create_StatesWhatTheRunMadeOfEveryScope()
    {
        using var home = new TempHome();
        var resolution = new DependencyResolution {
            NetSdk = new NetSdkResolution {
                Baseline = NetSdkBaseline.Create("10.0.100", allowPrerelease: false),
                Policy = NetSdkPolicy(),
                State = VersionResolutionState.Updated,
                WritesAllowPrerelease = false,
                Target = NuGetVersion.Parse("10.0.201"),
            },
            Tools = [Moving("ngbv", "0.5.1", "0.6.0", DependencyScope.Tools)],
            Packages = [Moving("Serilog", "3.0.0", "3.1.0", DependencyScope.Packages)],
        };

        var args = await CreateAsync(home, resolution, check: true).ConfigureAwait(false);
        await Assert.That(args.Check).IsTrue();
        var netSdk = await Assert.That(args.NetSdk).IsNotNull();
        await Assert.That(netSdk.Id).IsNull();
        await Assert.That(netSdk.DeclaringFile).IsEqualTo("global.json");
        await Assert.That(netSdk.Target).IsEqualTo("10.0.201");
        await Assert.That(netSdk.State).IsEqualTo(DependencyResultState.Updated);
        await Assert.That(args.Tools.Single().Id).IsEqualTo("ngbv");
        await Assert.That(args.Packages.Single().Id).IsEqualTo("Serilog");
        await Assert.That(args.Packages.Single().CurrentVersion).IsEqualTo("3.0.0");
        await Assert.That(args.Packages.Single().Policy).IsEqualTo("minor");
        await Assert.That(args.Sdks).IsEmpty();
        await Assert.That(args.AdditionalPackages).IsEmpty();
    }

    // A group's pins are a section of their own, under the caption configuration gives the group.
    [Test]
    public async Task Create_StatesAGroupsDeclarationsUnderItsCaption()
    {
        using var home = new TempHome();
        var grouped = Moving("StyleCop.Analyzers", "1.2.0", "1.3.0", DependencyScope.Packages);
        var resolution = new DependencyResolution {
            Packages = [
                Moving("Serilog", "3.0.0", "3.1.0", DependencyScope.Packages),
                grouped with { Declaration = grouped.Declaration with { GroupCaption = "SDK package injections" } },
            ],
        };

        var args = await CreateAsync(home, resolution, check: false).ConfigureAwait(false);
        await Assert.That(args.Packages.Single().Id).IsEqualTo("Serilog");
        await Assert.That(args.AdditionalPackages.Single().Caption).IsEqualTo("SDK package injections");
        await Assert.That(args.AdditionalPackages.Single().Results.Single().Id).IsEqualTo("StyleCop.Analyzers");
    }

    // The args reach a hook as JSON written by the source-generated context, which is what makes them
    // readable in a file-based app, where reflection-based serialization is off.
    [Test]
    public async Task Create_ProducesArgsTheHookContractCanWrite()
    {
        using var home = new TempHome();
        var resolution = new DependencyResolution { Tools = [Moving("ngbv", "0.5.1", "0.6.0", DependencyScope.Tools)] };
        var args = await CreateAsync(home, resolution, check: false).ConfigureAwait(false);
        var json = JsonSerializer.Serialize(args, BuildvanaJsonContext.Default.PostUpdateHookArgs);
        await Assert.That(json).Contains("\"check\": false");
        await Assert.That(json).Contains("\"id\": \"ngbv\"");
        await Assert.That(json).Contains("\"state\": \"Updated\"");
    }

    // The overrides in the args are the files as they stand: an apply run has just rewritten them, and a
    // check run reports what the last apply run wrote.
    [Test]
    public async Task Create_StatesTheOverridesInEffect()
    {
        const string overrides = """
                                 <Project>
                                   <ItemGroup>
                                     <PackageVersion Include="Newtonsoft.Json" Version="13.0.3" />
                                   </ItemGroup>
                                 </Project>
                                 """;

        using var home = new TempHome();
        home.WriteFile("Directory.TransitiveOverrides.props", overrides);
        var args = await CreateAsync(home, new DependencyResolution(), check: false).ConfigureAwait(false);
        var entry = args.Overrides.Single();
        await Assert.That(entry.PackageId).IsEqualTo("Newtonsoft.Json");
        await Assert.That(entry.Version).IsEqualTo("13.0.3");
        await Assert.That(entry.DeclaringFile).IsEqualTo("Directory.TransitiveOverrides.props");
    }

    [Test]
    public async Task Create_WithNoOverrideFile_StatesNone()
    {
        using var home = new TempHome();
        var args = await CreateAsync(home, new DependencyResolution(), check: false).ConfigureAwait(false);
        await Assert.That(args.Overrides).IsEmpty();
    }

    // The command builds nothing, so the projects are evaluated in the configuration of the build pipeline.
    [Test]
    public async Task Create_EvaluatesTheProjectsInTheBuildPipelineConfiguration()
    {
        using var home = new TempHome();
        home.WriteFile("Test.slnx", """<Solution><Project Path="src/A/A.csproj" /></Solution>""");
        var processRunner = new FakeProcessRunner();
        var configuration = new BuildvanaConfig { DotNet = new() { Configuration = "Custom" } };

        var args = await CreateAsync(home, new DependencyResolution(), check: false, configuration, processRunner).ConfigureAwait(false);

        await Assert.That(args.Solution.Configuration).IsEqualTo("Custom");
        await Assert.That(processRunner.Runs.Single().Args).Contains("-property:Configuration=Custom");
    }

    private static PackageUpdatePolicy Policy()
    {
        _ = PackageUpdatePolicy.TryParse("minor", out var policy);
        return policy;
    }

    private static NetSdkUpdatePolicy NetSdkPolicy()
    {
        _ = NetSdkUpdatePolicy.TryParse("major", out var policy);
        return policy;
    }

    private static VersionResolution Moving(string id, string from, string to, DependencyScope scope)
        => new() {
            Declaration = VersionDeclaration.Create(scope, id, from, "Directory.Packages.props"),
            Policy = Policy(),
            State = VersionResolutionState.Updated,
            Target = NuGetVersion.Parse(to),
        };

    private static Task<PostUpdateHookArgs> CreateAsync(
        TempHome home,
        DependencyResolution resolution,
        bool check,
        BuildvanaConfig? configuration = null,
        IProcessRunner? processRunner = null)
    {
        var solutions = new SolutionInfoReader(
            new HomeDirectorySolutionContextFactory(home.Provider),
            new SolutionTargetRunner(home.Provider, processRunner ?? new FakeProcessRunner(), NullReporter.Instance),
            NullReporter.Instance);

        return new PostUpdateHookArgsFactory(
            home.Provider,
            new BuildvanaJsonConfigProvider(home.Provider),
            configuration ?? new(),
            solutions,
            new SidecarReader(home.Provider, new CaptureReporter()))
            .CreateAsync(resolution, check);
    }
}
