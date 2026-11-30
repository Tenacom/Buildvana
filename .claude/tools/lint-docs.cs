// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

/*
 * Checks the user documentation against the rules that a tool can measure. The rules are in
 * `.claude/rules/common/documentation.md`, in `.claude/rules/common/changelog-bullets.md`, in
 * `.claude/skills/docs/pages.md`, and in the two layout files under `.claude/doc-layouts/`.
 *
 * Run from the repo root:
 *   `dotnet run .claude/tools/lint-docs.cs [--design] [<root>]`
 * <root> is the repository root, and defaults to the current directory. A finding names its file relative to
 * the root when the root was not given, and by its full path otherwise, so that inspect.cs, which passes the
 * root, gets the full paths its problem matcher expects.
 *
 * With `--design`, the tool checks nothing. It prints the design of docs/ as a tree, and exits 0. An entry of
 * the tree is a folder or a page, with its title, its type, and whether it is planned. The description and the
 * reader follow, when the front matter or the _folder.yml states them.
 *
 * The documentation set is README.md, CHANGELOG.md, every .md file under docs/, and the NuGet-README.md of each
 * project directory under src/. A member that does not exist is skipped, and named on standard error, so that a
 * repository without documentation is a clean run and not an error. The tool writes one
 * `path(line,col): error Code: message` per finding to standard output, in the shape the `inspect` task of
 * .vscode/tasks.json parses. It exits 1 when there is any finding, 0 when there is none, and 2 on a usage error.
 * The codes are:
 *   DocsFileName   a file or folder under docs/ whose name is not kebab-case;
 *   DocsTemplate   a page that departs from the template of its layout, which the sections below describe;
 *   DocsToc        a table of contents, or the local index of a chapter, that does not list the headings it
 *                  must, in text and order;
 *   DocsChapter    a chapter whose navigation line does not link the index, the chapter before, and the
 *                  chapter after;
 *   DocsIndex      a folder under docs/ that holds a page and no README.md, a page or the index of a subfolder
 *                  that the index of its directory does not link, or a table of contents in an index;
 *   DocsSite       in a repository with a documentation site: a content root other than docs/, no docs/index.md,
 *                  a docs/README.md, a subfolder with pages and no _folder.yml that holds a title, or a folder
 *                  that takes the path `preview`;
 *   DocsContract   a page with a type that lacks a key of the contract, an `x-type` outside the four types, or
 *                  an entry of `x-instructions` that names no file under .claude/doc-instructions/;
 *   DocsPlanned    a planned page that holds `x-questions`, or anything below its one sentence;
 *   DocsLink       an inline link whose relative target names no file, or no heading of that file;
 *   DocsFence      a fenced block with no language tag, or with a tag outside the list of the rules;
 *   DocsRegion     a generated-region marker without its pair;
 *   DocsChangelog  a relative file link in a released section of CHANGELOG.md, a link to the documentation site
 *                  or a nested list under "Unreleased changes", or a breaking change after a plain bullet in a
 *                  subsection of "Unreleased changes";
 *   DocsSentence   a prose line, outside a fenced block and a table, holding more than 25 words, or more than
 *                  one sentence; a code span counts as one word, and a link as the words of its text. The
 *                  released sections of CHANGELOG.md and the informal documents are not checked.
 *
 * The facts about the repository come from `ProjectFacts.cs`, which `Common.props` compiles in. They are the
 * URL of the documentation site, and the platform of the Git host.
 *
 * A page is a .md file under docs/. It holds its contract in a YAML front matter, as "Front matter" in
 * `.claude/skills/docs/pages.md` says. The tool reads the top-level keys of a front matter, and no nested
 * structure. In a repository with a documentation site, a _folder.yml supplies `x-type` and `x-reader` to the
 * pages under its folder that do not set them, and the nearest file wins. The lines of a front matter are not
 * prose in any file, and hold no heading.
 *
 * An informal document follows `.claude/output-styles/informal-tech.md`, as "Register" in
 * `.claude/rules/common/documentation.md` says. It is a README.md or NuGet-README.md file, or a page of the
 * type `tutorial`, `guide`, or `concept`. The tool checks no sentence of an informal document, and requires no
 * summary paragraph of it.
 *
 * A planned page is a page whose first line below the title is the sentence `Coming soon.`, as "Planned pages"
 * in `.claude/skills/docs/pages.md` defines it. It needs `title`, `description`, `x-type`, and `x-reader`, and
 * follows no template.
 *
 * An HTML comment is addressed to whoever writes the page, and is not text of the page. The tool reads no
 * sentence and no link in one. A comment that sits on lines of its own is no line of a template
 * either, and neither is the blank line after it. A comment marker inside a code span or a fenced block opens
 * no comment. The marker of a generated region is read wherever it is.
 *
 * Only inline links, `[text](target)`, are checked. A reference-style link is not. A link inside a code span or
 * a fenced block is not a link. A relative target must match the case of the file name, so that a link that
 * resolves on Windows and not on Linux is a finding on both.
 *
 * The published documentation is outside the repository, as `.claude/doc-layouts/site.md` says. A link to it has a
 * scheme, so its target is not checked. A bullet under "Unreleased changes" in CHANGELOG.md links no page of the
 * documentation site, because a later build of the site may drop the page.
 *
 * The anchor a heading gets depends on the platform of the Git host, as "Git hosts" in
 * `.claude/rules/common/documentation.md` says, and so does the check of every anchor and of every table of
 * contents.
 *
 * A repository has a documentation site when the root holds `docgen.json`, as "Layout files" in
 * `.claude/rules/common/documentation.md` says. The layout decides the template of a page.
 *
 * Without a site, `.claude/doc-layouts/no-site.md` holds the templates, and the Git host renders the pages:
 *   - a page whose file name starts with two digits and a hyphen is a chapter, and follows the chapter
 *     template: the title, the navigation line, the local index, the introductory paragraph, and a ruler
 *     before each level 2 heading;
 *   - every other page follows the page template: the title, the summary paragraph and the alerts after it,
 *     the table of contents block, and a ruler before each level 2 heading;
 *   - a page of either kind has no heading below level 4, and no "Overview" section.
 *
 * With a site, `.claude/doc-layouts/site.md` holds the rules, and the site renders the pages:
 *   - DocsIndex is not checked, because the site has no index, and DocsToc is not, because a page has no table
 *     of contents;
 *   - DocsTemplate is a page without a title, a page in the default register without a summary paragraph, a
 *     hand-written table of contents, a heading below level 4, or an "Overview" section;
 *   - the anchor of a heading of a page follows GitHub's rules on every Git host, because the generator computes it.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BodyLine = (int Index, string Text);
using YamlEntry = (int Line, string Scalar, System.Collections.Generic.List<(int Line, string Text)> Items);

const string Usage = "Usage: dotnet run .claude/tools/lint-docs.cs [--design] [<root>]";
const string DesignOption = "--design";
const string ReadmeFileName = "README.md";
const string NuGetReadmeFileName = "NuGet-README.md";
const string IndexFileName = ReadmeFileName;
const string IndexPath = "docs/" + IndexFileName;
const string HomePagePath = "docs/index.md";
const string DocgenConfigPath = "docgen.json";
const string SiteContentRoot = "docs";
const string FolderFileName = "_folder.yml";
const string PreviewFolderName = "preview";
const string InstructionsDirectory = ".claude/doc-instructions";
const string ReadmePath = ReadmeFileName;
const string ChangelogPath = "CHANGELOG.md";
const string DisableMarker = "<!-- markdownlint-disable MD036 -->";
const string TocTitle = "**Table of contents**";
const string EnableMarker = "<!-- markdownlint-enable MD036 -->";
const string Ruler = "---";
const string PlannedSentence = "Coming soon.";
const string UnreleasedHeading = "Unreleased changes";
const string BreakingChangePrefix = "- **BREAKING CHANGE**:";
const int MaxSentenceWords = 25;

// The language tags `.claude/rules/common/documentation.md` admits on a fenced block.
string[] fenceTags = ["csharp", "json", "jsonc", "markdown", "powershell", "shell", "text", "xml", "yaml"];

// The types of a page, as "Page types" in `.claude/skills/docs/pages.md` lists them, and the ones that make a
// page an informal document.
string[] pageTypes = ["tutorial", "guide", "concept", "reference"];
string[] informalTypes = ["tutorial", "guide", "concept"];

var design = args.Contains(DesignOption, StringComparer.Ordinal);
string[] positional = [.. args.Where(arg => !string.Equals(arg, DesignOption, StringComparison.Ordinal))];
if (positional.Length > 1 || positional.Any(arg => arg is ['-', ..]))
{
    Console.Error.WriteLine(Usage);
    return 2;
}

string[] gitHosts = ["GitHub", "GitLab", "Forgejo"];
if (!gitHosts.Contains(ProjectFacts.GitHost, StringComparer.Ordinal))
{
    Console.Error.WriteLine($"ProjectFacts.GitHost is \"{ProjectFacts.GitHost}\", and the platforms are GitHub, GitLab, and Forgejo.");
    return 2;
}

var rootGiven = positional.Length == 1;
var root = Path.GetFullPath(rootGiven ? positional[0] : Environment.CurrentDirectory);
if (!Directory.Exists(root))
{
    Console.Error.WriteLine($"{root} is not a directory.");
    Console.Error.WriteLine(Usage);
    return 2;
}

var docsDirectory = Path.Combine(root, "docs");
var hasDocs = Directory.Exists(docsDirectory);
if (!hasDocs)
{
    Console.Error.WriteLine("info: no docs/ directory: skipping the pages and the index.");
}

// The repository has a documentation site when the root holds docgen.json. The site then renders the pages
// under docs/, and `.claude/doc-layouts/site.md` replaces the index and the templates.
string? siteContentRoot;
try
{
    siteContentRoot = ReadSiteContentRoot(Path.Combine(root, DocgenConfigPath));
}
catch (JsonException exception)
{
    Console.Error.WriteLine($"{DocgenConfigPath} is not valid JSON: {exception.Message}");
    return 2;
}

var hasSite = siteContentRoot is not null;

var kebabRegex = new Regex(@"^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant);
var chapterRegex = new Regex(@"^\d{2}-", RegexOptions.CultureInvariant);
var fenceOpenRegex = new Regex(@"^\s*(?:`{3,}|~{3,})\s*(?<tag>\S*)", RegexOptions.CultureInvariant);
var fenceCloseRegex = new Regex(@"^\s*(?:`{3,}|~{3,})\s*$", RegexOptions.CultureInvariant);
var headingRegex = new Regex(@"^(?<hashes>#{1,6}) (?<text>.+?)\s*$", RegexOptions.CultureInvariant);
var codeSpanRegex = new Regex(@"`[^`]*`", RegexOptions.CultureInvariant);
var linkRegex = new Regex(@"!?\[[^\]]*\]\((?<target>[^)\s]+)(?:\s+""[^""]*"")?\)", RegexOptions.CultureInvariant);
var schemeRegex = new Regex(@"^[a-z][a-z0-9+.-]*:", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
var regionRegex = new Regex(@"<!-- (?<name>[A-Za-z0-9_-]+):(?<kind>START|END)\b[^>]*-->", RegexOptions.CultureInvariant);
var tocEntryRegex = new Regex(@"^(?<indent> *)- \[(?<text>.+)\]\(#(?<anchor>[^)]+)\)$", RegexOptions.CultureInvariant);
var linkTextRegex = new Regex(@"!?\[(?<text>[^\]]*)\]\([^)]*\)", RegexOptions.CultureInvariant);
var lineMarkerRegex = new Regex(@"^\s*(?:[-*+]|\d+\.)\s+|^\s*>\s*(?:\[!\w+\]\s*)?", RegexOptions.CultureInvariant);
var sentenceBreakRegex = new Regex(@"[.!?]\s+(?=[A-Z0-9(])", RegexOptions.CultureInvariant);
var nestedListRegex = new Regex(@"^\s+(?:[-*+]|\d+\.)\s", RegexOptions.CultureInvariant);

var findings = new List<(string File, int Line, int Column, string Code, string Message)>();

// Every file is parsed once. A file linked from the set but outside it is parsed on demand, for its headings.
// `visibleByFile` holds the lines with every HTML comment replaced by spaces, and `commentOnlyByFile` marks the
// lines that hold a comment and nothing else.
var linesByFile = new Dictionary<string, string[]>(StringComparer.Ordinal);
var visibleByFile = new Dictionary<string, string[]>(StringComparer.Ordinal);
var commentOnlyByFile = new Dictionary<string, bool[]>(StringComparer.Ordinal);
var inFenceByFile = new Dictionary<string, bool[]>(StringComparer.Ordinal);
var headingsByFile = new Dictionary<string, List<(int Line, int Level, string Text, string Slug)>>(StringComparer.Ordinal);
var linkTargetsByFile = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
var frontMatterLengthByFile = new Dictionary<string, int>(StringComparer.Ordinal);
var frontMatterByFile = new Dictionary<string, Dictionary<string, YamlEntry>>(StringComparer.Ordinal);
var folderYamlByDirectory = new Dictionary<string, Dictionary<string, YamlEntry>>(StringComparer.Ordinal);

if (siteContentRoot is not null)
{
    if (!string.Equals(siteContentRoot, SiteContentRoot, StringComparison.Ordinal))
    {
        var shownRoot = siteContentRoot.Length > 0 ? $"\"{siteContentRoot}\"" : "not set";
        var message = $"content.root is {shownRoot}, and the content root of a documentation site is {SiteContentRoot}";
        Report(DocgenConfigPath, 1, 1, "DocsSite", message);
    }

    if (!File.Exists(Path.Combine(root, HomePagePath)))
    {
        Report(DocgenConfigPath, 1, 1, "DocsSite", $"the site has no home page: {HomePagePath} does not exist");
    }

    if (File.Exists(Path.Combine(root, IndexPath)))
    {
        Report(IndexPath, 1, 1, "DocsSite", $"README.md is a page of the site here, and the home page is {HomePagePath}");
    }
}

// The documentation set, as relative paths with forward slashes. It holds no page when there is no docs/
// directory.
var pages = new List<string>();
if (hasDocs)
{
    pages.AddRange(Directory.EnumerateFiles(docsDirectory, "*.md", SearchOption.AllDirectories)
        .Select(path => ToRelative(root, path))
        .Order(StringComparer.Ordinal));
}

// README.md and CHANGELOG.md are members of the set by name, so an absent one is named on standard error. A
// project directory holds a NuGet-README.md only when the project is packaged, so an absent one is not news.
string[] namedFiles = [ReadmePath, ChangelogPath];
var files = new List<string>();
foreach (var named in namedFiles)
{
    if (File.Exists(Path.Combine(root, named)))
    {
        files.Add(named);
    }
    else
    {
        Console.Error.WriteLine($"info: no {named}: skipping the file.");
    }
}

files.AddRange(pages);
var srcDirectory = Path.Combine(root, "src");
if (Directory.Exists(srcDirectory))
{
    files.AddRange(Directory.EnumerateDirectories(srcDirectory)
        .Select(directory => Path.Combine(directory, NuGetReadmeFileName))
        .Where(File.Exists)
        .Select(path => ToRelative(root, path))
        .Order(StringComparer.Ordinal));
}

foreach (var file in files)
{
    _ = Load(file);
}

if (design)
{
    if (hasDocs)
    {
        Console.WriteLine("docs/");
        PrintDesign("docs", 1);
    }

    return 0;
}

// File and folder names under docs/. The sequence is empty when there is no docs/ directory.
IEnumerable<string> docsEntries = hasDocs
    ? Directory.EnumerateFileSystemEntries(docsDirectory, "*", SearchOption.AllDirectories)
    : [];
foreach (var entry in docsEntries)
{
    var relative = ToRelative(root, entry);
    var segments = relative.Split('/');
    var name = segments[^1];
    if (Directory.Exists(entry))
    {
        if (!kebabRegex.IsMatch(name))
        {
            Report(relative, 1, 1, "DocsFileName", $"folder name \"{name}\" is not kebab-case");
        }

        // The generator names a folder of pages in the sidebar by the title of its _folder.yml.
        var folderYaml = FolderYaml(relative);
        var holdsPages = Directory.EnumerateFiles(entry, "*.md").Any();
        if (hasSite && holdsPages && !HasValue(folderYaml, "title"))
        {
            Report(relative, 1, 1, "DocsSite", $"folder \"{relative}\" holds pages, and no {FolderFileName} with a title");
        }

        // The preview part of the site is the `preview` folder of the stable part, so no folder of pages takes
        // that name, or that path in the site.
        var isPreviewFolder = string.Equals(name, PreviewFolderName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(FolderSlug(folderYaml, name), PreviewFolderName, StringComparison.OrdinalIgnoreCase);
        if (hasSite && isPreviewFolder)
        {
            Report(relative, 1, 1, "DocsSite", $"folder \"{relative}\" takes the path of the preview part of the site");
        }

        // A _folder.yml may hold keys of the contract, for the pages under its folder.
        var folderFile = $"{relative}/{FolderFileName}";
        CheckTypeValue(folderFile, folderYaml);
        CheckInstructions(folderFile, folderYaml);
        continue;
    }

    var isPage = name.EndsWith(".md", StringComparison.Ordinal) && !string.Equals(name, IndexFileName, StringComparison.Ordinal);
    if (isPage && !kebabRegex.IsMatch(Path.GetFileNameWithoutExtension(name)))
    {
        Report(relative, 1, 1, "DocsFileName", $"file name \"{name}\" is not kebab-case");
    }
}

foreach (var file in files)
{
    var lines = linesByFile[file];
    var visibleLines = visibleByFile[file];
    var inFence = inFenceByFile[file];
    var frontMatterLength = frontMatterLengthByFile[file];
    var isDocsPage = IsDocsPage(file);
    var isPlanned = isDocsPage && IsPlanned(file);
    var isChangelog = string.Equals(file, ChangelogPath, StringComparison.Ordinal);
    var checkSentences = !IsInformal(file);
    var openRegions = new Dictionary<string, int>(StringComparer.Ordinal);
    var releasedSection = string.Empty;
    var inUnreleased = false;
    var plainBulletSeen = false;
    var targets = new HashSet<string>(StringComparer.Ordinal);
    linkTargetsByFile[file] = targets;

    for (var i = 0; i < lines.Length; i++)
    {
        var line = lines[i];
        var visible = visibleLines[i];
        var lineNumber = i + 1;

        // A line of the front matter is YAML, and no other check reads it.
        if (i < frontMatterLength)
        {
            continue;
        }

        if (inFence[i])
        {
            // The opening fence carries the tag. Every other line of the block is code.
            var isOpener = i == 0 || !inFence[i - 1];
            if (isOpener)
            {
                CheckFenceTag(file, lineNumber, line);
            }

            continue;
        }

        if (isChangelog)
        {
            var heading = headingRegex.Match(line);
            if (heading.Success && heading.Groups["hashes"].Value.Length == 2)
            {
                // A released section is headed by a link to the release, and the version is its text.
                var text = heading.Groups["text"].Value;
                var versionLink = Regex.Match(text, @"^\[(?<version>[^\]]+)\]", RegexOptions.CultureInvariant);
                var shownSection = versionLink.Success ? versionLink.Groups["version"].Value : text;
                inUnreleased = string.Equals(text, UnreleasedHeading, StringComparison.Ordinal);
                releasedSection = inUnreleased ? string.Empty : shownSection;
            }

            // A bullet under "Unreleased changes" is one sentence, so it holds no nested list, and the breaking
            // changes of a subsection come before its other bullets. A heading starts a subsection.
            if (heading.Success)
            {
                plainBulletSeen = false;
            }
            else if (inUnreleased && nestedListRegex.IsMatch(line))
            {
                Report(file, lineNumber, 1, "DocsChangelog", "a bullet under \"Unreleased changes\" holds a nested list");
            }
            else if (inUnreleased && line.StartsWith("- ", StringComparison.Ordinal))
            {
                var isBreaking = line.StartsWith(BreakingChangePrefix, StringComparison.Ordinal);
                if (isBreaking && plainBulletSeen)
                {
                    Report(file, lineNumber, 1, "DocsChangelog", "a breaking change follows a plain bullet in its subsection");
                }

                plainBulletSeen |= !isBreaking;
            }
        }

        // The released sections of the changelog hold lines over the limit, and are never edited.
        var isReleased = isChangelog && releasedSection.Length > 0;
        if (checkSentences && !isReleased)
        {
            CheckSentence(file, lineNumber, visible);
        }

        foreach (Match match in regionRegex.Matches(line))
        {
            var regionName = match.Groups["name"].Value;
            var isStart = string.Equals(match.Groups["kind"].Value, "START", StringComparison.Ordinal);
            if (isStart && !openRegions.TryAdd(regionName, lineNumber))
            {
                Report(file, lineNumber, match.Index + 1, "DocsRegion", $"region \"{regionName}\" starts twice");
            }
            else if (!isStart && !openRegions.Remove(regionName))
            {
                Report(file, lineNumber, match.Index + 1, "DocsRegion", $"region \"{regionName}\" ends without starting");
            }
        }

        var prose = codeSpanRegex.Replace(visible, match => new string(' ', match.Length));
        foreach (Match match in linkRegex.Matches(prose))
        {
            var target = match.Groups["target"].Value;
            var column = match.Index + 1;
            if (releasedSection.Length > 0 && target is not ['#', ..] && !schemeRegex.IsMatch(target))
            {
                var message = $"released section \"{releasedSection}\" links \"{target}\" by relative path";
                Report(file, lineNumber, column, "DocsChangelog", message);
            }

            if (inUnreleased && IsSiteLink(target))
            {
                var message = $"a bullet under \"Unreleased changes\" links \"{target}\", in the documentation site";
                Report(file, lineNumber, column, "DocsChangelog", message);
            }

            CheckLink(file, lineNumber, column, target, targets);
        }
    }

    foreach (var (regionName, startLine) in openRegions)
    {
        Report(file, startLine, 1, "DocsRegion", $"region \"{regionName}\" does not end");
    }

    if (isDocsPage)
    {
        CheckContract(file, isPlanned);
    }

    // A planned page follows no template. With a site, every file under docs/ is a page of the site. Without
    // one, an index follows no template, and the name of a page says which template it follows.
    if (isPlanned)
    {
        CheckPlanned(file);
    }
    else if (IsSitePage(file))
    {
        CheckSitePage(file);
    }
    else if (IsChapter(file))
    {
        CheckChapter(file);
    }
    else if (isDocsPage)
    {
        CheckTemplate(file);
    }
}

// A README.md under docs/ is the index of its directory. Every directory that holds a page, at any depth, has
// one. An index links every page of its directory and the index of every subfolder, and has no table of
// contents because it is one. A documentation site has no index.
var pageDirectories = pages
    .Where(page => !hasSite && !IsIndex(page))
    .SelectMany(AncestorDirectories)
    .Distinct(StringComparer.Ordinal)
    .Order(StringComparer.Ordinal)
    .ToList();
foreach (var directory in pageDirectories)
{
    var index = $"{directory}/{IndexFileName}";
    if (!linkTargetsByFile.TryGetValue(index, out var indexTargets))
    {
        Report(directory, 1, 1, "DocsIndex", $"folder \"{directory}\" holds a page, and no {IndexFileName}");
        continue;
    }

    var tocLine = Array.IndexOf(linesByFile[index], TocTitle);
    if (tocLine >= 0)
    {
        Report(index, tocLine + 1, 1, "DocsIndex", "the index has a table of contents, and it is one");
    }

    var ownPages = pages.Where(page => !IsIndex(page) && string.Equals(DirectoryOf(page), directory, StringComparison.Ordinal));
    var subfolderIndexes = pageDirectories
        .Where(subfolder => string.Equals(DirectoryOf(subfolder), directory, StringComparison.Ordinal))
        .Select(subfolder => $"{subfolder}/{IndexFileName}")
        .Where(linkTargetsByFile.ContainsKey);
    foreach (var expected in ownPages.Concat(subfolderIndexes))
    {
        if (!indexTargets.Contains(expected))
        {
            Report(index, 1, 1, "DocsIndex", $"the index does not link \"{expected}\"");
        }
    }
}

var orderedFindings = findings.OrderBy(f => f.File, StringComparer.Ordinal).ThenBy(f => f.Line).ThenBy(f => f.Column);
foreach (var (file, line, column, code, message) in orderedFindings)
{
    var shownPath = rootGiven ? Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar)) : file;
    Console.WriteLine($"{shownPath}({line},{column}): error {code}: {message}");
}

Console.Error.WriteLine($"=== lint-docs: {findings.Count} finding(s) ===");
return findings.Count > 0 ? 1 : 0;

void Report(string file, int line, int column, string code, string message)
{
    findings.Add((file, line, column, code, message));
}

// Reads a file, marks the lines inside fenced blocks and the HTML comments, parses the front matter, and lists
// the headings with their anchors on the Git host. Returns false when the file does not exist.
bool Load(string file)
{
    if (linesByFile.ContainsKey(file))
    {
        return true;
    }

    var fullPath = Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar));
    if (!File.Exists(fullPath))
    {
        return false;
    }

    var lines = File.ReadAllLines(fullPath);
    var visible = (string[])lines.Clone();
    var commentOnly = new bool[lines.Length];
    var inFence = new bool[lines.Length];
    var headings = new List<(int Line, int Level, string Text, string Slug)>();
    var slugCounts = new Dictionary<string, int>(StringComparer.Ordinal);
    var open = false;
    var inComment = false;

    var isSitePage = IsSitePage(file);
    var frontMatterLength = FrontMatterLength(lines);
    for (var i = frontMatterLength; i < lines.Length; i++)
    {
        if (open)
        {
            inFence[i] = true;
            if (fenceCloseRegex.IsMatch(lines[i]))
            {
                open = false;
            }

            continue;
        }

        if (!inComment && fenceOpenRegex.IsMatch(lines[i]))
        {
            inFence[i] = true;
            open = true;
            continue;
        }

        var startsInComment = inComment;
        visible[i] = StripComments(lines[i], ref inComment);
        var holdsComment = startsInComment || !string.Equals(visible[i], lines[i], StringComparison.Ordinal);
        commentOnly[i] = holdsComment && string.IsNullOrWhiteSpace(visible[i]);

        var match = headingRegex.Match(lines[i]);
        if (startsInComment || !match.Success)
        {
            continue;
        }

        var text = match.Groups["text"].Value;
        var slug = Slug(text, isSitePage);
        if (slugCounts.TryGetValue(slug, out var count))
        {
            slugCounts[slug] = count + 1;
            slug = $"{slug}-{count}";
        }
        else
        {
            slugCounts[slug] = 1;
        }

        headings.Add((i + 1, match.Groups["hashes"].Value.Length, text, slug));
    }

    linesByFile[file] = lines;
    visibleByFile[file] = visible;
    commentOnlyByFile[file] = commentOnly;
    inFenceByFile[file] = inFence;
    headingsByFile[file] = headings;
    frontMatterLengthByFile[file] = frontMatterLength;
    frontMatterByFile[file] = ReadYaml(lines, 1, frontMatterLength - 1);
    return true;
}

// Replaces the HTML comments of a line with spaces, so that every other character keeps its column. `inComment`
// says whether the line starts inside a comment, and on return whether the next line does. A comment marker
// inside a code span opens no comment.
string StripComments(string line, ref bool inComment)
{
    const string OpenMarker = "<!--";
    const string CloseMarker = "-->";
    var searchable = codeSpanRegex.Replace(line, match => new string(' ', match.Length));
    var builder = new StringBuilder(line.Length);
    var position = 0;
    while (position < line.Length)
    {
        if (inComment)
        {
            var close = line.IndexOf(CloseMarker, position, StringComparison.Ordinal);
            var end = close < 0 ? line.Length : close + CloseMarker.Length;
            _ = builder.Append(' ', end - position);
            inComment = close < 0;
            position = end;
        }
        else
        {
            var open = searchable.IndexOf(OpenMarker, position, StringComparison.Ordinal);
            var end = open < 0 ? line.Length : open;
            _ = builder.Append(line, position, end - position);
            inComment = open >= 0;
            position = end;
        }
    }

    return builder.ToString();
}

// Whether the documentation site renders a file: every file under docs/, in a repository that has the site.
bool IsSitePage(string file)
{
    return hasSite && file.StartsWith("docs/", StringComparison.Ordinal);
}

// Whether a file is a page: a file under docs/ that is not an index. With a site, no file is an index.
bool IsDocsPage(string file)
{
    return file.StartsWith("docs/", StringComparison.Ordinal) && (hasSite || !IsIndex(file));
}

// Whether a page is a chapter of a multi-page document. Without a site, the name of a chapter starts with two
// digits and a hyphen, and no other page has such a name. With a site, a chapter follows the rules of a page.
bool IsChapter(string file)
{
    return !hasSite && IsDocsPage(file) && chapterRegex.IsMatch(FileNameOf(file));
}

// Whether a page is a planned page: the first line below its title is the one sentence of a planned page.
bool IsPlanned(string file)
{
    var view = BodyView(file);
    var index = SkipBlank(view, 0);
    if (StartsWithAt(view, index, "# "))
    {
        index = SkipBlank(view, index + 1);
    }

    return index < view.Count && string.Equals(view[index].Text, PlannedSentence, StringComparison.Ordinal);
}

// Whether a file of the documentation set is an informal document, as "Register" in
// `.claude/rules/common/documentation.md` says: by its name, or by its type.
bool IsInformal(string file)
{
    var hasInformalName = FileNameOf(file) is ReadmeFileName or NuGetReadmeFileName;
    return hasInformalName || informalTypes.Contains(PageType(file), StringComparer.Ordinal);
}

// The type of a page, or an empty string when the file is no page, or a page without a type.
string PageType(string file)
{
    return IsDocsPage(file) ? ContractEntry(file, "x-type")?.Scalar ?? string.Empty : string.Empty;
}

// The entry of a key that a folder may supply to a page: the one of the front matter of the page, or else the
// one of the nearest _folder.yml above the page that sets the key. Null when neither sets it.
YamlEntry? ContractEntry(string file, string key)
{
    IEnumerable<Dictionary<string, YamlEntry>> sources = [frontMatterByFile[file], .. FolderDirectories(file).Select(FolderYaml)];
    foreach (var source in sources)
    {
        if (HasValue(source, key))
        {
            return source[key];
        }
    }

    return null;
}

// The keys of the _folder.yml of a directory under docs/. Empty when the directory has no such file, and in a
// repository without a site, where the file means nothing.
Dictionary<string, YamlEntry> FolderYaml(string directory)
{
    if (folderYamlByDirectory.TryGetValue(directory, out var cached))
    {
        return cached;
    }

    var path = Path.Combine(root, directory.Replace('/', Path.DirectorySeparatorChar), FolderFileName);
    string[] lines = hasSite && File.Exists(path) ? File.ReadAllLines(path) : [];
    var yaml = ReadYaml(lines, 0, lines.Length);
    folderYamlByDirectory[directory] = yaml;
    return yaml;
}

// The lines of a file below its front matter, as a template sees them: without the HTML comments that sit on
// lines of their own, and without the blank line after each. The two markdownlint directives of a table of
// contents stay, because the page template holds them.
List<BodyLine> BodyView(string file)
{
    var lines = linesByFile[file];
    var commentOnly = commentOnlyByFile[file];
    var view = new List<BodyLine>();
    var afterComment = false;
    for (var i = frontMatterLengthByFile[file]; i < lines.Length; i++)
    {
        var isTemplateMarker = lines[i] is DisableMarker or EnableMarker;
        if (commentOnly[i] && !isTemplateMarker)
        {
            afterComment = true;
            continue;
        }

        var isBlankAfterComment = afterComment && lines[i].Length == 0;
        afterComment = false;
        if (!isBlankAfterComment)
        {
            view.Add((i, lines[i]));
        }
    }

    return view;
}

// The line number of an entry of a view, or the line after the last one when the view ends before the entry.
int LineAt(string file, List<BodyLine> view, int index)
{
    return index < view.Count ? view[index].Index + 1 : linesByFile[file].Length + 1;
}

void CheckFenceTag(string file, int lineNumber, string line)
{
    var tag = fenceOpenRegex.Match(line).Groups["tag"].Value;
    if (tag.Length == 0)
    {
        Report(file, lineNumber, 1, "DocsFence", "the fenced block has no language tag");
    }
    else if (!fenceTags.Contains(tag, StringComparer.Ordinal))
    {
        Report(file, lineNumber, 1, "DocsFence", $"the language tag \"{tag}\" is not one of {string.Join(", ", fenceTags)}");
    }
}

// A prose line holds one sentence of at most MaxSentenceWords words. A blank line, a heading, a table row, and a
// line of HTML are not prose. A code span counts as one word, and a link as the words of its text. The list
// marker, the blockquote marker, and the alert marker of a line are not words. The caller passes the line
// without its HTML comments.
void CheckSentence(string file, int lineNumber, string line)
{
    var trimmed = line.Trim();
    var isProse = trimmed is [not ('#' or '|' or '<'), ..];
    if (!isProse)
    {
        return;
    }

    var prose = codeSpanRegex.Replace(line, "CODE");
    prose = linkTextRegex.Replace(prose, "${text}");
    prose = lineMarkerRegex.Replace(prose, string.Empty);
    var words = prose.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
    if (words > MaxSentenceWords)
    {
        Report(file, lineNumber, 1, "DocsSentence", $"the line holds {words} words, and a sentence holds at most {MaxSentenceWords}");
    }

    if (sentenceBreakRegex.IsMatch(prose))
    {
        Report(file, lineNumber, 1, "DocsSentence", "the line holds more than one sentence");
    }
}

void CheckLink(string file, int lineNumber, int column, string target, HashSet<string> targets)
{
    if (target is ['#', ..])
    {
        CheckAnchor(file, lineNumber, column, file, target[1..]);
        return;
    }

    if (schemeRegex.IsMatch(target))
    {
        return;
    }

    if (target.Contains('\\', StringComparison.Ordinal))
    {
        Report(file, lineNumber, column, "DocsLink", $"the link target \"{target}\" holds a backslash");
        return;
    }

    var hashIndex = target.IndexOf('#', StringComparison.Ordinal);
    var pathPart = hashIndex < 0 ? target : target[..hashIndex];
    var anchor = hashIndex < 0 ? null : target[(hashIndex + 1)..];
    var fileDirectory = Path.GetDirectoryName(Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar))) ?? root;
    var fullTarget = Path.GetFullPath(Path.Combine(fileDirectory, pathPart));
    var relativeTarget = ToRelative(root, fullTarget);
    if (relativeTarget.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relativeTarget))
    {
        Report(file, lineNumber, column, "DocsLink", $"the link target \"{target}\" points outside the repository");
        return;
    }

    if (!ExistsWithExactCase(relativeTarget))
    {
        Report(file, lineNumber, column, "DocsLink", $"the link target \"{target}\" names no file");
        return;
    }

    _ = targets.Add(relativeTarget);
    var isMarkdown = relativeTarget.EndsWith(".md", StringComparison.OrdinalIgnoreCase);
    if (anchor is not null && isMarkdown)
    {
        CheckAnchor(file, lineNumber, column, relativeTarget, anchor);
    }
}

void CheckAnchor(string file, int lineNumber, int column, string targetFile, string anchor)
{
    if (!Load(targetFile))
    {
        return;
    }

    var exists = headingsByFile[targetFile].Any(heading => string.Equals(heading.Slug, anchor, StringComparison.Ordinal));
    if (!exists)
    {
        Report(file, lineNumber, column, "DocsLink", $"the anchor \"#{anchor}\" names no heading of {targetFile}");
    }
}

// Walks the path one segment at a time, comparing names with the directory listing, so that a target whose
// case differs from the file's is a finding on a case-insensitive file system too.
bool ExistsWithExactCase(string relativePath)
{
    var current = root;
    foreach (var segment in relativePath.Split('/'))
    {
        if (!Directory.Exists(current))
        {
            return false;
        }

        var names = Directory.EnumerateFileSystemEntries(current).Select(Path.GetFileName);
        if (!names.Contains(segment, StringComparer.Ordinal))
        {
            return false;
        }

        current = Path.Combine(current, segment);
    }

    return true;
}

// The contract of a page, as "Front matter" in `.claude/skills/docs/pages.md` states it. A page with a type has
// every key of the contract, and a planned page every key but `x-questions`. A _folder.yml may supply `x-type`
// and `x-reader`. A page without a type has no contract.
void CheckContract(string file, bool isPlanned)
{
    var yaml = frontMatterByFile[file];
    CheckTypeValue(file, yaml);
    CheckInstructions(file, yaml);
    var type = PageType(file);
    if (!isPlanned && type.Length == 0)
    {
        return;
    }

    var subject = isPlanned ? "a planned page" : $"a page of the type \"{type}\"";
    string[] ownKeys = isPlanned ? ["title", "description"] : ["title", "description", "x-questions"];
    string[] suppliedKeys = isPlanned ? ["x-type", "x-reader"] : ["x-reader"];
    var missingKeys = ownKeys
        .Where(key => !HasValue(yaml, key))
        .Concat(suppliedKeys.Where(key => ContractEntry(file, key) is null));
    foreach (var key in missingKeys)
    {
        Report(file, 1, 1, "DocsContract", $"{subject} has no `{key}`");
    }
}

// `x-type` names one of the four types, in the front matter of a page and in a _folder.yml.
void CheckTypeValue(string file, Dictionary<string, YamlEntry> yaml)
{
    if (!HasValue(yaml, "x-type"))
    {
        return;
    }

    var (line, type, _) = yaml["x-type"];
    if (!pageTypes.Contains(type, StringComparer.Ordinal))
    {
        Report(file, line, 1, "DocsContract", $"`x-type` is \"{type}\", and the types are {string.Join(", ", pageTypes)}");
    }
}

// Each entry of `x-instructions` is the path of a file, relative to the directory of the instruction files.
void CheckInstructions(string file, Dictionary<string, YamlEntry> yaml)
{
    if (!yaml.TryGetValue("x-instructions", out var entry))
    {
        return;
    }

    IEnumerable<(int Line, string Text)> paths = entry.Scalar.Length > 0 ? [(entry.Line, entry.Scalar)] : entry.Items;
    foreach (var (line, path) in paths)
    {
        var instructionFile = $"{InstructionsDirectory}/{path}";
        var isFile = ExistsWithExactCase(instructionFile) && File.Exists(Path.Combine(root, instructionFile));
        if (!isFile)
        {
            Report(file, line, 1, "DocsContract", $"`x-instructions` names \"{path}\", and {instructionFile} is no file");
        }
    }
}

// A planned page holds its front matter, its title, its one sentence, and HTML comments, as "Planned pages" in
// `.claude/skills/docs/pages.md` says. It has no `x-questions`. Without a site, its title is a level 1 heading.
void CheckPlanned(string file)
{
    var yaml = frontMatterByFile[file];
    if (yaml.TryGetValue("x-questions", out var questions))
    {
        Report(file, questions.Line, 1, "DocsPlanned", "a planned page has no `x-questions`: the session that writes it proposes them");
    }

    var view = BodyView(file);
    var index = SkipBlank(view, 0);
    var hasHeading = StartsWithAt(view, index, "# ");
    if (!hasSite && !hasHeading)
    {
        Report(file, LineAt(file, view, index), 1, "DocsTemplate", "the first line is not the title, a level 1 heading");
    }

    // The sentence is at the first line that is not blank, below the title when the page has one as a heading.
    var sentence = hasHeading ? SkipBlank(view, index + 1) : index;
    var extra = SkipBlank(view, sentence + 1);
    if (extra < view.Count)
    {
        const string Message = $"a planned page holds nothing below \"{PlannedSentence}\", except HTML comments";
        Report(file, LineAt(file, view, extra), 1, "DocsPlanned", Message);
    }
}

// A page of the documentation site has a title and no table of contents. The title is `title` in the front
// matter, or a level 1 heading on the first line after it. A page in the default register has a summary paragraph
// below the title.
void CheckSitePage(string file)
{
    var lines = linesByFile[file];
    var view = BodyView(file);
    CheckHeadings(file, view, checkRulers: false);

    var tocLine = Array.IndexOf(lines, TocTitle);
    if (tocLine >= 0)
    {
        Report(file, tocLine + 1, 1, "DocsTemplate", "a hand-written table of contents: the site lists the headings of a page");
    }

    var index = SkipBlank(view, 0);
    if (!HasValue(frontMatterByFile[file], "title"))
    {
        if (!StartsWithAt(view, index, "# "))
        {
            const string Message = "the page has no title: neither `title` in a front matter, nor a level 1 heading on the first line";
            Report(file, LineAt(file, view, index), 1, "DocsTemplate", Message);
            return;
        }

        index = SkipBlank(view, index + 1);
    }

    if (!IsInformal(file) && !IsParagraphAt(view, index))
    {
        Report(file, LineAt(file, view, index), 1, "DocsTemplate", "no summary paragraph after the title");
    }
}

// The page template of `.claude/doc-layouts/no-site.md`: the title, the summary paragraph with the alerts after
// it, the table of contents between two rulers, then the sections.
void CheckTemplate(string file)
{
    const string Template = "page template";
    var view = BodyView(file);
    CheckHeadings(file, view, checkRulers: true);

    var title = SkipBlank(view, 0);
    if (!StartsWithAt(view, title, "# "))
    {
        Report(file, LineAt(file, view, title), 1, "DocsTemplate", "the first line is not the title, a level 1 heading");
        return;
    }

    if (!ExpectAll(file, view, title + 1, [string.Empty], Template))
    {
        return;
    }

    // An informal document may have no summary paragraph. The table of contents then follows the title.
    var summary = title + 2;
    var hasSummary = IsParagraphAt(view, summary);
    var isOmitted = IsInformal(file) && summary < view.Count && string.Equals(view[summary].Text, Ruler, StringComparison.Ordinal);
    if (!hasSummary && !isOmitted)
    {
        const string Message = "no summary paragraph between the title and the table of contents";
        Report(file, LineAt(file, view, summary), 1, "DocsTemplate", Message);
        return;
    }

    var tocStart = hasSummary ? ParagraphEnd(view, summary) + 1 : summary;
    string[] tocHeader = [Ruler, string.Empty, DisableMarker, TocTitle, EnableMarker, string.Empty];
    if (!ExpectAll(file, view, tocStart, tocHeader, Template))
    {
        return;
    }

    var listStart = tocStart + tocHeader.Length;
    var listEnd = BlockEnd(view, listStart);
    if (!ExpectAll(file, view, listEnd, [string.Empty, Ruler, string.Empty], Template))
    {
        return;
    }

    var firstSection = listEnd + 3;
    if (!StartsWithAt(view, firstSection, "## "))
    {
        const string Message = "the first level 2 heading does not follow the table of contents";
        Report(file, LineAt(file, view, firstSection), 1, "DocsTemplate", Message);
        return;
    }

    CheckToc(file, view, listStart, listEnd, deepestLevel: 6);
}

// The chapter template of `.claude/doc-layouts/no-site.md`: the title, the navigation line, the local index, and
// the introductory paragraph, each between two rulers, then the sections. A chapter in the informal register may
// have no introductory paragraph.
void CheckChapter(string file)
{
    const string Template = "chapter template";
    string[] separator = [string.Empty, Ruler, string.Empty];
    var view = BodyView(file);
    CheckHeadings(file, view, checkRulers: true);

    var title = SkipBlank(view, 0);
    if (!StartsWithAt(view, title, "# "))
    {
        Report(file, LineAt(file, view, title), 1, "DocsTemplate", "the first line is not the title, a level 1 heading");
        return;
    }

    if (!ExpectAll(file, view, title + 1, separator, Template))
    {
        return;
    }

    var navigation = title + 1 + separator.Length;
    CheckNavigation(file, view, navigation);
    if (!ExpectAll(file, view, navigation + 1, separator, Template))
    {
        return;
    }

    var listStart = navigation + 1 + separator.Length;
    var listEnd = BlockEnd(view, listStart);
    if (!ExpectAll(file, view, listEnd, separator, Template))
    {
        return;
    }

    var firstSection = listEnd + separator.Length;
    if (IsParagraphAt(view, firstSection))
    {
        var paragraphEnd = ParagraphEnd(view, firstSection);
        if (!ExpectAll(file, view, paragraphEnd, separator, Template))
        {
            return;
        }

        firstSection = paragraphEnd + separator.Length;
    }
    else if (!IsInformal(file))
    {
        const string Message = "no introductory paragraph between the local index and the first section";
        Report(file, LineAt(file, view, firstSection), 1, "DocsTemplate", Message);
        return;
    }

    if (!StartsWithAt(view, firstSection, "## "))
    {
        const string Message = "the first level 2 heading does not follow the local index and the introductory paragraph";
        Report(file, LineAt(file, view, firstSection), 1, "DocsTemplate", Message);
        return;
    }

    CheckToc(file, view, listStart, listEnd, deepestLevel: 3);
}

// The navigation line of a chapter links the index of its folder, the chapter before, and the chapter after, each
// by its title. The chapters of a document are the chapters of one folder, in the order of their names.
void CheckNavigation(string file, List<BodyLine> view, int index)
{
    var directory = DirectoryOf(file);
    var chapters = pages
        .Where(page => IsChapter(page) && string.Equals(DirectoryOf(page), directory, StringComparison.Ordinal))
        .ToList();
    var position = chapters.IndexOf(file);
    var previous = position > 0
        ? $"[:point_left: {TitleOf(chapters[position - 1])}]({FileNameOf(chapters[position - 1])})"
        : ":point_left: ~~(previous chapter)~~";
    var next = position < chapters.Count - 1
        ? $"[:point_right: {TitleOf(chapters[position + 1])}]({FileNameOf(chapters[position + 1])})"
        : ":point_right: ~~(next chapter)~~";
    var expected = $"| [:point_up: Index]({IndexFileName}) | {previous} | {next} |";
    var found = index < view.Count && string.Equals(view[index].Text, expected, StringComparison.Ordinal);
    if (!found)
    {
        Report(file, LineAt(file, view, index), 1, "DocsChapter", $"expected the navigation line \"{expected}\"");
    }
}

// The title of a page as a level 1 heading, or an empty string when the page has none.
string TitleOf(string file)
{
    return headingsByFile[file].Where(heading => heading.Level == 1).Select(heading => heading.Text).FirstOrDefault() ?? string.Empty;
}

// The rules on headings that hold for every page. A template of `.claude/doc-layouts/no-site.md` also has a
// ruler before each level 2 heading.
void CheckHeadings(string file, List<BodyLine> view, bool checkRulers)
{
    foreach (var (line, level, text, _) in headingsByFile[file])
    {
        if (level > 4)
        {
            Report(file, line, 1, "DocsTemplate", $"the heading \"{new string('#', level)} {text}\" is below level 4");
        }

        if (level == 2 && string.Equals(text, "Overview", StringComparison.Ordinal))
        {
            const string Message = "an \"Overview\" section: put its content in the summary paragraph, or under a heading that names it";
            Report(file, line, 1, "DocsTemplate", Message);
        }

        if (checkRulers && level == 2)
        {
            CheckRuler(file, view, line, text);
        }
    }
}

// Checks a run of lines of a view against the lines a template holds there. Reports the first line that differs,
// and returns false.
bool ExpectAll(string file, List<BodyLine> view, int start, string[] expected, string template)
{
    for (var k = 0; k < expected.Length; k++)
    {
        var index = start + k;
        var found = index < view.Count && string.Equals(view[index].Text, expected[k], StringComparison.Ordinal);
        if (!found)
        {
            var shown = expected[k].Length == 0 ? "a blank line" : $"\"{expected[k]}\"";
            Report(file, LineAt(file, view, index), 1, "DocsTemplate", $"expected {shown} here, per the {template}");
            return false;
        }
    }

    return true;
}

void CheckRuler(string file, List<BodyLine> view, int headingLine, string text)
{
    var index = view.FindIndex(line => line.Index == headingLine - 1);
    var hasBlank = index >= 1 && view[index - 1].Text.Length == 0;
    var hasRuler = index >= 2 && string.Equals(view[index - 2].Text, Ruler, StringComparison.Ordinal);
    if (!hasBlank || !hasRuler)
    {
        Report(file, headingLine, 1, "DocsTemplate", $"no ruler before \"## {text}\"");
        return;
    }

    var hasBlankAboveRuler = index >= 3 && view[index - 3].Text.Length == 0;
    if (!hasBlankAboveRuler)
    {
        Report(file, view[index - 2].Index + 1, 1, "DocsTemplate", $"no blank line before the ruler of \"## {text}\"");
    }
}

// A table of contents lists every heading from level 2 down to `deepestLevel`, in text and order. The list sits
// at the entries of the view from `listStart` to `listEnd`, the second excluded.
void CheckToc(string file, List<BodyLine> view, int listStart, int listEnd, int deepestLevel)
{
    var expected = headingsByFile[file].Where(heading => heading.Level >= 2 && heading.Level <= deepestLevel).ToList();
    var count = Math.Max(listEnd - listStart, expected.Count);
    for (var k = 0; k < count; k++)
    {
        var entryIndex = listStart + k;
        if (entryIndex >= listEnd)
        {
            var (_, level, text, _) = expected[k];
            var lastLine = LineAt(file, view, Math.Max(listEnd - 1, 0));
            Report(file, lastLine, 1, "DocsToc", $"the table of contents does not list \"{new string('#', level)} {text}\"");
            return;
        }

        var entry = view[entryIndex].Text;
        var entryLine = view[entryIndex].Index + 1;
        if (!tocEntryRegex.IsMatch(entry))
        {
            Report(file, entryLine, 1, "DocsToc", $"\"{entry}\" is not a table of contents entry");
            return;
        }

        if (k >= expected.Count)
        {
            Report(file, entryLine, 1, "DocsToc", $"\"{entry}\" lists no heading");
            return;
        }

        var (_, expectedLevel, expectedText, expectedSlug) = expected[k];
        var expectedEntry = $"{new string(' ', 2 * (expectedLevel - 2))}- [{expectedText}](#{expectedSlug})";
        if (!string.Equals(entry, expectedEntry, StringComparison.Ordinal))
        {
            Report(file, entryLine, 1, "DocsToc", $"expected \"{expectedEntry}\", found \"{entry}\"");
            return;
        }
    }
}

// Prints the folders and the pages of a directory under docs/, in the order of their names, and then the same for
// each folder. A folder without a page and without a _folder.yml holds no documentation, and is left out.
void PrintDesign(string directory, int depth)
{
    var fullPath = Path.Combine(root, directory.Replace('/', Path.DirectorySeparatorChar));
    var entries = Directory.EnumerateFileSystemEntries(fullPath)
        .Select(path => ToRelative(root, path))
        .Order(StringComparer.Ordinal);
    var indent = new string(' ', 2 * depth);
    foreach (var entry in entries)
    {
        var name = FileNameOf(entry);
        if (pages.Contains(entry, StringComparer.Ordinal))
        {
            var yaml = frontMatterByFile[entry];
            var frontMatterTitle = Scalar(yaml, "title");
            var title = frontMatterTitle.Length > 0 ? frontMatterTitle : TitleOf(entry);
            var type = PageType(entry);
            var kind = !IsDocsPage(entry) ? "index" : type.Length > 0 ? type : "no type";
            var planned = IsDocsPage(entry) && IsPlanned(entry) ? ", planned" : string.Empty;
            Console.WriteLine($"{indent}{name}: \"{title}\", {kind}{planned}");
            PrintDetail(indent, "description", ValueText(yaml.GetValueOrDefault("description")));
            PrintDetail(indent, "reader", ValueText(yaml.GetValueOrDefault("x-reader")));
            continue;
        }

        var holdsPages = pages.Any(page => page.StartsWith($"{entry}/", StringComparison.Ordinal));
        var folderYaml = FolderYaml(entry);
        var isFolder = Directory.Exists(Path.Combine(root, entry)) && (holdsPages || folderYaml.Count > 0);
        if (!isFolder)
        {
            continue;
        }

        // A planned folder holds a _folder.yml and no page, as `.claude/doc-layouts/site.md` says.
        var folderTitle = Scalar(folderYaml, "title");
        var shownTitle = folderTitle.Length > 0 ? $": \"{folderTitle}\"" : string.Empty;
        var plannedFolder = holdsPages ? string.Empty : ", planned";
        Console.WriteLine($"{indent}{name}/{shownTitle}{plannedFolder}");
        PrintDetail(indent, "description", ValueText(folderYaml.GetValueOrDefault("description")));
        PrintDetail(indent, "type", ValueText(folderYaml.GetValueOrDefault("x-type")));
        PrintDetail(indent, "reader", ValueText(folderYaml.GetValueOrDefault("x-reader")));
        PrintDesign(entry, depth + 1);
    }
}

// Reads the top-level keys of a YAML mapping from the lines `start` to `end`, the second excluded. The scalar of
// a key is the value on its line, without quotes. Its items are the lines below it, down to the next key: the
// entries of a list, or the lines of a block. The items of a flow list, `[a, b]`, are its entries.
static Dictionary<string, YamlEntry> ReadYaml(string[] lines, int start, int end)
{
    var map = new Dictionary<string, YamlEntry>(StringComparer.Ordinal);
    List<(int Line, string Text)>? items = null;
    for (var i = start; i < end; i++)
    {
        var lineNumber = i + 1;
        var key = Regex.Match(lines[i], @"^(?<key>[A-Za-z_][A-Za-z0-9_-]*)\s*:(?:\s+(?<value>.*))?$", RegexOptions.CultureInvariant);
        if (key.Success)
        {
            var value = key.Groups["value"].Value.Trim();
            var isBlock = value is ['|' or '>', ..];
            var isFlowList = value is ['[', .., ']'];
            items = [];
            if (isFlowList)
            {
                var entries = value[1..^1].Split(',').Select(entry => Unquote(entry.Trim())).Where(entry => entry.Length > 0);
                items.AddRange(entries.Select(entry => (lineNumber, entry)));
            }

            map[key.Groups["key"].Value] = (lineNumber, isBlock || isFlowList ? string.Empty : Unquote(value), items);
            continue;
        }

        var trimmed = lines[i].Trim();
        var isContent = items is not null && trimmed is [not '#', ..] && !string.Equals(trimmed, "-", StringComparison.Ordinal);
        if (isContent)
        {
            var text = trimmed.StartsWith("- ", StringComparison.Ordinal) ? trimmed[2..].Trim() : trimmed;
            items?.Add((lineNumber, Unquote(text)));
        }
    }

    return map;
}

// A YAML scalar without its quotes, or without the comment that follows it when it has no quotes.
static string Unquote(string value)
{
    if (value is ['"', .., '"'])
    {
        return value[1..^1].Replace("\\\"", "\"", StringComparison.Ordinal).Replace(@"\\", @"\", StringComparison.Ordinal);
    }

    if (value is ['\'', .., '\''])
    {
        return value[1..^1].Replace("''", "'", StringComparison.Ordinal);
    }

    var comment = value.IndexOf(" #", StringComparison.Ordinal);
    return comment < 0 ? value : value[..comment].TrimEnd();
}

// Whether a YAML mapping gives a key a value: a scalar, a list, or a block.
static bool HasValue(Dictionary<string, YamlEntry> yaml, string key)
{
    return yaml.TryGetValue(key, out var entry) && (entry.Scalar.Length > 0 || entry.Items.Count > 0);
}

// The scalar a YAML mapping gives a key, or an empty string when it gives none.
static string Scalar(Dictionary<string, YamlEntry> yaml, string key)
{
    return yaml.TryGetValue(key, out var entry) ? entry.Scalar : string.Empty;
}

// The value of a YAML entry on one line: its scalar, or its items joined by a space.
static string ValueText(YamlEntry? entry)
{
    if (entry is not { } found || found.Items is null)
    {
        return string.Empty;
    }

    return found.Scalar.Length > 0 ? found.Scalar : string.Join(' ', found.Items.Select(item => item.Text));
}

static void PrintDetail(string indent, string label, string value)
{
    if (value.Length > 0)
    {
        Console.WriteLine($"{indent}    {label}: {value}");
    }
}

// The content root that docgen.json states for the documentation site, without a leading "./" and a trailing
// slash. Null when the file does not exist, which means the repository has no site. An empty string when the
// file states no content root. The generator accepts comments and trailing commas in the file.
static string? ReadSiteContentRoot(string path)
{
    if (!File.Exists(path))
    {
        return null;
    }

    var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    using var document = JsonDocument.Parse(File.ReadAllText(path), options);
    var config = document.RootElement;
    var content = config.ValueKind == JsonValueKind.Object && config.TryGetProperty("content", out var contentProperty)
        ? contentProperty
        : default;
    var hasRoot = content.ValueKind == JsonValueKind.Object
        && content.TryGetProperty("root", out var rootProperty)
        && rootProperty.ValueKind == JsonValueKind.String;
    var contentRoot = hasRoot ? content.GetProperty("root").GetString() ?? string.Empty : string.Empty;
    contentRoot = contentRoot.Replace('\\', '/').TrimEnd('/');
    return contentRoot.StartsWith("./", StringComparison.Ordinal) ? contentRoot[2..] : contentRoot;
}

// The number of lines of the YAML front matter of a page, both "---" lines included, or 0 when the page has none.
static int FrontMatterLength(string[] lines)
{
    if (lines.Length == 0 || !string.Equals(lines[0], "---", StringComparison.Ordinal))
    {
        return 0;
    }

    var end = Array.IndexOf(lines, "---", 1);
    return end < 0 ? 0 : end + 1;
}

// The path segment the generator gives a folder of pages, in the case of its source: the `slug` of its
// _folder.yml, else its `title` slugified, else its name slugified without a number prefix. The generator
// lowercases the segment, so a caller compares it without case.
static string FolderSlug(Dictionary<string, YamlEntry> folderYaml, string folderName)
{
    var slug = Scalar(folderYaml, "slug");
    if (slug.Length > 0)
    {
        return slug;
    }

    var title = Scalar(folderYaml, "title");
    var source = title.Length > 0 ? title : Regex.Replace(folderName, @"^\d+-", string.Empty, RegexOptions.CultureInvariant);
    var slugified = Regex.Replace(source, "[^A-Za-z0-9]+", "-", RegexOptions.CultureInvariant);
    return slugified.Trim('-');
}

// The index of the first entry of a view, from `index` on, that is not a blank line.
static int SkipBlank(List<BodyLine> view, int index)
{
    while (index < view.Count && view[index].Text.Length == 0)
    {
        index++;
    }

    return index;
}

// The index of the first blank line of a view, from `index` on, or the length of the view when it has none.
static int BlockEnd(List<BodyLine> view, int index)
{
    while (index < view.Count && view[index].Text.Length > 0)
    {
        index++;
    }

    return index;
}

// The index of the blank line that ends a paragraph and the blockquotes after it, such as the alerts that apply
// to a whole page. Each blockquote follows a blank line.
static int ParagraphEnd(List<BodyLine> view, int index)
{
    var end = BlockEnd(view, index);
    while (end + 1 < view.Count && view[end + 1].Text is ['>', ..])
    {
        end = BlockEnd(view, end + 1);
    }

    return end;
}

static bool StartsWithAt(List<BodyLine> view, int index, string prefix)
{
    return index < view.Count && view[index].Text.StartsWith(prefix, StringComparison.Ordinal);
}

// Whether an entry of a view starts a paragraph: not a heading, a line of HTML, a blockquote, a table, or a ruler.
static bool IsParagraphAt(List<BodyLine> view, int index)
{
    return index < view.Count
        && view[index].Text is [not ('#' or '<' or '>' or '|'), ..]
        && !string.Equals(view[index].Text, Ruler, StringComparison.Ordinal);
}

// Whether a link target is the documentation site, or a page of it. A repository without a site states an empty
// URL, and no target is one. The host name of a URL has no case, so the comparison has none. The URL of the
// site ends with a slash, and a link to the site may leave the slash out.
static bool IsSiteLink(string target)
{
    var siteUrl = ProjectFacts.Documentation.SiteUrl;
    var isSite = string.Equals(target, siteUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
    return siteUrl.Length > 0 && (isSite || target.StartsWith(siteUrl, StringComparison.OrdinalIgnoreCase));
}

// Whether a file under docs/ is the index of its directory.
static bool IsIndex(string file)
{
    return file.StartsWith("docs/", StringComparison.Ordinal) && file.EndsWith("/" + IndexFileName, StringComparison.Ordinal);
}

// The directories that hold a file, from its own up to the first segment of its path, as relative paths.
static IEnumerable<string> AncestorDirectories(string file)
{
    for (var directory = DirectoryOf(file); directory.Length > 0; directory = DirectoryOf(directory))
    {
        yield return directory;
    }
}

// The folders above a page whose _folder.yml may supply a key of the contract, the nearest first: every
// directory that holds the page, below docs/.
static IEnumerable<string> FolderDirectories(string file)
{
    return AncestorDirectories(file).Where(directory => directory.Contains('/', StringComparison.Ordinal));
}

// The directory of a relative path with forward slashes, or an empty string when the path has one segment.
static string DirectoryOf(string path)
{
    var slash = path.LastIndexOf('/', StringComparison.Ordinal);
    return slash < 0 ? string.Empty : path[..slash];
}

// The last segment of a relative path with forward slashes.
static string FileNameOf(string path)
{
    return path[(path.LastIndexOf('/', StringComparison.Ordinal) + 1)..];
}

static string ToRelative(string root, string path)
{
    return Path.GetRelativePath(root, path).Replace('\\', '/');
}

// The anchor the Git host gives a heading, as "Git hosts" in `.claude/rules/common/documentation.md` describes.
// Every platform lowercases the text and turns a space into a hyphen. Markdown formatting is punctuation to every
// platform, so the backticks of a code span go, and the text of a link stays while its target goes. The platforms
// differ on the other punctuation, and the two functions below hold the two algorithms. The documentation site
// renders its own pages, and the generator gives a heading the anchor of GitHub's rules, whatever the Git host.
static string Slug(string headingText, bool isSitePage)
{
    var text = Regex.Replace(headingText, @"\[([^\]]*)\]\([^)]*\)", "$1", RegexOptions.CultureInvariant);
    var useForgejoRules = !isSitePage && string.Equals(ProjectFacts.GitHost, "Forgejo", StringComparison.Ordinal);
    return useForgejoRules ? ForgejoSlug(text) : GitHubSlug(text);
}

// GitHub and GitLab keep letters, digits, hyphens and underscores, and drop every other character. GitLab renders
// through comrak, whose anchorizer follows GitHub's rules.
static string GitHubSlug(string text)
{
    var builder = new StringBuilder();
    foreach (var ch in text)
    {
        var lower = char.ToLowerInvariant(ch);
        if (char.IsLetterOrDigit(lower) || lower == '_' || lower == '-')
        {
            _ = builder.Append(lower);
        }
        else if (lower == ' ')
        {
            _ = builder.Append('-');
        }
    }

    return builder.ToString();
}

// Forgejo keeps letters, digits and underscores. A run of any other characters between two kept characters becomes
// one hyphen, and such a run at either end is dropped. This is `CleanValue` of its `markup/common` package.
static string ForgejoSlug(string text)
{
    var builder = new StringBuilder();
    var needsHyphen = false;
    foreach (var ch in text)
    {
        var lower = char.ToLowerInvariant(ch);
        if (char.IsLetterOrDigit(lower) || lower == '_')
        {
            if (needsHyphen && builder.Length > 0)
            {
                _ = builder.Append('-');
            }

            _ = builder.Append(lower);
            needsHyphen = false;
        }
        else
        {
            needsHyphen = true;
        }
    }

    return builder.ToString();
}
