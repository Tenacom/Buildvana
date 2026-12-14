// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.Configuration;
using Buildvana.Runtime;

internal sealed class BuildvanaConfigFactoryTests
{
    // A run with no configuration file and no command line resolves to the domain defaults, member for
    // member: the factory starts from them and had nothing to overlay.
    [Test]
    public async Task Create_NoSources_YieldsDomainDefaults()
    {
        var config = BuildvanaConfigFactory.Create(null, null);

        await Assert.That(config.Repository.Url).IsNull();
        await Assert.That(config.Repository.Host).IsEqualTo(HostKind.Auto);
        await Assert.That(config.Release.Branches.Count).IsEqualTo(0);
        await Assert.That(config.Release.Configuration).IsEqualTo("Release");
        await Assert.That(config.Release.CheckPublicApi).IsTrue();
        await Assert.That(config.Release.ChangelogUpdates).IsEqualTo(ChangelogUpdates.Stable);
        await Assert.That(config.Release.EmptyChangelog).IsNull();
        await Assert.That(config.Release.Dogfood).IsTrue();
        await Assert.That(config.Release.AllowUnknownHost).IsFalse();
        await Assert.That(config.Versioning.PrereleaseTag).IsNull();
        await Assert.That(config.Versioning.AssemblyVersionPrecision).IsEqualTo(AssemblyVersionPrecision.Major);
        await Assert.That(config.DotNet.Configuration).IsEqualTo("Release");
        await Assert.That(config.DotNet.All.Args.Count).IsEqualTo(0);
        await Assert.That(config.DotNet.All.Env.Count).IsEqualTo(0);
        await Assert.That(config.NuGet.Feeds.Prerelease).IsNull();
        await Assert.That(config.NuGet.Feeds.Release).IsNull();
        await Assert.That(config.Hosts.GitHub.TokenEnv).IsEqualTo("GITHUB_TOKEN");
        await Assert.That(config.Hosts.GitLab.TokenEnv).IsEqualTo("GITLAB_TOKEN");
        await Assert.That(config.Hosts.Gitea.TokenEnv).IsEqualTo("GITEA_TOKEN");
        await Assert.That(config.Hosts.Forgejo.TokenEnv).IsEqualTo("FORGEJO_TOKEN");
        await Assert.That(config.Git.Identity).IsNull();
        await Assert.That(config.Dependencies.Scopes.NetSdk).IsEqualTo("major");
        await Assert.That(config.Dependencies.Scopes.Sdks).IsEqualTo("minor");
        await Assert.That(config.Dependencies.Scopes.Tools).IsEqualTo("minor");
        await Assert.That(config.Dependencies.Scopes.Packages).IsEqualTo("minor");
        await Assert.That(config.Dependencies.Policies.Count).IsEqualTo(0);
        await Assert.That(config.Dependencies.AdditionalPackages.Count).IsEqualTo(0);
        await Assert.That(config.Documentation.PreviewPath).IsEqualTo("preview/");
        await Assert.That(string.Join('|', config.FileBasedApps)).IsEqualTo(".buildvana/hooks/");
    }

