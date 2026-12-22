// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Tool.Build;

/// <summary>
/// End-to-end tests of the <c>release</c> command's happy path, over a real repository with only the process
/// and platform boundaries faked (see <see cref="ReleaseHarness"/>).
/// </summary>
/// <remarks>
/// <para>The harness anchors the process's current directory and sets an environment variable, so these tests
/// cannot share the process with others that run at the same time.</para>
/// </remarks>
[NotInParallel]
internal sealed class ReleaseCommandTests
{
    // The repository starts one commit into the 2.3 prerelease line; the release commit makes it two,
    // and the Git height is the patch number.
    private const string ReleasedVersion = "2.3.2-preview";
    private const string ReleaseCommitMessage = $"Prepare release {ReleasedVersion} [skip ci]";
    private const string PostReleaseCommitMessage = $"Post-release updates for {ReleasedVersion} [skip ci]";

    [Test]
    public async Task Release_RunsPipelineOnce_ThenPushesAndPublishes()
    {
        using var harness = new ReleaseHarness();

        var exitCode = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(exitCode).IsEqualTo(ExitCodes.Success);

        // The pipeline runs once, after the release commit exists, so that what is built and packed carries
        // the version that will be tagged.
        var steps = harness.Events.Select(x => x.Name).ToArray();
        await Assert.That(steps).IsEquivalentTo(
            ["restore", "build", "pack", "stage", "nuget-push", "nuget-push", "nuget-push", "publish"]);
        await Assert.That(harness.Events[0].HeadMessage).IsEqualTo(ReleaseCommitMessage);

        // The run goes from Clean through Pack. The events cannot see Clean, which invokes no child process,
        // nor Test over a solution without test projects, so the steps are read from the pipeline's activities.
        await Assert.That(harness.PipelineSteps).IsEquivalentTo(
            [BuildStep.Clean, BuildStep.Restore, BuildStep.Build, BuildStep.Test, BuildStep.Pack]);
    }

    [Test]
    public async Task Release_CreatesReleaseCommit_BeforePacking()
    {
        using var harness = new ReleaseHarness();

        _ = await harness.RunAsync().ConfigureAwait(false);

        var pack = harness.Events.Single(x => x.Name == "pack");
        await Assert.That(pack.HeadMessage).IsEqualTo(ReleaseCommitMessage);
    }

    [Test]
    public async Task Release_PushesRepository_BeforePushingPackages()
    {
        using var harness = new ReleaseHarness();

        _ = await harness.RunAsync().ConfigureAwait(false);

        // Nothing has reached the remote while the artifacts are being built...
        await Assert.That(harness.Events.Single(x => x.Name == "pack").RemoteTipSha).IsNull();

        // ...and everything has, by the time the packages are pushed to NuGet.
        var head = harness.Repo.GetCommits(1)[0];
        await Assert.That(harness.Events.First(x => x.Name == "nuget-push").RemoteTipSha).IsEqualTo(head.Sha);
    }

    // The host stages the release after the push of the tag, and before the packages reach a feed that nothing can
    // delete them from. The host publishes it after them.
    [Test]
    public async Task Release_StagesTheRelease_BeforePushingPackages_AndPublishesAfter()
    {
        using var harness = new ReleaseHarness();

        _ = await harness.RunAsync().ConfigureAwait(false);

        var steps = harness.Events.Select(static x => x.Name).ToList();
        var stage = steps.IndexOf("stage");
        await Assert.That(stage).IsGreaterThan(steps.IndexOf("pack"));
        await Assert.That(stage).IsLessThan(steps.IndexOf("nuget-push"));
        await Assert.That(steps.IndexOf("publish")).IsGreaterThan(steps.LastIndexOf("nuget-push"));
        await Assert.That(harness.Events[stage].RemoteTipSha).IsEqualTo(harness.Repo.HeadSha);
    }

    [Test]
    public async Task Release_WhenTheNuGetPushFails_UndoesTheStagedRelease_AndPublishesNothing()
    {
        using var harness = new ReleaseHarness(new() { FailNuGetPush = true });
        var initialSha = harness.Repo.HeadSha;

        // ReSharper disable once AccessToDisposedClosure // False positive: the assertion invokes Act before the harness is disposed
        Task<int> Act() => harness.RunAsync();

        _ = await Assert.That(Act).Throws<BuildFailedException>();
        var publisher = await Assert.That(harness.Publisher).IsNotNull();
        await Assert.That(publisher.IsStaged).IsTrue();
        await Assert.That(publisher.IsPublished).IsFalse();
        await Assert.That(publisher.IsUndone).IsTrue();
        await Assert.That(harness.Repo.GetRemoteTagSha(ReleasedVersion)).IsNull();
        await Assert.That(harness.Repo.GetRemoteTipSha()).IsEqualTo(initialSha);
    }

