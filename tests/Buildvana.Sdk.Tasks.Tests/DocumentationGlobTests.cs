// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Sdk.Internal;

internal sealed class DocumentationGlobTests
{
    [Test]
    [Arguments("draft.md", "draft.md", true)]
    [Arguments("draft.md", "notes/draft.md", false)]
    [Arguments("/draft.md", "draft.md", true)]
    [Arguments("DRAFT.MD", "draft.md", true)]
    [Arguments("*.md", "draft.md", true)]
    [Arguments("*.md", "notes/draft.md", false)]
    [Arguments("notes/*.md", "notes/draft.md", true)]
    [Arguments("notes/*.md", "notes/deep/draft.md", false)]
    [Arguments("notes\\*.md", "notes/draft.md", true)]
    [Arguments("**/draft.md", "draft.md", true)]
    [Arguments("**/draft.md", "a/b/draft.md", true)]
    [Arguments("**/draft.md", "a/b/my-draft.md", false)]
    [Arguments("notes/**", "notes/a/b.md", true)]
    [Arguments("notes/**", "other/a.md", false)]
    [Arguments("**.md", "a/b.md", true)]
    [Arguments("d?aft.md", "draft.md", true)]
    [Arguments("a?b.md", "a/b.md", false)]
    [Arguments("draft", "draft.md", false)]
    public async Task IsMatch_MatchesPath(string pattern, string path, bool expected)
        => await Assert.That(new DocumentationGlob(pattern).IsMatch(path)).IsEqualTo(expected);
}
