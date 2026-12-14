// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Sdk.Internal;

internal sealed class DocumentationRouteNamesTests
{
    [Test]
    [Arguments("Loading and saving", "loading-and-saving")]
    [Arguments("Pins, scopes, and policies", "pins-scopes-and-policies")]
    [Arguments("Café crème", "cafe-creme")]
    [Arguments("  --The `bv` tool--  ", "the-bv-tool")]
    [Arguments("C# 14", "c-14")]
    [Arguments("日本語", "")]
    [Arguments("", "")]
    public async Task Slugify_ReturnsSlug(string text, string expected)
        => await Assert.That(DocumentationRouteNames.Slugify(text)).IsEqualTo(expected);

    [Test]
    [Arguments("02-GettingStarted", "GettingStarted")]
    [Arguments("05_bv", "bv")]
    [Arguments("1. Intro", "Intro")]
    [Arguments("01 -_ Intro", "Intro")]
    [Arguments("2024.01-notes", "01-notes")]
    [Arguments("2024", "2024")]
    [Arguments("01-", "01-")]
    [Arguments("v01-notes", "v01-notes")]
    public async Task RemoveOrderPrefix_ReturnsName(string name, string expected)
        => await Assert.That(DocumentationRouteNames.RemoveOrderPrefix(name)).IsEqualTo(expected);

    [Test]
    [Arguments("a:b*c?d", "a_b_c_d")]
    [Arguments("name. ", "name")]
    [Arguments("...", "_")]
    [Arguments("", "_")]
    [Arguments("con", "_con")]
    [Arguments("Com1.page", "_Com1.page")]
    [Arguments("console", "console")]
    public async Task SanitizeFileName_ReturnsSafeName(string name, string expected)
        => await Assert.That(DocumentationRouteNames.SanitizeFileName(name)).IsEqualTo(expected);

    [Test]
    [Arguments("custom", "Some title", "01-name", "custom")]
    [Arguments("  custom  ", "Some title", "01-name", "custom")]
    [Arguments("Mixed.Case", "Some title", "01-name", "Mixed.Case")]
    [Arguments(null, "Some title", "01-name", "some-title")]
    [Arguments("a/b", "Some title", "01-name", "some-title")]
    [Arguments("page.html", "Some title", "01-name", "some-title")]
    [Arguments("PAGE.HTML", "Some title", "01-name", "some-title")]
    [Arguments("con", "Some title", "01-name", "some-title")]
    [Arguments("trailing.", "Some title", "01-name", "some-title")]
    [Arguments("   ", "Some title", "01-name", "some-title")]
    [Arguments(null, "???", "01-Name Of Page", "name-of-page")]
    [Arguments(null, "???", "01-日本", "01-日本")]
    public async Task GetSegment_ReturnsSegment(string? slug, string title, string name, string expected)
        => await Assert.That(DocumentationRouteNames.GetSegment(slug, title, name)).IsEqualTo(expected);
}