    [Test]
    public async Task Create_FileValues_OverrideDefaults()
    {
        var json = new BuildvanaJsonConfig {
            Repository = new() { Url = "https://github.com/Tenacom/Buildvana", Host = HostKind.GitHub },
            Release = new() {
                Branches = ["^main$"],
                CheckPublicApi = false,
                ChangelogUpdates = ChangelogUpdates.All,
                EmptyChangelog = "No changes.",
                Dogfood = false,
                AllowUnknownHost = true,
            },
            Versioning = new() {
                PrereleaseTag = "preview",
                AssemblyVersionPrecision = AssemblyVersionPrecision.Build,
            },
            DotNet = new() { Configuration = "Debug" },
            Hosts = new() {
                GitHub = new() { TokenEnv = "MY_TOKEN" },
                GitLab = new() { TokenEnv = "CI_JOB_TOKEN" },
                Gitea = new() { TokenEnv = "MY_GITEA_TOKEN" },
                Forgejo = new() { TokenEnv = "MY_FORGEJO_TOKEN" },
            },
        };

        var config = BuildvanaConfigFactory.Create(json, null);

        await Assert.That(config.Repository.Url).IsEqualTo("https://github.com/Tenacom/Buildvana");
        await Assert.That(config.Repository.Host).IsEqualTo(HostKind.GitHub);
        await Assert.That(config.Release.Branches.Count).IsEqualTo(1);
        await Assert.That(config.Release.Branches[0]).IsEqualTo("^main$");
        await Assert.That(config.Release.CheckPublicApi).IsFalse();
        await Assert.That(config.Release.ChangelogUpdates).IsEqualTo(ChangelogUpdates.All);
        await Assert.That(config.Release.EmptyChangelog).IsEqualTo("No changes.");
        await Assert.That(config.Release.Dogfood).IsFalse();
        await Assert.That(config.Release.AllowUnknownHost).IsTrue();
        await Assert.That(config.Versioning.PrereleaseTag).IsEqualTo("preview");
        await Assert.That(config.Versioning.AssemblyVersionPrecision).IsEqualTo(AssemblyVersionPrecision.Build);
        await Assert.That(config.DotNet.Configuration).IsEqualTo("Debug");
        await Assert.That(config.Hosts.GitHub.TokenEnv).IsEqualTo("MY_TOKEN");
        await Assert.That(config.Hosts.GitLab.TokenEnv).IsEqualTo("CI_JOB_TOKEN");
        await Assert.That(config.Hosts.Gitea.TokenEnv).IsEqualTo("MY_GITEA_TOKEN");
        await Assert.That(config.Hosts.Forgejo.TokenEnv).IsEqualTo("MY_FORGEJO_TOKEN");
    }

    [Test]
    public async Task Create_CommandLine_BeatsFileAndDefaults()
    {
        var json = new BuildvanaJsonConfig {
            Release = new() { CheckPublicApi = true, Dogfood = true, AllowUnknownHost = false },
            DotNet = new() { Configuration = "Debug" },
        };
        var commandLine = new CommandLineOverrides {
            Configuration = "Custom",
            CheckPublicApi = false,
            Dogfood = false,
            AllowUnknownHost = true,
        };

        var config = BuildvanaConfigFactory.Create(json, commandLine);

        await Assert.That(config.DotNet.Configuration).IsEqualTo("Custom");
        await Assert.That(config.Release.Configuration).IsEqualTo("Custom");
        await Assert.That(config.Release.CheckPublicApi).IsFalse();
        await Assert.That(config.Release.Dogfood).IsFalse();
        await Assert.That(config.Release.AllowUnknownHost).IsTrue();
    }

    [Test]
    public async Task Create_ReleaseConfiguration_FollowsFileOverDotNetChain()
    {
        // With no release-specific configuration, the release follows dotnet.configuration.
        var dotNetOnly = BuildvanaConfigFactory.Create(
            new BuildvanaJsonConfig { DotNet = new() { Configuration = "Debug" } },
            null);
        await Assert.That(dotNetOnly.Release.Configuration).IsEqualTo("Debug");

        // A release-specific configuration wins over dotnet.configuration.
        var both = BuildvanaConfigFactory.Create(
            new BuildvanaJsonConfig {
                Release = new() { Configuration = "ReleaseOnly" },
                DotNet = new() { Configuration = "Debug" },
            },
            null);
        await Assert.That(both.Release.Configuration).IsEqualTo("ReleaseOnly");
        await Assert.That(both.DotNet.Configuration).IsEqualTo("Debug");
    }

    // Text that is all whitespace would substitute nothing for nothing, so the factory folds it to null.
    [Test]
    public async Task Create_EmptyChangelog_BlankNormalizesToNull()
    {
        var json = new BuildvanaJsonConfig { Release = new() { EmptyChangelog = " \n\t " } };
        await Assert.That(BuildvanaConfigFactory.Create(json, null).Release.EmptyChangelog).IsNull();
    }