    [Test]
    public async Task Release_TagsTheReleaseCommit_PushesTheTag_AndPublishesOnIt()
    {
        using var harness = new ReleaseHarness();

        _ = await harness.RunAsync().ConfigureAwait(false);

        // The tag names the release commit, under the post-release commit at the tip of the branch.
        var releaseCommit = harness.Repo.GetCommits(2)[1];
        await Assert.That(releaseCommit.Message).IsEqualTo(ReleaseCommitMessage);
        await Assert.That(harness.Repo.TagNames).IsEquivalentTo([ReleasedVersion]);
        await Assert.That(harness.Repo.GetRemoteTagSha(ReleasedVersion)).IsEqualTo(releaseCommit.Sha);
        var publisher = await Assert.That(harness.Publisher).IsNotNull();
        await Assert.That(publisher.StagedTag).IsEqualTo(ReleasedVersion);
        await Assert.That(publisher.StagedSha).IsEqualTo(releaseCommit.Sha);
        await Assert.That(publisher.IsPublished).IsTrue();
    }

    // A release from a developer machine is a peer of a release from a runner, and its artifacts are built as
    // deterministically as a runner builds them.
    [Test]
    public async Task Release_OnTheLocalPlatform_Releases_WithContinuousIntegrationBuild()
    {
        using var harness = new ReleaseHarness(new() { IsCI = false });

        var exitCode = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(exitCode).IsEqualTo(ExitCodes.Success);
        var pipelineRuns = harness.ProcessRunner.Runs
            .Where(x => x.Args.Count > 0 && x.Args[0] is "restore" or "build" or "pack")
            .ToArray();
        await Assert.That(pipelineRuns.Length).IsEqualTo(3);
        foreach (var run in pipelineRuns)
        {
            await Assert.That(run.Args).Contains("-p:ContinuousIntegrationBuild=true");
        }
    }

    // On a host bv does not know, the release does everything that needs Git alone, and nothing that needs the host.
    [Test]
    public async Task Release_OnAnUnknownHost_WithAllowUnknownHost_TagsAndPushes_WithoutAReleasePage()
    {
        using var harness = new ReleaseHarness(new() { UnknownHost = true, AllowUnknownHost = true });

        var exitCode = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(exitCode).IsEqualTo(ExitCodes.Success);
        await Assert.That(harness.Repo.GetRemoteTagSha(ReleasedVersion)).IsNotNull();
        await Assert.That(harness.Repo.GetRemoteTipSha()).IsEqualTo(harness.Repo.HeadSha);
        await Assert.That(harness.Events.Count(x => x.Name == "nuget-push")).IsEqualTo(3);
        await Assert.That(harness.Notices.Any(x => x.StartsWith("No release page created", StringComparison.Ordinal))).IsTrue();
    }

    [Test]
    public async Task Release_WithoutChangesToCommit_CreatesEmptyReleaseCommit()
    {
        using var harness = new ReleaseHarness(new() { Dogfood = false });

        _ = await harness.RunAsync().ConfigureAwait(false);

        var commits = harness.Repo.GetCommits(2);
        await Assert.That(commits[0].Message).IsEqualTo(ReleaseCommitMessage);
        await Assert.That(commits[0].ChangedFiles.Count).IsEqualTo(0);
        await Assert.That(commits[1].Message).IsEqualTo("Initial commit");
    }

    [Test]
    public async Task Release_WithDogfooding_CommitsSelfReferenceUpdates_OnTopOfReleaseCommit()
    {
        using var harness = new ReleaseHarness();

        _ = await harness.RunAsync().ConfigureAwait(false);

        var commits = harness.Repo.GetCommits(2);
        await Assert.That(commits[0].Message).IsEqualTo(PostReleaseCommitMessage);
        await Assert.That(commits[0].ChangedFiles).IsEquivalentTo(
            ["Directory.Packages.props", "dotnet-tools.json", "global.json"]);
        await Assert.That(commits[1].Message).IsEqualTo(ReleaseCommitMessage);

        // The rewritten files carry the version this release produced, not the one they started at.
        foreach (var relativePath in commits[0].ChangedFiles)
        {
            await Assert.That(harness.ReadFile(relativePath)).Contains(ReleasedVersion).And.DoesNotContain(ReleaseHarness.PreviousVersion);
        }
    }

