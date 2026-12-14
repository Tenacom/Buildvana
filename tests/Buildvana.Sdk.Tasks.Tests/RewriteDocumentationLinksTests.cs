// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Xml.Linq;
using Buildvana.Core.Testing;
using Buildvana.Sdk.Tasks;

// Runs the task in a temporary home directory with a small documentation site:
// a home page, a folder with a title in _folder.yml, and pages whose titles come from the front matter, from a leading
// heading, and from the file name.
internal sealed class RewriteDocumentationLinksTests
{
    private const string SiteUrl = "https://example.com/Site/";
    private const string PinsUrl = $"{SiteUrl}bv/pins-scopes-and-policies.html";
    private const string OutputFileName = "obj/DocumentationLinks/Test.xml";

    [Test]
    public async Task Execute_ReplacesPathWithUrl()
    {
        using var home = CreateSite();
        var result = Run(home, ["docs/05-bv/01-pins.md"]);
        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Hrefs).IsEquivalentTo([PinsUrl]);
    }

    [Test]
    public async Task Execute_KeepsAnchor()
    {
        using var home = CreateSite();
        var result = Run(home, ["docs/05-bv/01-pins.md#update-policies"]);
        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Hrefs).IsEquivalentTo([$"{PinsUrl}#update-policies"]);
    }

    [Test]
    public async Task Execute_WithHomePage_ReturnsUrlOfSite()
    {
        using var home = CreateSite();
        var result = Run(home, ["docs/index.md#first-steps"]);
        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Hrefs).IsEquivalentTo([$"{SiteUrl}#first-steps"]);
    }

    [Test]
    public async Task Execute_TakesTitleFromLeadingHeading()
    {
        using var home = CreateSite();
        var result = Run(home, ["docs/05-bv/02-heading.md#details"]);
        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Hrefs).IsEquivalentTo([$"{SiteUrl}bv/a-heading-title.html#details"]);
    }

    [Test]
    public async Task Execute_TakesTitleFromFileName()
    {
        using var home = CreateSite();
        var result = Run(home, ["docs/05-bv/03-No Title.md"]);
        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Hrefs).IsEquivalentTo([$"{SiteUrl}bv/no-title.html"]);
    }

    [Test]
    public async Task Execute_TakesSlugFromFrontMatter()
    {
        using var home = CreateSite();
        var result = Run(home, ["docs/05-bv/04-slug.md"]);
        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Hrefs).IsEquivalentTo([$"{SiteUrl}bv/Custom.Slug.html"]);
    }

    [Test]
    public async Task Execute_TakesFolderSegmentFromFolderName()
    {
        using var home = CreateSite();
        home.WriteFile("docs/07-More Pages/page.md", "# Page\n");
        var result = Run(home, ["docs/07-More Pages/page.md"]);
        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Hrefs).IsEquivalentTo([$"{SiteUrl}more-pages/page.html"]);
    }

    [Test]
    [Arguments("docs/")]
    [Arguments("./docs/")]
    [Arguments("docs//")]
    public async Task Execute_WithContentRootEndingInSlash_ReplacesPathWithUrl(string contentRoot)
    {
        using var home = CreateSite();
        home.WriteFile(
            "docgen.json",
            $$"""{ "site": { "url": "https://example.com", "basePath": "/Site/" }, "content": { "root": "{{contentRoot}}" } }""");
        var result = Run(home, ["docs/05-bv/01-pins.md"]);
        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Hrefs).IsEquivalentTo([PinsUrl]);
    }

    [Test]
    public async Task Execute_WithPrerelease_ReturnsUrlInPreviewPart()
    {
        using var home = CreateSite();
        var result = Run(home, ["docs/05-bv/01-pins.md"], isPrerelease: true);
        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Hrefs).IsEquivalentTo([$"{SiteUrl}preview/bv/pins-scopes-and-policies.html"]);
    }

    [Test]
    public async Task Execute_WithPrereleaseAndPreviewPath_ReturnsUrlInPreviewPart()
    {
        using var home = CreateSite();
        home.WriteFile("buildvana.jsonc", """{ "documentation": { "previewPath": "next" } }""");
        var result = Run(home, ["docs/05-bv/01-pins.md"], isPrerelease: true);
        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Hrefs).IsEquivalentTo([$"{SiteUrl}next/bv/pins-scopes-and-policies.html"]);
    }

    [Test]
    public async Task Execute_WithPrereleaseAndNoPreviewPart_ReturnsUrlInStablePart()
    {
        using var home = CreateSite();
        home.WriteFile("buildvana.jsonc", """{ "documentation": { "previewPath": "" } }""");
        var result = Run(home, ["docs/05-bv/01-pins.md"], isPrerelease: true);
        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Hrefs).IsEquivalentTo([PinsUrl]);
    }

    [Test]
    [Arguments("https://example.org/page.html")]
    [Arguments("mailto:someone@example.org")]
    [Arguments("other/05-bv/01-pins.md")]
    [Arguments("#local")]
    public async Task Execute_LeavesOtherHrefAlone(string href)
    {
        using var home = CreateSite();
        var result = Run(home, [href]);
        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Hrefs).IsEquivalentTo([href]);
    }

    [Test]
    public async Task Execute_WithUrlsAlone_CopiesFileWithoutReadingSiteConfiguration()
    {
        using var home = CreateSite();
        home.WriteFile("docgen.json", "not JSON");
        var result = Run(home, ["https://example.org/page.html"]);
        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(result.Output).IsEqualTo(result.Input);
    }

    [Test]
    [Arguments("docs/05-bv/missing.md")]
    [Arguments("docs/05-BV/01-pins.md")]
    [Arguments("docs/05-bv/01-PINS.md")]
    [Arguments("docs/05-bv/_folder.yml")]
    [Arguments("docs/05-bv")]
    [Arguments("docs/05-bv/../index.md")]
    [Arguments("docs/drafts/draft.md")]
    [Arguments("docs/.hidden/page.md")]
    public async Task Execute_WithPathToNoPage_ReportsBVSDK1800(string href)
    {
        using var home = CreateSite();
        var result = Run(home, [href]);
        await Assert.That(result.Errors).HasSingleItem();
        await Assert.That(result.Errors[0]).StartsWith("BVSDK1800:");
        await Assert.That(result.Errors[0]).Contains("M:Test.Method");
        await Assert.That(result.Output).IsNull();
    }

    [Test]
    [Arguments("docs/05-bv/01-pins.md#no-such-heading")]
    [Arguments("docs/05-bv/01-pins.md#Update-Policies")]
    [Arguments("docs/05-bv/02-heading.md#a-heading-title")]
    [Arguments("docs/05-bv/01-pins.md#")]
    public async Task Execute_WithAnchorToNoHeading_ReportsBVSDK1801(string href)
    {
        using var home = CreateSite();
        var result = Run(home, [href]);
        await Assert.That(result.Errors).HasSingleItem();
        await Assert.That(result.Errors[0]).StartsWith("BVSDK1801:");
        await Assert.That(result.Output).IsNull();
    }

    [Test]
    public async Task Execute_ReportsEachLinkToNoPage()
    {
        using var home = CreateSite();
        var result = Run(home, ["docs/one.md", "docs/05-bv/01-pins.md", "docs/two.md"]);
        await Assert.That(result.Errors.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Execute_WithNoSiteUrl_ReportsBVSDK1802()
    {
        using var home = CreateSite();
        home.WriteFile("docgen.json", """{ "content": { "root": "docs" } }""");
        var result = Run(home, ["docs/05-bv/01-pins.md"]);
        await Assert.That(result.Errors).HasSingleItem();
        await Assert.That(result.Errors[0]).StartsWith("BVSDK1802:");
    }

    [Test]
    [Arguments("not JSON")]
    [Arguments("""{ "site": "https://example.com" }""")]
    [Arguments("""{ "content": { "root": "docs", "exclude": [ 1 ] } }""")]
    public async Task Execute_WithUnreadableSiteConfiguration_ReportsBVSDK1803(string text)
    {
        using var home = CreateSite();
        home.WriteFile("docgen.json", text);
        var result = Run(home, ["docs/05-bv/01-pins.md"]);
        await Assert.That(result.Errors).HasSingleItem();
        await Assert.That(result.Errors[0]).StartsWith("BVSDK1803:");
    }

    [Test]
    public async Task Execute_WithUnreadableFrontMatter_ReportsBVSDK1804()
    {
        using var home = CreateSite();
        home.WriteFile("docs/broken.md", "---\ntitle: [unclosed\n---\n\nText.\n");
        var result = Run(home, ["docs/broken.md"]);
        await Assert.That(result.Errors).HasSingleItem();
        await Assert.That(result.Errors[0]).StartsWith("BVSDK1804:");
    }

    [Test]
    public async Task Execute_WithUnreadableFolderMetadata_ReportsBVSDK1805()
    {
        using var home = CreateSite();
        home.WriteFile("docs/broken/_folder.yml", "title: [unclosed\n");
        home.WriteFile("docs/broken/page.md", "# Page\n");
        var result = Run(home, ["docs/broken/page.md"]);
        await Assert.That(result.Errors).HasSingleItem();
        await Assert.That(result.Errors[0]).StartsWith("BVSDK1805:");
    }

    [Test]
    public async Task Execute_WithUnchangedContent_DoesNotRewriteOutputFile()
    {
        using var home = CreateSite();
        _ = Run(home, ["docs/05-bv/01-pins.md"]);
        var outputPath = home.GetFullPath(OutputFileName);
        var pastTime = DateTime.UtcNow.AddHours(-1);
        File.SetLastWriteTimeUtc(outputPath, pastTime);
        _ = Run(home, ["docs/05-bv/01-pins.md"]);
        await Assert.That(File.GetLastWriteTimeUtc(outputPath)).IsEqualTo(pastTime);
    }

    [Test]
    public async Task Execute_AfterChangeToPage_RewritesOutputFile()
    {
        using var home = CreateSite();
        _ = Run(home, ["docs/05-bv/01-pins.md"]);
        home.WriteFile("docs/05-bv/01-pins.md", "---\ntitle: Pins\n---\n");
        var result = Run(home, ["docs/05-bv/01-pins.md"]);
        await Assert.That(result.Hrefs).IsEquivalentTo([$"{SiteUrl}bv/pins.html"]);
    }

    private static TempHome CreateSite()
    {
        var home = new TempHome();
        home.WriteFile(
            "docgen.json",
            """
            {
              // Comments and trailing commas are accepted.
              "site": { "url": "https://example.com", "basePath": "/Site/", },
              "content": { "root": "docs", "exclude": [ "drafts/**" ] },
            }
            """);
        home.WriteFile("docs/index.md", "---\ntitle: Introduction\n---\n\n## First steps\n");
        home.WriteFile("docs/05-bv/_folder.yml", "title: bv\n");
        home.WriteFile("docs/05-bv/01-pins.md", "---\ntitle: Pins, scopes, and policies\n---\n\n## Update policies\n\nText.\n");
        home.WriteFile("docs/05-bv/02-heading.md", "# A heading title\n\n## Details\n");
        home.WriteFile("docs/05-bv/03-No Title.md", "Text.\n");
        home.WriteFile("docs/05-bv/04-slug.md", "---\ntitle: Slug\nslug: Custom.Slug\n---\n");
        home.WriteFile("docs/drafts/draft.md", "# Draft\n");
        home.WriteFile("docs/.hidden/page.md", "# Hidden\n");
        if (OperatingSystem.IsWindows())
        {
            var hidden = new DirectoryInfo(home.GetFullPath("docs/.hidden"));
            hidden.Attributes |= FileAttributes.Hidden;
        }

        return home;
    }

    private static (IReadOnlyList<string> Errors, IReadOnlyList<string> Hrefs, string Input, string? Output) Run(
        TempHome home,
        IReadOnlyList<string> hrefs,
        bool isPrerelease = false)
    {
        var members = string.Concat(hrefs.Select(href => $"""<seealso href="{href}">Link</seealso>"""));
        var input = $"""
            <?xml version="1.0"?>
            <doc>
                <members>
                    <member name="M:Test.Method">
                        <summary>Text.</summary>
                        {members}
                    </member>
                </members>
            </doc>
            """;
        home.WriteFile("obj/Test.xml", input);
        var outputPath = home.GetFullPath(OutputFileName);
        var engine = new RecordingBuildEngine();
        var task = new RewriteDocumentationLinks {
            BuildEngine = engine,
            HomeDirectory = home.RootPath,
            DocumentationFile = home.GetFullPath("obj/Test.xml"),
            OutputFile = outputPath,
            IsPrerelease = isPrerelease,
        };
        _ = task.Execute();
        var output = File.Exists(outputPath) ? File.ReadAllText(outputPath) : null;
        List<string> resultHrefs = output is null
            ? []
            : [.. XDocument.Parse(output).Descendants("seealso").Select(element => element.Attribute("href")?.Value ?? string.Empty)];
        return ([.. engine.Errors.Select(error => error.Message ?? string.Empty)], resultHrefs, input, output);
    }
}
