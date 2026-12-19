// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;

/// <summary>
/// End-to-end tests of the <c>release</c> command on a real GitHub host, whose API answers from a table
/// (see <see cref="ReleaseHarnessOptions.GitHubApi"/>).
/// </summary>
/// <remarks>
/// <para>The repository URL of the harness is not <c>github.com</c>, so the host is taken for a GitHub
/// Enterprise Server, with its API under <c>/api/v3</c>.</para>
/// </remarks>
[NotInParallel]
internal sealed class ReleaseCommandGitHubTests
{
    private const string ReleasedVersion = "2.3.2-preview";
    private const string ApiRepositoryUrl = "https://git.example.invalid/api/v3/repos/tenacom/test-repo";
    private const string UploadUrl = "https://uploads.example.invalid/repos/tenacom/test-repo/releases/42/assets";

    // The answer GitHub gives to the GITHUB_TOKEN of a workflow, whatever the permissions of the job.
    private const string WorkflowTokenRepository =
        """{"private":false,"permissions":{"admin":false,"maintain":false,"push":false,"triage":false,"pull":false}}""";

    // GitHub reports no permission of a workflow token, so a release reads none, and succeeds with that answer.
    [Test]
    public async Task Release_ChecksAccess_StagesADraftOnTheTag_AndPublishesIt()
    {
        var api = Answering(new StubHttpAnswer(HttpStatusCode.Created, """{"id":7}"""));
        using var harness = new ReleaseHarness(new() { GitHubApi = api });

        var exitCode = await harness.RunAsync().ConfigureAwait(false);

        await Assert.That(exitCode).IsEqualTo(ExitCodes.Success);
        var requests = api.Requests;
        await Assert.That(requests[0].Method).IsEqualTo(HttpMethod.Get);
        await Assert.That(requests[0].Url).IsEqualTo(ApiRepositoryUrl);

        var releaseCommitSha = harness.Repo.GetCommits(2)[1].Sha;
        var notes = requests[1];
        await Assert.That(notes.Url).IsEqualTo(ApiRepositoryUrl + "/releases/generate-notes");
        await Assert.That(notes.Body).IsEqualTo($$"""{"tag_name":"{{ReleasedVersion}}","target_commitish":"{{releaseCommitSha}}"}""");

        var draft = requests[2];
        await Assert.That(draft.Method).IsEqualTo(HttpMethod.Post);
        await Assert.That(draft.Url).IsEqualTo(ApiRepositoryUrl + "/releases");
        await Assert.That(draft.Body).Contains($"\"tag_name\":\"{ReleasedVersion}\",\"name\":\"{ReleasedVersion}\"");
        await Assert.That(draft.Body).Contains($"\"target_commitish\":\"{releaseCommitSha}\"");
        await Assert.That(draft.Body).Contains("https://git.example.invalid/tenacom/test-repo/blob/release/CHANGELOG.md");
        await Assert.That(draft.Body).Contains("## What");
        await Assert.That(draft.Body).Contains("\"draft\":true");

        // One upload per asset, then the update that publishes the draft.
        var uploads = requests.Where(static x => x.Url.StartsWith(UploadUrl, StringComparison.Ordinal)).ToArray();
        await Assert.That(uploads.Length).IsEqualTo(5);
        var update = requests[^1];
        await Assert.That(update.Method).IsEqualTo(HttpMethod.Patch);
        await Assert.That(update.Url).IsEqualTo(ApiRepositoryUrl + "/releases/42");
        await Assert.That(update.Body).IsEqualTo("""{"draft":false}""");
        await Assert.That(harness.Repo.GetRemoteTagSha(ReleasedVersion)).IsEqualTo(releaseCommitSha);
    }