    [Test]
    public async Task Release_WithoutDogfooding_LeavesSelfReferencesAlone()
    {
        using var harness = new ReleaseHarness(new() { Dogfood = false });

        _ = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(harness.ReadFile("global.json")).Contains(ReleaseHarness.PreviousVersion);
        await Assert.That(harness.Repo.GetCommits(1)[0].Message).IsEqualTo(ReleaseCommitMessage);
    }

    [Test]
    public async Task Release_WithHook_JoinsHookChangesToPostReleaseCommit()
    {
        using var harness = new ReleaseHarness(new() { WithHook = true });

        // ReSharper disable once AccessToDisposedClosure // False positive: the hook runs before the harness is disposed
        harness.HookBehavior = () => harness.WriteFile("docs/release-notes.md", $"Released {ReleasedVersion}.\n");

        _ = await harness.RunAsync().ConfigureAwait(false);

        // The hook runs after the artifacts are packed, and before the post-release commit it contributes to.
        var steps = harness.Events.Select(x => x.Name).ToArray();
        await Assert.That(Array.IndexOf(steps, "hook")).IsGreaterThan(Array.IndexOf(steps, "pack"));
        var commits = harness.Repo.GetCommits(1);
        await Assert.That(commits[0].Message).IsEqualTo(PostReleaseCommitMessage);
        await Assert.That(commits[0].ChangedFiles).Contains("docs/release-notes.md");
    }

    // The release tag names the files the hook derives from the released code: they join the release commit,
    // whatever the hook did to them.
    [Test]
    public async Task Release_WithPostPackHook_JoinsHookChangesToTheTaggedReleaseCommit()
    {
        using var harness = new ReleaseHarness(new() { WithPostPackHook = true, Dogfood = false });
        harness.WriteFile("docs/api/Changed.md", "Old.\n");
        harness.WriteFile("docs/api/Stale.md", "Stale.\n");
        harness.Repo.CommitAll("Add API pages");

        // ReSharper disable once AccessToDisposedClosure // False positive: the hook runs before the harness is disposed
        harness.PostPackHookBehavior = () => RegenerateApiPages(harness);

        var exitCode = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(exitCode).IsEqualTo(ExitCodes.Success);
        var releaseCommit = harness.Repo.GetCommits(1)[0];
        await Assert.That(releaseCommit.Message).StartsWith("Prepare release ");
        await Assert.That(releaseCommit.ChangedFiles).IsEquivalentTo(
            ["docs/api/Changed.md", "docs/api/New.md", "docs/api/Stale.md"]);
        var tag = harness.Repo.TagNames.Single();
        await Assert.That(harness.Repo.GetRemoteTagSha(tag)).IsEqualTo(releaseCommit.Sha);
        await Assert.That(harness.ReadFile("docs/api/Changed.md")).IsEqualTo("New.\n");
    }

    // The post-pack hook sees the artifacts and the final changelog, and the post-release hook sees what the
    // post-pack hook generated.
    [Test]
    public async Task Release_RunsPostPackHook_AfterPack_AndBeforePostReleaseHook()
    {
        using var harness = new ReleaseHarness(new() { WithHook = true, WithPostPackHook = true });

        _ = await harness.RunAsync().ConfigureAwait(false);

        var steps = harness.Events.Select(x => x.Name).ToArray();
        await Assert.That(Array.IndexOf(steps, "post-pack-hook")).IsGreaterThan(Array.IndexOf(steps, "pack"));
        await Assert.That(Array.IndexOf(steps, "hook")).IsGreaterThan(Array.IndexOf(steps, "post-pack-hook"));
        await Assert.That(harness.Events.Single(x => x.Name == "post-pack-hook").HeadMessage).IsEqualTo(ReleaseCommitMessage);
    }

    [Test]
    public async Task Release_WithoutHook_SkipsIt()
    {
        using var harness = new ReleaseHarness();

        _ = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(harness.AppRunner.Runs.Count).IsEqualTo(0);
        await Assert.That(harness.Events.Any(x => x.Name == "hook")).IsFalse();
    }