    // Blank text is never a value: a blank optional member counts as not stated, whichever source stated
    // it, so the next precedence tier applies.
    [Test]
    public async Task Create_Configuration_BlankCountsAsNotStated()
    {
        var blankFile = new BuildvanaJsonConfig { DotNet = new() { Configuration = " " } };
        await Assert.That(BuildvanaConfigFactory.Create(blankFile, null).DotNet.Configuration).IsEqualTo("Release");

        var commandLine = new CommandLineOverrides { Configuration = string.Empty };
        var file = new BuildvanaJsonConfig { DotNet = new() { Configuration = "Debug" } };
        await Assert.That(BuildvanaConfigFactory.Create(file, commandLine).DotNet.Configuration).IsEqualTo("Debug");
    }

    // A blank tag could never appear in a version, so it counts as not stated: prereleases are not allowed.
    [Test]
    public async Task Create_PrereleaseTag_BlankCountsAsNotStated()
    {
        var json = new BuildvanaJsonConfig { Versioning = new() { PrereleaseTag = "  " } };
        await Assert.That(BuildvanaConfigFactory.Create(json, null).Versioning.PrereleaseTag).IsNull();
    }

    [Test]
    [Arguments("docs-preview", "docs-preview/")]
    [Arguments("docs/preview/", "docs/preview/")]
    [Arguments("", "")]
    public async Task Create_PreviewPath_EndsWithSlashUnlessEmpty(string stated, string expected)
    {
        var json = new BuildvanaJsonConfig { Documentation = new() { PreviewPath = stated } };
        await Assert.That(BuildvanaConfigFactory.Create(json, null).Documentation.PreviewPath).IsEqualTo(expected);
    }

    // A blank tokenEnv cannot name a variable, so the factory treats it as not stated.
    [Test]
    public async Task Create_TokenEnv_BlankFallsBackToDefault()
    {
        var empty = new BuildvanaJsonConfig { Hosts = new() { GitHub = new() { TokenEnv = string.Empty } } };
        await Assert.That(BuildvanaConfigFactory.Create(empty, null).Hosts.GitHub.TokenEnv).IsEqualTo("GITHUB_TOKEN");

        var whitespace = new BuildvanaJsonConfig { Hosts = new() { GitHub = new() { TokenEnv = " \t " } } };
        await Assert.That(BuildvanaConfigFactory.Create(whitespace, null).Hosts.GitHub.TokenEnv).IsEqualTo("GITHUB_TOKEN");

        var gitLab = new BuildvanaJsonConfig { Hosts = new() { GitLab = new() { TokenEnv = " " } } };
        await Assert.That(BuildvanaConfigFactory.Create(gitLab, null).Hosts.GitLab.TokenEnv).IsEqualTo("GITLAB_TOKEN");

        var gitea = new BuildvanaJsonConfig { Hosts = new() { Gitea = new() { TokenEnv = " " } } };
        await Assert.That(BuildvanaConfigFactory.Create(gitea, null).Hosts.Gitea.TokenEnv).IsEqualTo("GITEA_TOKEN");

        var forgejo = new BuildvanaJsonConfig { Hosts = new() { Forgejo = new() { TokenEnv = " " } } };
        await Assert.That(BuildvanaConfigFactory.Create(forgejo, null).Hosts.Forgejo.TokenEnv).IsEqualTo("FORGEJO_TOKEN");
    }

    // A blank URL names no repository, so it counts as not stated, and bv release refuses to run.
    [Test]
    public async Task Create_RepositoryUrl_BlankCountsAsNotStated()
    {
        var json = new BuildvanaJsonConfig { Repository = new() { Url = " " } };
        await Assert.That(BuildvanaConfigFactory.Create(json, null).Repository.Url).IsNull();
    }

