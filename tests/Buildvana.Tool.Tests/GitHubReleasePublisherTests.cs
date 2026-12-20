// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Net;
using Buildvana.Core;
using Buildvana.Tool.Services.Release;

// The publisher runs over the service graph of a release harness, with a real GitHub host whose API answers
// from a table. The repository URL of the harness is not github.com, so the API is under /api/v3.
[NotInParallel]
internal sealed class GitHubReleasePublisherTests
{
    private const string Tag = "1.0.0";
    private const string ApiRepositoryUrl = "https://git.example.invalid/api/v3/repos/tenacom/test-repo";
    private const string UploadUrl = "https://uploads.example.invalid/repos/tenacom/test-repo/releases/42/assets";

    [Test]
    public async Task PublishAsync_BeforeStageAsync_Throws()
    {
        var api = Answering();
        using var harness = new ReleaseHarness(new() { GitHubApi = api });
        var publisher = harness.CreateReleasePublisher();

        await Assert.That(publisher.PublishAsync)
            .Throws<InvalidOperationException>()
            .WithMessageContaining("before staging it", StringComparison.Ordinal);
        await Assert.That(api.Requests).IsEmpty();
    }

    // The draft exists once its creation succeeds, but the stage completes only after the last upload.
    [Test]
    public async Task PublishAsync_AfterAFailedUpload_Throws_AndLeavesTheDraftUnpublished()
    {
        var api = Answering();
        using var harness = new ReleaseHarness(new() { GitHubApi = api });
        harness.WriteFile("setup.exe", "fake setup");
        ReleaseAsset[] assets = [
            new(Path.Combine(harness.Repo.RootPath, "setup.exe"), "Setup program", "application/vnd.microsoft.portable-executable"),
        ];
        var publisher = harness.CreateReleasePublisher();

        await Assert.That(() => publisher.StageAsync(Tag, "abc123", assets)).Throws<BuildFailedException>();
        await Assert.That(publisher.PublishAsync)
            .Throws<InvalidOperationException>()
            .WithMessageContaining("before staging it", StringComparison.Ordinal);
        await Assert.That(api.Requests.Any(static x => x.Url.StartsWith(UploadUrl, StringComparison.Ordinal))).IsTrue();
        await Assert.That(api.Requests.Any(static x => x.Method == HttpMethod.Patch)).IsFalse();
    }

    // The notes and the draft have answers. Every other request, the uploads included, gets an answer that
    // refuses it.
    private static StubHttpMessageHandler Answering()
        => new(
            new Dictionary<(HttpMethod Method, string Url), StubHttpAnswer> {
                [(HttpMethod.Post, ApiRepositoryUrl + "/releases")] = new(
                    HttpStatusCode.Created,
                    $$"""{"id":42,"upload_url":"{{UploadUrl}}{?name,label}","draft":true}"""),
                [(HttpMethod.Post, ApiRepositoryUrl + "/releases/generate-notes")] = new(
                    HttpStatusCode.OK,
                    """{"name":"notes","body":"## What's Changed"}"""),
            },
            new StubHttpAnswer(HttpStatusCode.UnprocessableEntity, """{"message":"Validation Failed"}"""));
}