    [Test]
    public async Task Release_PublishesEveryProducedPackage_AndItsSymbols()
    {
        using var harness = new ReleaseHarness();

        _ = await harness.RunAsync().ConfigureAwait(false);

        var publisher = await Assert.That(harness.Publisher).IsNotNull();
        await Assert.That(publisher.IsPublished).IsTrue();
        var assets = publisher.StagedAssets;
        var names = assets.Select(x => Path.GetFileName(x.Path)).ToArray();
        await Assert.That(names).IsEquivalentTo([
            "setup.exe",
            $"Test.Sdk.{ReleasedVersion}.nupkg",
            $"Test.Tool.{ReleasedVersion}.nupkg",
            $"Test.Lib.{ReleasedVersion}.nupkg",
            $"Test.Lib.{ReleasedVersion}.snupkg",
        ]);

        // Assets listed by a release asset list carry the description and the MIME type from the list.
        // Packages get the defaults.
        var setup = assets.Single(x => x.Path.EndsWith("setup.exe", StringComparison.Ordinal));
        await Assert.That(setup.Description).IsEqualTo("Setup program");
        await Assert.That(setup.MimeType).IsEqualTo("application/vnd.microsoft.portable-executable");
        var package = assets.Single(x => x.Path.EndsWith($"Test.Sdk.{ReleasedVersion}.nupkg", StringComparison.Ordinal));
        await Assert.That(package.Description).IsEqualTo($"Test.Sdk.{ReleasedVersion}.nupkg");
        await Assert.That(package.MimeType).IsEqualTo("application/octet-stream");
    }

    [Test]
    public async Task Release_WithAnInvalidAssetListLine_StatesThatBuildvanaSdkFailed()
    {
        using var harness = new ReleaseHarness(new() { ExtraAssetListLine = static _ => "this line has no tabs at all" });

        await AssertBuildvanaSdkFailedAsync(harness, "invalid line 'this line has no tabs at all'").ConfigureAwait(false);
    }

    [Test]
    public async Task Release_WithAMissingAsset_StatesThatBuildvanaSdkFailed()
    {
        using var harness = new ReleaseHarness(new() {
            ExtraAssetListLine = static artifacts => $"{Path.Combine(artifacts, "not-there.bin")}\tapplication/octet-stream\tMissing asset",
        });

        await AssertBuildvanaSdkFailedAsync(harness, "not-there.bin' not found").ConfigureAwait(false);
    }

    [Test]
    public async Task Release_PushesEveryPackage_ToTheConfiguredFeed()
    {
        using var harness = new ReleaseHarness();

        _ = await harness.RunAsync().ConfigureAwait(false);

        var pushes = harness.ProcessRunner.Runs.Where(x => x.Args.Contains("push")).ToArray();
        await Assert.That(pushes.Length).IsEqualTo(3);
        foreach (var push in pushes)
        {
            await Assert.That(push.Args).Contains("https://nuget.example.invalid/v3/index.json");
            await Assert.That(push.Args).Contains("test-api-key");
        }
    }

    // MSBuild writes UTF-8 whatever the encoding of the console is. The other commands of the .NET CLI do not.
    [Test]
    public async Task Release_DecodesOnlyTheOutputOfMSBuildAsUtf8()
    {
        using var harness = new ReleaseHarness();

        _ = await harness.RunAsync().ConfigureAwait(false);

        // A global option such as "-d" may come before the command.
        static string CommandOf(IReadOnlyList<string> args) => args.First(static x => !x.StartsWith('-'));
        var runs = harness.ProcessRunner.Runs;
        var utf8Commands = runs.Where(static x => x.OutputEncoding is UTF8Encoding).Select(static x => CommandOf(x.Args)).Distinct();
        var otherCommands = runs.Where(static x => x.OutputEncoding is null).Select(static x => CommandOf(x.Args)).Distinct();
        await Assert.That(utf8Commands).IsEquivalentTo(["restore", "build", "pack"]);
        await Assert.That(otherCommands).IsEquivalentTo(["nuget"]);
    }

    [Test]
    public async Task Release_UsesCIBotIdentity_WhenTheRepositoryHasNone()
    {
        using var harness = new ReleaseHarness();

        _ = await harness.RunAsync().ConfigureAwait(false);

        var commit = harness.Repo.GetCommits(1)[0];
        await Assert.That(commit.CommitterName).IsEqualTo("Buildvana Test Bot");
        await Assert.That(commit.CommitterEmail).IsEqualTo("bot@buildvana.invalid");
    }

