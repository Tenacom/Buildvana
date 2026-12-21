// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Frozen;
using System.Linq;
using System.Text;
using Louis.Collections;
using Meziantou.Framework.Markdown;
using Meziantou.Framework.Markdown.Extensions.AutoIdentifiers;
using Meziantou.Framework.Markdown.Extensions.Yaml;
using Meziantou.Framework.Markdown.Renderers.Html;
using Meziantou.Framework.Markdown.Syntax;
using Meziantou.Framework.Markdown.Syntax.Inlines;

namespace Buildvana.Sdk.Internal;

// The facts about a Markdown page that its URL and its anchors depend on, read as MarkdownRenderer of
// Meziantou.DocumentationGenerator reads them:
// https://github.com/meziantou/Meziantou.DocumentationGenerator/blob/main/src/Meziantou.DocumentationGenerator/Content/MarkdownRenderer.cs
// RemovedAnchor is the id of a leading level-1 heading, which the generator removes from the page.
internal sealed record DocumentationMarkdownPage(string? Title, string? Slug, FrozenSet<string> Anchors, string? RemovedAnchor)
{
    // The extensions of the generator's pipeline, but for its component extension, which is internal to the generator.
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseYamlFrontMatter()
        .UsePipeTables()
        .UseTaskLists()
        .UseAutoIdentifiers(AutoIdentifierOptions.GitHub)
        .UseAlertBlocks()
        .UseAutoLinks()
        .UseFootnotes()
        .UseEmphasisExtras()
        .UsePreciseSourceLocation()
        .Build();

    // When the front matter is not valid YAML, throws DocumentationDiagnosticException, as DocumentationYaml.LoadMapping does.
    // The title is the one of the front matter, then the text of a leading level-1 heading.
    // The generator removes the leading heading from the page, so its anchor is not one of the page.
    public static DocumentationMarkdownPage Parse(string text, Func<string, DocumentationDiagnostic> createDiagnostic)
    {
        var document = MarkdownConverter.Parse(text, Pipeline);
        string? frontMatterTitle = null;
        string? slug = null;
        if (document.Descendants<YamlFrontMatterBlock>().FirstOrDefault() is { } frontMatter)
        {
            // Line counts from 0, and is the line of the opening "---", which Lines does not hold.
            var mapping = DocumentationYaml.LoadMapping(frontMatter.Lines.ToString(), frontMatter.Line + 2, createDiagnostic);
            if (mapping is not null)
            {
                frontMatterTitle = DocumentationYaml.GetString(mapping, "title");
                slug = DocumentationYaml.GetString(mapping, "slug");
            }
        }

        var leadingHeading = GetLeadingHeading(document);
        var title = frontMatterTitle ?? (leadingHeading is null ? null : GetPlainText(leadingHeading.Inline));
        var anchors = document.Descendants<HeadingBlock>()
            .Where(heading => heading != leadingHeading)
            .Select(heading => heading.GetAttributes().Id)
            .WhereNotNull()
            .ToFrozenSet(StringComparer.Ordinal);

        return new(title, slug, anchors, leadingHeading?.GetAttributes().Id);
    }

    // A leading heading is a level-1 heading that comes first, after the front matter and the link reference definitions.
    private static HeadingBlock? GetLeadingHeading(MarkdownDocument document)
    {
        var firstBlock = document.FirstOrDefault(block => block is not YamlFrontMatterBlock and not LinkReferenceDefinitionGroup);
        return firstBlock is HeadingBlock { Level: 1 } heading ? heading : null;
    }

    private static string GetPlainText(ContainerInline? inline)
    {
        if (inline is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var child in inline.Descendants<Inline>())
        {
            _ = child switch {
                LiteralInline literal => builder.Append(literal.Content.ToString()),
                CodeInline code => builder.Append(code.Content),
                LineBreakInline => builder.Append(' '),
                HtmlEntityInline entity => builder.Append(entity.Transcoded.ToString()),
                _ => builder,
            };
        }

        return builder.ToString().Trim();
    }
}