    // The access check runs before the release commit, so a refusal leaves nothing to roll back.
    [Test]
    public async Task Release_WhenTheRepositoryCannotBeReached_FailsBeforeTheReleaseCommit()
    {
        var api = Answering(
            new StubHttpAnswer(HttpStatusCode.Created, """{"id":7}"""),
            repository: """{"message":"Not Found"}""",
            repositoryStatus: HttpStatusCode.NotFound);
        using var harness = new ReleaseHarness(new() { GitHubApi = api });
        var head = harness.Repo.HeadSha;

        // ReSharper disable once AccessToDisposedClosure // False positive: the assertion invokes Act before the harness is disposed
        Task<int> Act() => harness.RunAsync();

        await Assert.That(Act).Throws<BuildFailedException>().WithMessageContaining("Not Found", StringComparison.Ordinal);
        await Assert.That(api.Requests.Count).IsEqualTo(1);
        await Assert.That(harness.Repo.HeadSha).IsEqualTo(head);
        await Assert.That(harness.Events.Select(static x => x.Name)).DoesNotContain("pack");
    }

    // The assets are checked before the push, so a refused asset reaches neither the remote nor the feed.
    [Test]
    public async Task Release_WithTwoAssetsOfTheSameFileName_FailsBeforeThePush()
    {
        var api = Answering(new StubHttpAnswer(HttpStatusCode.Created, """{"id":7}"""));
        using var harness = new ReleaseHarness(new() { GitHubApi = api, WithHook = true });
        var remoteTip = harness.Repo.GetRemoteTipSha();
        var artifactsPath = harness.ArtifactsPath;

        harness.HookBehavior = () => {
            var directory = Directory.CreateDirectory(Path.Combine(artifactsPath, "other")).FullName;
            var path = Path.Combine(directory, "setup.exe");
            File.WriteAllText(path, "fake setup");
            File.WriteAllText(
                Path.Combine(artifactsPath, "Other.assets.txt"),
                $"{path}\tapplication/vnd.microsoft.portable-executable\tOther setup program\n");
        };

        // ReSharper disable once AccessToDisposedClosure // False positive: the assertion invokes Act before the harness is disposed
        Task<int> Act() => harness.RunAsync();

        await Assert.That(Act)
            .Throws<BuildFailedException>()
            .WithMessage(
                "GitHub refuses the release assets:\n- More than one asset has the file name 'setup.exe'.",
                StringComparison.Ordinal);
        await Assert.That(harness.Events.Select(static x => x.Name)).DoesNotContain("nuget-push");
        await Assert.That(api.Requests.Any(static x => x.Url.StartsWith(UploadUrl, StringComparison.Ordinal))).IsFalse();
        await Assert.That(harness.Repo.GetRemoteTipSha()).IsEqualTo(remoteTip);
        await Assert.That(harness.Repo.GetRemoteTagSha(ReleasedVersion)).IsNull();
    }

    // The uploads get the fallback answer, which refuses them, so the staging fails after the tag is pushed,
    // and before the packages reach the feed.
    [Test]
    public async Task Release_WhenAnUploadFails_DeletesTheDraft_AndTheTag_BeforeTheNuGetPush()
    {
        var api = Answering(new StubHttpAnswer(HttpStatusCode.UnprocessableEntity, """{"message":"Validation Failed"}"""));
        using var harness = new ReleaseHarness(new() { GitHubApi = api });

        // ReSharper disable once AccessToDisposedClosure // False positive: the assertion invokes Act before the harness is disposed
        Task<int> Act() => harness.RunAsync();

        await Assert.That(Act).Throws<BuildFailedException>().WithMessageContaining("Validation Failed", StringComparison.Ordinal);
        await Assert.That(harness.Events.Select(static x => x.Name)).DoesNotContain("nuget-push");
        var delete = api.Requests[^1];
        await Assert.That(delete.Method).IsEqualTo(HttpMethod.Delete);
        await Assert.That(delete.Url).IsEqualTo(ApiRepositoryUrl + "/releases/42");
        await Assert.That(harness.Notices).Contains($"Deleted the draft release on tag {ReleasedVersion}.");
        await Assert.That(harness.Repo.GetRemoteTagSha(ReleasedVersion)).IsNull();
    }