    [Test]
    public async Task Create_DotNetInvocations_FoldCommonTierIntoEachCommand()
    {
        var json = new BuildvanaJsonConfig {
            DotNet = new() {
                All = new() { Args = ["-common"], Env = new Dictionary<string, string?> { ["A"] = "1" } },
                Test = new() { Args = ["--coverage"], Env = new Dictionary<string, string?> { ["B"] = null } },
            },
        };

        var config = BuildvanaConfigFactory.Create(json, null);

        // The common tier stays available as written...
        await Assert.That(string.Join('|', config.DotNet.All.Args)).IsEqualTo("-common");
        await Assert.That(config.DotNet.All.Env["A"]).IsEqualTo("1");

        // ...and is already folded into every per-command invocation, a null env value staying a removal.
        await Assert.That(string.Join('|', config.DotNet.Test.Args)).IsEqualTo("-common|--coverage");
        await Assert.That(config.DotNet.Test.Env["A"]).IsEqualTo("1");
        await Assert.That(config.DotNet.Test.Env["B"]).IsNull();
        await Assert.That(string.Join('|', config.DotNet.Pack.Args)).IsEqualTo("-common");
        await Assert.That(config.DotNet.Pack.Env["A"]).IsEqualTo("1");
    }

    [Test]
    public async Task Create_DotNetEnv_PerCommandOverridesCommonKey()
    {
        var json = new BuildvanaJsonConfig {
            DotNet = new() {
                All = new() { Env = new Dictionary<string, string?> { ["KEY"] = "from-all", ["ONLY_ALL"] = "kept" } },
                Build = new() { Env = new Dictionary<string, string?> { ["KEY"] = "from-build" } },
            },
        };

        var config = BuildvanaConfigFactory.Create(json, null);

        await Assert.That(config.DotNet.Build.Env["KEY"]).IsEqualTo("from-build");
        await Assert.That(config.DotNet.Build.Env["ONLY_ALL"]).IsEqualTo("kept");
        await Assert.That(config.DotNet.All.Env["KEY"]).IsEqualTo("from-all");
    }

    // Forwarded arguments are a last tier: they must win over configured ones, so they cannot simply be
    // part of dotnet.all, which composes first. They reach the build pipeline only, and arrive with the
    // tokens bv owns (`-c`/`--configuration`) already promoted and stripped by the parser.
    [Test]
    public async Task Create_ForwardedArgs_AppendToBuildPipelineOnly()
    {
        var json = new BuildvanaJsonConfig {
            DotNet = new() {
                All = new() { Args = ["-common"] },
                Pack = new() { Args = ["--pack-arg"] },
            },
        };
        var commandLine = new CommandLineOverrides { ForwardedArgs = ["-m:8"] };

        var config = BuildvanaConfigFactory.Create(json, commandLine);

        await Assert.That(string.Join('|', config.DotNet.Restore.Args)).IsEqualTo("-common|-m:8");
        await Assert.That(string.Join('|', config.DotNet.Build.Args)).IsEqualTo("-common|-m:8");
        await Assert.That(string.Join('|', config.DotNet.Test.Args)).IsEqualTo("-common|-m:8");
        await Assert.That(string.Join('|', config.DotNet.Pack.Args)).IsEqualTo("-common|--pack-arg|-m:8");
        await Assert.That(string.Join('|', config.DotNet.NugetPush.Args)).IsEqualTo("-common");
        await Assert.That(string.Join('|', config.DotNet.All.Args)).IsEqualTo("-common");
    }

    [Test]
    public async Task Create_Feeds_MapVerbatim()
    {
        var json = new BuildvanaJsonConfig {
            NuGet = new() {
                Feeds = new() {
                    Prerelease = new() { Source = "https://prerelease.example/v3/index.json", ApiKeyEnv = "PRE_KEY" },
                    Release = new() { Source = "https://nuget.example/v3/index.json", ApiKeyEnv = "KEY" },
                },
            },
        };

        var config = BuildvanaConfigFactory.Create(json, null);

        var prerelease = await Assert.That(config.NuGet.Feeds.Prerelease).IsNotNull();
        await Assert.That(prerelease.Source).IsEqualTo("https://prerelease.example/v3/index.json");
        await Assert.That(prerelease.ApiKeyEnv).IsEqualTo("PRE_KEY");
        var release = await Assert.That(config.NuGet.Feeds.Release).IsNotNull();
        await Assert.That(release.Source).IsEqualTo("https://nuget.example/v3/index.json");
        await Assert.That(release.ApiKeyEnv).IsEqualTo("KEY");
    }