    // Whatever identity a CI checkout happens to leave in the repository's Git config, the bot identity
    // outranks it: release commits are attributed deterministically, not to whatever the runner left behind.
    [Test]
    public async Task Release_UsesCIBotIdentity_EvenWhenTheRepositoryHasOne()
    {
        using var harness = new ReleaseHarness();
        harness.Repo.SetCommitterIdentity("Local Committer", "local@example.invalid");

        _ = await harness.RunAsync().ConfigureAwait(false);

        var commit = harness.Repo.GetCommits(1)[0];
        await Assert.That(commit.CommitterName).IsEqualTo("Buildvana Test Bot");
        await Assert.That(commit.CommitterEmail).IsEqualTo("bot@buildvana.invalid");
    }

    [Test]
    public async Task Release_UsesConfiguredIdentity_OverBotAndRepositoryIdentities()
    {
        using var harness = new ReleaseHarness(new() {
            ConfiguredIdentity = new("Configured Bot", "configured@example.invalid"),
        });
        harness.Repo.SetCommitterIdentity("Local Committer", "local@example.invalid");

        _ = await harness.RunAsync().ConfigureAwait(false);

        var commit = harness.Repo.GetCommits(1)[0];
        await Assert.That(commit.CommitterName).IsEqualTo("Configured Bot");
        await Assert.That(commit.CommitterEmail).IsEqualTo("configured@example.invalid");
    }

    // The repository's own Git config is the last rung of the identity chain: it carries the release only
    // when neither a configured identity nor a CI bot identity exists.
    [Test]
    public async Task Release_UsesRepositoryIdentity_WhenNothingOutranksIt()
    {
        using var harness = new ReleaseHarness(new() { WithBotIdentity = false });
        harness.Repo.SetCommitterIdentity("Local Committer", "local@example.invalid");

        _ = await harness.RunAsync().ConfigureAwait(false);

        var commit = harness.Repo.GetCommits(1)[0];
        await Assert.That(commit.CommitterName).IsEqualTo("Local Committer");
        await Assert.That(commit.CommitterEmail).IsEqualTo("local@example.invalid");
    }

    // Git credentials are a fallback: without them the fetch and the push rely on whatever the checkout left
    // in the repository's configuration, which may well work. So this is a warning and the release goes on.
    // Half a credential is none: a username with no secret has nothing to authenticate with, and the
    // credential object built from it would carry a null password into libgit2. So that case is exercised
    // alongside the others, and the warning is what says the pair was required rather than either half of it.
    [Test]
    [Arguments(null, null)]
    [Arguments("x-access-token", null)]
    [Arguments(null, "test-token")]
    public async Task Release_WithoutCompletePushCredentials_WarnsAndCarriesOn(string? pushUser, string? pushSecret)
    {
        using var harness = new ReleaseHarness(new() { PushUser = pushUser, PushSecret = pushSecret });

        var exitCode = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(exitCode).IsEqualTo(ExitCodes.Success);
        var warnings = harness.Reporter.Messages.Where(x => x.Level == MessageLevel.Warning).Select(x => x.Message).ToArray();
        await Assert.That(warnings.Any(x => x.Contains("No Git credentials", StringComparison.Ordinal))).IsTrue();
        await Assert.That(harness.Repo.GetRemoteTipSha()).IsEqualTo(harness.Repo.HeadSha);
    }

    // A bump to an unstable line writes the configured prerelease tag into the version file, so that the
    // file keeps saying which tag the line carries rather than a bare "-".
    [Test]
    [Arguments("minor", "2.4-preview")]
    [Arguments("major", "3.0-preview")]
    [Arguments("stable", "2.3")]
    public async Task Release_WithBump_AppliesVersionSpecChange_InReleaseCommit(string bump, string expectedSpec)
    {
        using var harness = new ReleaseHarness(new() { Dogfood = false });

        _ = await harness.RunAsync("--bump", bump).ConfigureAwait(false);

        await Assert.That(harness.ReadFile("VERSION").Trim()).IsEqualTo(expectedSpec);
        var commit = harness.Repo.GetCommits(1)[0];
        await Assert.That(commit.ChangedFiles).IsEquivalentTo(["VERSION"]);
    }