    // A draft deleted by someone else leaves nothing to undo, so the rollback reports it and goes on.
    [Test]
    public async Task Release_WhenAnUploadFails_AndTheDraftIsGone_ReportsIt_AndDeletesTheTag()
    {
        var api = Answering(
            new StubHttpAnswer(HttpStatusCode.UnprocessableEntity, """{"message":"Validation Failed"}"""),
            new StubHttpAnswer(HttpStatusCode.NotFound, """{"message":"Not Found"}"""));
        using var harness = new ReleaseHarness(new() { GitHubApi = api });

        // ReSharper disable once AccessToDisposedClosure // False positive: the assertion invokes Act before the harness is disposed
        Task<int> Act() => harness.RunAsync();

        _ = await Assert.That(Act).Throws<BuildFailedException>();
        await Assert.That(api.Requests[^1].Method).IsEqualTo(HttpMethod.Delete);
        var messages = harness.Reporter.Messages;
        await Assert.That(messages.Select(static x => x.Message)).Contains($"Draft release on tag {ReleasedVersion} not found.");
        await Assert.That(harness.Notices).DoesNotContain($"Deleted the draft release on tag {ReleasedVersion}.");
        var warnings = messages.Where(static x => x.Level == MessageLevel.Warning).Select(static x => x.Message);
        await Assert.That(warnings.Any(static x => x.Contains("rollback", StringComparison.Ordinal))).IsFalse();
        await Assert.That(harness.Repo.GetRemoteTagSha(ReleasedVersion)).IsNull();
    }

    [Test]
    public async Task Release_WhenTheNuGetPushFails_DeletesTheDraft_AndTheTag()
    {
        var api = Answering(new StubHttpAnswer(HttpStatusCode.Created, """{"id":7}"""));
        using var harness = new ReleaseHarness(new() { GitHubApi = api, FailNuGetPush = true });

        // ReSharper disable once AccessToDisposedClosure // False positive: the assertion invokes Act before the harness is disposed
        Task<int> Act() => harness.RunAsync();

        _ = await Assert.That(Act).Throws<BuildFailedException>();
        await Assert.That(api.Requests.Count(static x => x.Url.StartsWith(UploadUrl, StringComparison.Ordinal))).IsEqualTo(5);
        await Assert.That(api.Requests.Any(static x => x.Method == HttpMethod.Patch)).IsFalse();
        var delete = api.Requests[^1];
        await Assert.That(delete.Method).IsEqualTo(HttpMethod.Delete);
        await Assert.That(delete.Url).IsEqualTo(ApiRepositoryUrl + "/releases/42");
        await Assert.That(harness.Notices).Contains($"Deleted the draft release on tag {ReleasedVersion}.");
        await Assert.That(harness.Repo.GetRemoteTagSha(ReleasedVersion)).IsNull();
    }

    // The repository, the notes, the draft, the update, and the deletion have answers. The repository gets the answer
    // of a workflow token unless repository names another one. The deletion succeeds unless deletion names another
    // answer. Every other request, the uploads included, gets the fallback answer.
    private static StubHttpMessageHandler Answering(
        StubHttpAnswer fallback,
        StubHttpAnswer? deletion = null,
        string repository = WorkflowTokenRepository,
        HttpStatusCode repositoryStatus = HttpStatusCode.OK)
        => new(
            new Dictionary<(HttpMethod Method, string Url), StubHttpAnswer> {
                [(HttpMethod.Get, ApiRepositoryUrl)] = new(repositoryStatus, repository),
                [(HttpMethod.Post, ApiRepositoryUrl + "/releases")] = new(
                    HttpStatusCode.Created,
                    $$"""{"id":42,"upload_url":"{{UploadUrl}}{?name,label}","draft":true}"""),
                [(HttpMethod.Post, ApiRepositoryUrl + "/releases/generate-notes")] = new(
                    HttpStatusCode.OK,
                    """{"name":"notes","body":"## What's Changed"}"""),
                [(HttpMethod.Patch, ApiRepositoryUrl + "/releases/42")] = new(HttpStatusCode.OK, """{"id":42}"""),
                [(HttpMethod.Delete, ApiRepositoryUrl + "/releases/42")] = deletion ?? new(HttpStatusCode.NoContent),
            },
            fallback);
}
