// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Xml.Linq;
using Buildvana.Core.Testing;
using Buildvana.Sdk.Tasks;
using Microsoft.Build.Framework;
using TaskItem = Microsoft.Build.Utilities.TaskItem;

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
    [Arguments("docs/05-bv//01-pins.md")]
    [Arguments("docs//05-bv/01-pins.md")]
    [Arguments("docs/./index.md")]
    [Arguments("docs/05-bv/../index.md")]
    [Arguments("docs/05-bv/..")]
    [Arguments("docs/05-bv/.")]
    [Arguments("docs/05-bx//01-pins.md")]
    public Task Execute_WithInvalidName_ReportsBVSDK1800(string href)
        => AssertSingleError(href, "BVSDK1800", $"'{href}' contains an empty path segment, '.', or '..'.");

    [Test]
    [Arguments("docs/05-bx/01-pins.md", "'docs/05-bx' does not exist.")]
    [Arguments("docs/05-bx/", "'docs/05-bx' does not exist.")]
    [Arguments("docs/05-bv/missing.md", "'docs/05-bv/missing.md' does not exist.")]
    [Arguments("docs/05-bv/01-pins.md/page.md", "'docs/05-bv/01-pins.md/page.md' does not exist.")]
    public Task Execute_WithPathToNoEntry_ReportsBVSDK1801(string href, string message)
        => AssertSingleError(href, "BVSDK1801", message);

    [Test]
    [Arguments("docs/05-BV/01-pins.md", "'docs/05-BV' does not exist. Did you mean 'docs/05-bv'?")]
    [Arguments("docs/05-bv/01-PINS.md", "'docs/05-bv/01-PINS.md' does not exist. Did you mean 'docs/05-bv/01-pins.md'?")]
    public Task Execute_WithPathInOtherCase_ReportsBVSDK1802(string href, string message)
        => AssertSingleError(href, "BVSDK1802", message);

    [Test]
    public Task Execute_WithPathThroughHiddenEntry_ReportsBVSDK1803()
        => AssertSingleError(
            "docs/.hidden/page.md",
            "BVSDK1803",
            "'docs/.hidden' is hidden, a system entry, or a link. The documentation site skips such entries.");

    [Test]
    [Arguments("docs/05-bv/_folder.yml")]
    [Arguments("docs/05-bv")]
    [Arguments("docs/05-bv/")]
    [Arguments("docs/")]
    public Task Execute_WithPathToNoMarkdownFile_ReportsBVSDK1804(string href)
        => AssertSingleError(href, "BVSDK1804", $"'{href}' is not a Markdown file.");

    [Test]
    public Task Execute_WithPathToExcludedFile_ReportsBVSDK1805()
        => AssertSingleError(
            "docs/drafts/draft.md",
            "BVSDK1805",
            "'docs/drafts/draft.md' is excluded by 'content.exclude' in 'docgen.json'.");

    [Test]
    public Task Execute_WithEmptyAnchor_ReportsBVSDK1806()
        => AssertSingleError("docs/05-bv/01-pins.md#", "BVSDK1806", "'docs/05-bv/01-pins.md#' has an empty anchor.");

    [Test]
    [Arguments("no-such-heading")]
    [Arguments("Update-Policies")]
    public Task Execute_WithAnchorToNoHeading_ReportsBVSDK1807(string anchor)
        => AssertSingleError(
            $"docs/05-bv/01-pins.md#{anchor}",
            "BVSDK1807",
            $"'docs/05-bv/01-pins.md' has no heading '{anchor}'.");

    [Test]
    public Task Execute_WithAnchorToLeadingHeading_ReportsBVSDK1808()
    {
        const string page = "docs/05-bv/02-heading.md";
        const string anchor = "a-heading-title";
        return AssertSingleError(
            $"{page}#{anchor}",
            "BVSDK1808",
            $"The anchor '{anchor}' names the title of '{page}', which has no anchor. Link the page without '#{anchor}'.");
    }

    [Test]
    public async Task Execute_ReportsEachLinkToNoPage()
    {
        using var home = CreateSite();
        var result = Run(home, ["docs/one.md", "docs/05-bv/01-pins.md", "docs/two.md"]);
        await Assert.That(result.Errors.Length).IsEqualTo(2);
    }

    [Test]
    public async Task Execute_WithFailingLinkInSourceFiles_ReportsEachPlaceOfLink()
    {
        using var home = CreateSite();
        home.WriteFile(
            "src/Widget.cs",
            """
            /// <summary>Text.</summary>
            /// <seealso href="docs/missing.md">Link</seealso>
            public class Widget
            {
                /// <seealso href='docs/missing.md'>Link</seealso>
                /// <seealso href="docs/missing.md#anchor">Link</seealso>
                public void Method() => _ = "docs/missing.md";
            }
            """);
        home.WriteFile("src/Other.cs", "public class Other;\n");
        var result = Run(home, ["docs/missing.md"], sourceFiles: ["src/Other.cs", "src/Widget.cs"]);
        var locations = result.Errors.Select(error => (error.File, error.LineNumber, error.ColumnNumber)).ToList();
        var file = home.GetFullPath("src/Widget.cs");
        await Assert.That(locations).IsEquivalentTo([(file, 2, 20), (file, 5, 24)]);
    }

    [Test]
    public async Task Execute_WithFailingLinkOutsideSourceFiles_ReportsLineOfXmlDocumentationFile()
    {
        using var home = CreateSite();
        home.WriteFile("src/Other.cs", "public class Other;\n");
        var result = Run(home, ["docs/missing.md"], sourceFiles: ["src/Other.cs"]);
        var error = result.Errors.Single();
        await Assert.That(error.File).IsEqualTo(home.GetFullPath("obj/Test.xml"));
        await Assert.That(error.LineNumber).IsEqualTo(6);
        await Assert.That(error.ColumnNumber).IsEqualTo(22);
    }

    [Test]
    public async Task Execute_WithNoSiteUrl_ReportsBVSDK1809()
    {
        using var home = CreateSite();
        home.WriteFile("docgen.json", """{ "content": { "root": "docs" } }""");
        var result = Run(home, ["docs/05-bv/01-pins.md"]);
        var error = result.Errors.Single();
        await Assert.That(error.Code).IsEqualTo("BVSDK1809");
        await Assert.That(error.Message).IsEqualTo("'site.url' should be an absolute URL.");
        await Assert.That(error.File).IsEqualTo(home.GetFullPath("docgen.json"));
    }

    [Test]
    public async Task Execute_WithMissingContentRoot_ReportsBVSDK1810Once()
    {
        using var home = CreateSite();
        home.WriteFile("docgen.json", """{ "site": { "url": "https://example.com" }, "content": { "root": "pages" } }""");
        var result = Run(home, ["pages/one.md", "pages/two.md"]);
        var error = result.Errors.Single();
        await Assert.That(error.Code).IsEqualTo("BVSDK1810");
        await Assert.That(error.Message).IsEqualTo("The content root 'pages' does not exist.");
    }

    [Test]
    [Arguments("not JSON")]
    [Arguments("""{ "site": "https://example.com" }""")]
    [Arguments("""{ "content": { "root": "docs", "exclude": [ 1 ] } }""")]
    public async Task Execute_WithUnreadableSiteConfiguration_ReportsBVSDK1811(string text)
    {
        using var home = CreateSite();
        home.WriteFile("docgen.json", text);
        var result = Run(home, ["docs/05-bv/01-pins.md"]);
        var error = result.Errors.Single();
        await Assert.That(error.Code).IsEqualTo("BVSDK1811");
        await Assert.That(error.File).IsEqualTo(home.GetFullPath("docgen.json"));
    }

    [Test]
    public async Task Execute_WithInvalidJson_ReportsPositionOfError()
    {
        using var home = CreateSite();
        home.WriteFile("docgen.json", "{\n  \"site\": }\n");
        var result = Run(home, ["docs/05-bv/01-pins.md"]);
        var error = result.Errors.Single();
        await Assert.That(error.LineNumber).IsEqualTo(2);
        await Assert.That(error.ColumnNumber).IsEqualTo(11);
    }

    [Test]
    public async Task Execute_WithUnreadableFrontMatter_ReportsBVSDK1812()
    {
        using var home = CreateSite();
        home.WriteFile("docs/broken.md", "---\na: 1\nb: c: d\n---\n\nText.\n");
        var result = Run(home, ["docs/broken.md"]);
        var error = result.Errors.Single();
        await Assert.That(error.Code).IsEqualTo("BVSDK1812");
        await Assert.That(error.Message).StartsWith("Could not read the front matter of 'docs/broken.md'. ");
        await Assert.That(error.Message).DoesNotContain("(Lin: ");
        await Assert.That((error.File, error.LineNumber, error.ColumnNumber)).IsEqualTo((home.GetFullPath("docs/broken.md"), 3, 5));
    }

    [Test]
    public async Task Execute_WithUnreadableFolderMetadata_ReportsBVSDK1813()
    {
        using var home = CreateSite();
        home.WriteFile("docs/broken/_folder.yml", "a: 1\nb: c: d\n");
        home.WriteFile("docs/broken/page.md", "# Page\n");
        var result = Run(home, ["docs/broken/page.md"]);
        var error = result.Errors.Single();
        await Assert.That(error.Code).IsEqualTo("BVSDK1813");
        await Assert.That(error.Message).StartsWith("Could not read 'docs/broken/_folder.yml'. ");
        await Assert.That(error.Message).DoesNotContain("(Lin: ");
        await Assert.That((error.File, error.LineNumber, error.ColumnNumber))
            .IsEqualTo((home.GetFullPath("docs/broken/_folder.yml"), 2, 5));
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

    private static async Task AssertSingleError(string href, string code, string message)
    {
        using var home = CreateSite();
        var result = Run(home, [href]);
        var error = result.Errors.Single();
        await Assert.That(error.Code).IsEqualTo(code);
        await Assert.That(error.Message).IsEqualTo(message);
        await Assert.That(result.Output).IsNull();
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
        if (!OperatingSystem.IsWindows())
        {
            return home;
        }

        var hidden = new DirectoryInfo(home.GetFullPath("docs/.hidden"));
        hidden.Attributes |= FileAttributes.Hidden;

        return home;
    }

    private static (BuildErrorEventArgs[] Errors, IReadOnlyList<string> Hrefs, string Input, string? Output) Run(
        TempHome home,
        IReadOnlyList<string> hrefs,
        bool isPrerelease = false,
        IReadOnlyList<string>? sourceFiles = null)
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
            SourceFiles = [.. (sourceFiles ?? []).Select(file => new TaskItem(home.GetFullPath(file)))],
        };
        _ = task.Execute();
        var output = File.Exists(outputPath) ? File.ReadAllText(outputPath) : null;
        List<string> resultHrefs = output is null
            ? []
            : [.. XDocument.Parse(output).Descendants("seealso").Select(element => element.Attribute("href")?.Value ?? string.Empty)];
        return ([.. engine.Errors], resultHrefs, input, output);
    }
}