    // The version bv publishes and the version a build computes come from the same Git height, so they
    // agree only as long as the height is read from the release commit as it will finally stand. A bump
    // is what puts that at risk: it changes the version file, which is the very input the height is
    // computed from, and 0 is not a height at all — the calculator reserves it for a version line with
    // no committed history, which is what a bumped line looks like until its commit exists.
    [Test]
    [Arguments("none", "2.3.2-preview")]
    [Arguments("minor", "2.4.1-preview")]
    [Arguments("major", "3.0.1-preview")]
    [Arguments("stable", "2.3.2")]
    public async Task Release_PublishesTheVersionItsArtifactsAreBuiltWith(string bump, string expectedVersion)
    {
        using var harness = new ReleaseHarness(new() { Dogfood = false });

        _ = await harness.RunAsync("--bump", bump).ConfigureAwait(false);

        await Assert.That(harness.Repo.GetCommits(1)[0].Message).IsEqualTo($"Prepare release {expectedVersion} [skip ci]");
        await Assert.That(harness.ComputeVersion()).IsEqualTo(expectedVersion);
    }

    // What the previous test asserts as a cause has a consequence, and it is the consequence that a real
    // release shows first. Self-references are rewritten from the packages the pack step produced, which
    // are discovered by file name, and a name built from the wrong version matches nothing. Nothing is
    // then rewritten, no error is reported, and the release completes — with the whole point of dogfooding
    // quietly skipped. So the bumped version is asserted here all the way into the files.
    [Test]
    public async Task Release_WithBump_AndDogfooding_RewritesSelfReferencesToTheBumpedVersion()
    {
        const string bumpedVersion = "2.4.1-preview";
        using var harness = new ReleaseHarness();

        _ = await harness.RunAsync("--bump", "minor").ConfigureAwait(false);

        var commits = harness.Repo.GetCommits(2);
        await Assert.That(commits[1].Message).IsEqualTo($"Prepare release {bumpedVersion} [skip ci]");
        await Assert.That(commits[0].Message).IsEqualTo($"Post-release updates for {bumpedVersion} [skip ci]");
        await Assert.That(commits[0].ChangedFiles).IsEquivalentTo(
            ["Directory.Packages.props", "dotnet-tools.json", "global.json"]);
        foreach (var relativePath in commits[0].ChangedFiles)
        {
            await Assert.That(harness.ReadFile(relativePath)).Contains(bumpedVersion).And.DoesNotContain(ReleaseHarness.PreviousVersion);
        }
    }

    [Test]
    public async Task Release_WithoutBump_LeavesVersionFileAlone()
    {
        using var harness = new ReleaseHarness(new() { Dogfood = false });

        _ = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(harness.ReadFile("VERSION").Trim()).IsEqualTo("2.3-");
    }

    [Test]
    public async Task Release_OnStableRelease_ShipsPublicApis()
    {
        using var harness = new ReleaseHarness(new() {
            VersionSpec = "2.3",
            Dogfood = false,
            CheckPublicApi = false,
            UnshippedPublicApi = "#nullable enable\nTest.Thing\n",
        });

        _ = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(harness.ReadFile($"{ReleaseHarness.ApiFilesDirectory}/PublicAPI.Shipped.txt")).Contains("Test.Thing");
        await Assert.That(harness.ReadFile($"{ReleaseHarness.ApiFilesDirectory}/PublicAPI.Unshipped.txt")).DoesNotContain("Test.Thing");
        var commit = harness.Repo.GetCommits(1)[0];
        await Assert.That(commit.ChangedFiles).IsEquivalentTo([
            $"{ReleaseHarness.ApiFilesDirectory}/PublicAPI.Shipped.txt",
            $"{ReleaseHarness.ApiFilesDirectory}/PublicAPI.Unshipped.txt",
        ]);
    }

    [Test]
    public async Task Release_OnStableRelease_ShipsInternalApis()
    {
        using var harness = new ReleaseHarness(new() {
            VersionSpec = "2.3",
            Dogfood = false,
            UnshippedInternalApi = "#nullable enable\nTest.Helper\n",
        });

        _ = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(harness.ReadFile($"{ReleaseHarness.ApiFilesDirectory}/InternalAPI.Shipped.txt")).Contains("Test.Helper");
        await Assert.That(harness.ReadFile($"{ReleaseHarness.ApiFilesDirectory}/InternalAPI.Unshipped.txt")).DoesNotContain("Test.Helper");
        var commit = harness.Repo.GetCommits(1)[0];
        await Assert.That(commit.ChangedFiles).IsEquivalentTo([
            $"{ReleaseHarness.ApiFilesDirectory}/InternalAPI.Shipped.txt",
            $"{ReleaseHarness.ApiFilesDirectory}/InternalAPI.Unshipped.txt",
        ]);
    }