    // A prerelease with no feed of its own pushes to the release feed: the factory resolves the fallback,
    // so consumers read the channel they need instead of re-implementing the chain.
    [Test]
    public async Task Create_Feeds_PrereleaseFallsBackToReleaseFeed()
    {
        var json = new BuildvanaJsonConfig {
            NuGet = new() {
                Feeds = new() {
                    Release = new() { Source = "https://nuget.example/v3/index.json", ApiKeyEnv = "KEY" },
                },
            },
        };

        var config = BuildvanaConfigFactory.Create(json, null);

        var release = await Assert.That(config.NuGet.Feeds.Release).IsNotNull();
        await Assert.That(config.NuGet.Feeds.Prerelease).IsSameReferenceAs(release);
        await Assert.That(release.Source).IsEqualTo("https://nuget.example/v3/index.json");
    }

    [Test]
    public async Task Create_GitIdentity_MapsNameAndEmail()
    {
        var json = new BuildvanaJsonConfig {
            Git = new() { Identity = new() { Name = "Buildvana Bot", Email = "bot@buildvana.invalid" } },
        };

        var config = BuildvanaConfigFactory.Create(json, null);

        var identity = await Assert.That(config.Git.Identity).IsNotNull();
        await Assert.That(identity.Name).IsEqualTo("Buildvana Bot");
        await Assert.That(identity.Email).IsEqualTo("bot@buildvana.invalid");
    }

    // Configured patterns extend the built-in scope rather than replace it: hooks are file-based apps by
    // definition, so no configuration can move them out of scope. The built-in patterns come last because
    // in gitignore syntax the last matching pattern wins.
    [Test]
    public async Task Create_FileBasedApps_ExtendTheBuiltInScope()
    {
        var json = new BuildvanaJsonConfig { FileBasedApps = ["/tools/", "scripts/"] };

        var config = BuildvanaConfigFactory.Create(json, null);

        await Assert.That(string.Join('|', config.FileBasedApps)).IsEqualTo("/tools/|scripts/|.buildvana/hooks/");
    }

    [Test]
    public async Task Create_FileBasedApps_CannotNegateTheBuiltInScope()
    {
        var json = new BuildvanaJsonConfig { FileBasedApps = ["!.buildvana/hooks/"] };

        var config = BuildvanaConfigFactory.Create(json, null);

        await Assert.That(string.Join('|', config.FileBasedApps)).IsEqualTo("!.buildvana/hooks/|.buildvana/hooks/");
    }

    // The first rule whose pattern matches governs a pin, so file order is the whole ranking.
    [Test]
    public async Task Create_DependencyPolicies_KeepFileOrder()
    {
        var json = new BuildvanaJsonConfig {
            Dependencies = new() {
                Policies = [
                    new() { Pattern = "Microsoft.CodeAnalysis.*", Policy = "minor" },
                    new() { Pattern = "*", Policy = "patch" },
                ],
            },
        };

        var config = BuildvanaConfigFactory.Create(json, null);

        await Assert.That(config.Dependencies.Policies.Count).IsEqualTo(2);
        await Assert.That(config.Dependencies.Policies[0].Pattern).IsEqualTo("Microsoft.CodeAnalysis.*");
        await Assert.That(config.Dependencies.Policies[1].Pattern).IsEqualTo("*");
    }

    // A group states a policy of its own or takes the packages scope one: the resolved model never leaves a
    // consumer to work out which.
    [Test]
    [Arguments(null, "major-")]
    [Arguments("  ", "major-")]
    [Arguments("patch", "patch")]
    public async Task Create_AdditionalPackageGroup_ResolvesItsPolicy(string? stated, string expected)
    {
        var json = new BuildvanaJsonConfig {
            Dependencies = new() {
                Scopes = new() { Packages = "major-" },
                AdditionalPackages = [
                    new() { Caption = "Group", Files = "src/*.props", Items = "BV_PackageVersion", Policy = stated },
                ],
            },
        };

        var config = BuildvanaConfigFactory.Create(json, null);

        await Assert.That(config.Dependencies.AdditionalPackages[0].Policy).IsEqualTo(expected);
    }
}