    // A removed public API forces a version bump. A removed internal API breaks no consumer, so the version
    // spec stays as it is, and the release stays stable and ships the internal API files.
    [Test]
    public async Task Release_WithRemovedInternalApi_LeavesVersionSpecUnchanged()
    {
        using var harness = new ReleaseHarness(new() {
            VersionSpec = "2.3",
            Dogfood = false,
            UnshippedInternalApi = "#nullable enable\n*REMOVED*Test.Helper\n",
        });

        _ = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(harness.ReadFile("VERSION").Trim()).IsEqualTo("2.3");
        await Assert.That(harness.ReadFile($"{ReleaseHarness.ApiFilesDirectory}/InternalAPI.Unshipped.txt")).DoesNotContain("Test.Helper");
    }

    [Test]
    public async Task Release_OnPrerelease_LeavesDeclaredApisUnshipped()
    {
        using var harness = new ReleaseHarness(new() {
            Dogfood = false,
            CheckPublicApi = false,
            UnshippedPublicApi = "#nullable enable\nTest.Thing\n",
            UnshippedInternalApi = "#nullable enable\nTest.Helper\n",
        });

        _ = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(harness.ReadFile($"{ReleaseHarness.ApiFilesDirectory}/PublicAPI.Unshipped.txt")).Contains("Test.Thing");
        await Assert.That(harness.ReadFile($"{ReleaseHarness.ApiFilesDirectory}/InternalAPI.Unshipped.txt")).Contains("Test.Helper");
        await Assert.That(harness.Repo.GetCommits(1)[0].ChangedFiles.Count).IsEqualTo(0);
    }

    // An additive public API forces a minor bump, and a minor bump moves the version onto a prerelease
    // line — which is why the public API files are then left unshipped, even though the release started
    // out stable: what gets released is no longer the stable version whose API they would document.
    [Test]
    public async Task Release_WithAdditivePublicApi_BumpsMinor_AndLeavesApisUnshipped()
    {
        using var harness = new ReleaseHarness(new() {
            VersionSpec = "2.3",
            Dogfood = false,
            UnshippedPublicApi = "#nullable enable\nTest.Thing\n",
        });

        _ = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(harness.ReadFile("VERSION").Trim()).IsEqualTo("2.4-preview");
        await Assert.That(harness.ReadFile($"{ReleaseHarness.ApiFilesDirectory}/PublicAPI.Unshipped.txt")).Contains("Test.Thing");
        await Assert.That(harness.Repo.GetCommits(1)[0].ChangedFiles).IsEquivalentTo(["VERSION"]);
    }

    // bv reads the release asset lists before the push, so an unusable list reaches neither the release remote nor a feed.
    // The rollback then removes the release commit, and the initial commit is the last one again.
    private static async Task AssertBuildvanaSdkFailedAsync(ReleaseHarness harness, string messagePart)
    {
        var remoteTip = harness.Repo.GetRemoteTipSha();

        var exception = await Assert.That(() => harness.RunAsync()).Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");

        await Assert.That(exception.ExitCode).IsEqualTo(ExitCodes.BuildvanaSdkFailed);
        await Assert.That(exception.Message).Contains(messagePart);
        await Assert.That(harness.Events.Select(static x => x.Name)).DoesNotContain("nuget-push");
        await Assert.That(harness.Repo.GetRemoteTipSha()).IsEqualTo(remoteTip);
        await Assert.That(harness.Repo.GetCommits(1)[0].Message).IsEqualTo("Initial commit");
    }

    // What a documentation generator does to its output directory: one page added, one changed, one deleted.
    // A method rather than a lambda, for the reason ReleaseCommandReportingTests.WriteTwoFiles states.
    private static void RegenerateApiPages(ReleaseHarness harness)
    {
        harness.WriteFile("docs/api/New.md", "New.\n");
        harness.WriteFile("docs/api/Changed.md", "New.\n");
        File.Delete(Path.Combine(harness.Repo.RootPath, "docs", "api", "Stale.md"));
    }
}
