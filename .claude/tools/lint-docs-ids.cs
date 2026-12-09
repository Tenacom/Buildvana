// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

/*
 * Compares the ids that the code holds with the ids that a reference page lists, in both directions. An id is
 * the identifier of an item of one kind, such as a diagnostic. The tool holds no fact about the repository: its
 * arguments say what an id looks like, which page lists the ids, and where the code is. An instruction file of
 * the page holds the command, as "Instruction files" in `.claude/skills/docs/pages.md` says. The tool is no
 * phase of `inspect.cs`.
 *
 * Run from the repo root:
 *   `dotnet run .claude/tools/lint-docs-ids.cs <id-regex> <page> <source-directory>...`
 * <id-regex> is a .NET regular expression that matches one id, such as 'ABC\d{4}'. <page> is the path of the
 * reference page, which sits under a directory named docs. Each <source-directory> holds code that the tool
 * reads. A finding names its file relative to the current directory.
 *
 * The code holds an id where a quoted string starts with the id, and the closing quote or a colon follows it.
 * `"ABC1000"` and `"ABC1000: The file is missing."` both hold ABC1000. The rule is the whole test. The tool
 * knows the syntax of no language, so it applies the rule to a C# file and to an MSBuild file alike, and it
 * detects no comment. An id outside a quoted string holds nothing, which leaves out a comment that names the id
 * in plain words. A comment that quotes the id in the form above holds it, as code does.
 *
 * The tool reads every file under the source directories, except a file under a directory named bin or obj, and
 * a file with a NUL character among its first bytes, which is not text.
 *
 * The page lists an id in two places, which are the two shapes of a reference in `.claude/skills/docs/pages.md`:
 * where the id opens the first cell of a table row, and where the id is the text of a level 3 heading. The id
 * may be in a code span in both. A row or a heading inside a fenced block lists nothing.
 *
 * A table row lists a retired id when its cell in the Severity column holds `_(retired)_` alone. The tool finds
 * that column by the text of its header cell. A table without a Severity column, and a heading, list no retired
 * id. The code must not hold a retired id, and a Markdown file under the docs directory may name one.
 *
 * A heading may end with a range of numbers, as in `## Parser (1100-1199)`. The number of an id is its last
 * run of digits. The range of a listed id is the one of the nearest heading above it that has a range, among
 * the headings of the sections that hold the id. A listed id under no such heading is in no range, and gets no
 * range check.
 *
 * The tool writes one `path(line,col): error Code: message` per finding to standard output, as `lint-docs.cs`
 * does. It exits 1 when there is any finding, 0 when there is none, and 2 on a usage error. The regular
 * expression may match nothing in the code and nothing on the page. That run is a usage error too, because a
 * wrong expression would otherwise pass. The codes are:
 *   DocsIdUnlisted   an id that the code holds, and that the page does not list, at the first place in the code;
 *   DocsIdRetired    an id that the code holds, and that the page lists as retired, at the first place in the code;
 *   DocsIdUnknown    an id in a Markdown file under the docs directory of the page, that the code does not hold,
 *                    and that the page does not list as retired;
 *   DocsIdDuplicate  an id that the page lists a second time;
 *   DocsIdRange      an id that the page lists under a heading whose range does not hold the number of the id.
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

const string Usage = "Usage: dotnet run .claude/tools/lint-docs-ids.cs <id-regex> <page> <source-directory>...";
const string DocsDirectoryName = "docs";
const string NotInsideWordBefore = "(?<![A-Za-z0-9_])";
const string NotInsideWordAfter = "(?![A-Za-z0-9_])";
const string RetiredColumnName = "Severity";
const string RetiredMarker = "_(retired)_";
const int ListingHeadingLevel = 3;
const int MaxHeadingLevel = 6;

if (args.Length < 3)
{
    Console.Error.WriteLine(Usage);
    return 2;
}

// The expression of the user is one group, so that an alternation in it stays inside the id.
var idPattern = $"(?:{args[0]})";
Regex codeRegex;
try
{
    codeRegex = new Regex($"""(?<="){idPattern}(?=[":])""", RegexOptions.CultureInvariant);
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine($"\"{args[0]}\" is not a regular expression: {exception.Message}");
    Console.Error.WriteLine(Usage);
    return 2;
}

var docsRegex = new Regex($"{NotInsideWordBefore}{idPattern}{NotInsideWordAfter}", RegexOptions.CultureInvariant);
var rowRegex = new Regex($@"^\s*\|\s*`?(?<id>{idPattern}){NotInsideWordAfter}", RegexOptions.CultureInvariant);
var listingHeadingRegex = new Regex($"^`?(?<id>{idPattern})`?$", RegexOptions.CultureInvariant);
var headingRegex = new Regex(@"^(?<hashes>#{1,6}) (?<text>.+?)\s*$", RegexOptions.CultureInvariant);
var rangeRegex = new Regex(@"\((?<low>\d+)-(?<high>\d+)\)$", RegexOptions.CultureInvariant);
var numberRegex = new Regex(@"\d+", RegexOptions.CultureInvariant | RegexOptions.RightToLeft);
var fenceOpenRegex = new Regex(@"^\s*(?:`{3,}|~{3,})", RegexOptions.CultureInvariant);
var fenceCloseRegex = new Regex(@"^\s*(?:`{3,}|~{3,})\s*$", RegexOptions.CultureInvariant);
var delimiterRowRegex = new Regex(@"^\s*\|\s*:?-+:?\s*(?:\|\s*:?-+:?\s*)*\|?\s*$", RegexOptions.CultureInvariant);
var cellSeparatorRegex = new Regex(@"(?<!\\)\|", RegexOptions.CultureInvariant);

var pageFullPath = Path.GetFullPath(args[1]);
if (!File.Exists(pageFullPath))
{
    Console.Error.WriteLine($"{args[1]} is not a file.");
    Console.Error.WriteLine(Usage);
    return 2;
}

var docsDirectory = FindDocsDirectory(pageFullPath);
if (docsDirectory is null)
{
    Console.Error.WriteLine($"{args[1]} is under no directory named {DocsDirectoryName}.");
    Console.Error.WriteLine(Usage);
    return 2;
}

string[] sourceDirectories = [.. args[2..].Select(directory => Path.GetFullPath(directory))];
foreach (var directory in sourceDirectories)
{
    if (!Directory.Exists(directory))
    {
        Console.Error.WriteLine($"{directory} is not a directory.");
        Console.Error.WriteLine(Usage);
        return 2;
    }
}

var pagePath = ToRelative(pageFullPath);
var findings = new List<(string File, int Line, int Column, string Code, string Message)>();

// The ids that the code holds, each with the first place that holds it, in the order of the file names.
var codeIds = new Dictionary<string, (string File, int Line, int Column)>(StringComparer.Ordinal);
foreach (var directory in sourceDirectories)
{
    var sourceFiles = Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
        .Where(path => !IsBuildOutput(directory, path) && !IsBinary(path))
        .Order(StringComparer.Ordinal);
    foreach (var sourceFile in sourceFiles)
    {
        var lines = File.ReadAllLines(sourceFile);
        for (var i = 0; i < lines.Length; i++)
        {
            foreach (Match match in codeRegex.Matches(lines[i]))
            {
                _ = codeIds.TryAdd(match.Value, (ToRelative(sourceFile), i + 1, match.Index + 1));
            }
        }
    }
}

// The ids that the page lists. `openHeadings` holds the heading of each level that the current line is under.
// `retiredColumn` holds the index of the Severity column in the table that the current line is in.
var pageLines = File.ReadAllLines(pageFullPath);
var openHeadings = new string?[MaxHeadingLevel + 1];
var listings = new List<(string Id, int Line, int Column, string? RangeHeading, bool IsRetired)>();
var inFence = false;
int? retiredColumn = null;
for (var i = FrontMatterLength(pageLines); i < pageLines.Length; i++)
{
    var line = pageLines[i];
    if (inFence)
    {
        inFence = !fenceCloseRegex.IsMatch(line);
        continue;
    }

    if (line.TrimStart() is not ['|', ..])
    {
        retiredColumn = null;
    }

    // The delimiter row of a table follows its header row.
    if (i > 0 && delimiterRowRegex.IsMatch(line))
    {
        var column = Array.IndexOf(SplitCells(pageLines[i - 1]), RetiredColumnName);
        retiredColumn = column >= 0 ? column : null;
        continue;
    }

    if (fenceOpenRegex.IsMatch(line))
    {
        inFence = true;
        continue;
    }

    var heading = headingRegex.Match(line);
    if (heading.Success)
    {
        var level = heading.Groups["hashes"].Length;
        var text = heading.Groups["text"];
        openHeadings[level] = text.Value;
        Array.Clear(openHeadings, level + 1, MaxHeadingLevel - level);
        var listed = level == ListingHeadingLevel ? listingHeadingRegex.Match(text.Value) : Match.Empty;
        if (listed.Success)
        {
            var id = listed.Groups["id"];
            listings.Add((id.Value, i + 1, text.Index + id.Index + 1, RangeHeading(level), false));
        }

        continue;
    }

    var row = rowRegex.Match(line);
    if (row.Success)
    {
        var id = row.Groups["id"];
        var isRetired = retiredColumn is { } column && SplitCells(line).ElementAtOrDefault(column) is RetiredMarker;
        listings.Add((id.Value, i + 1, id.Index + 1, RangeHeading(MaxHeadingLevel + 1), isRetired));
    }
}

var retiredIds = listings.Where(listing => listing.IsRetired).Select(listing => listing.Id).ToHashSet(StringComparer.Ordinal);

if (codeIds.Count == 0 && listings.Count == 0)
{
    Console.Error.WriteLine($"\"{args[0]}\" matches no id in the source directories, and {pagePath} lists none.");
    Console.Error.WriteLine(Usage);
    return 2;
}

var firstListings = new Dictionary<string, int>(StringComparer.Ordinal);
foreach (var (id, line, column, rangeHeading, _) in listings)
{
    if (!firstListings.TryAdd(id, line))
    {
        Report(pagePath, line, column, "DocsIdDuplicate", $"{id} is listed at line {firstListings[id]} too");
    }

    if (rangeHeading is not null && !IsInRange(id, rangeHeading))
    {
        Report(pagePath, line, column, "DocsIdRange", $"""the range of "{rangeHeading}" does not hold the number of {id}""");
    }
}

foreach (var (id, (file, line, column)) in codeIds)
{
    if (!firstListings.ContainsKey(id))
    {
        Report(file, line, column, "DocsIdUnlisted", $"{pagePath} does not list {id}");
    }
    else if (retiredIds.Contains(id))
    {
        Report(file, line, column, "DocsIdRetired", $"{pagePath} lists {id} as retired");
    }
}

// An id anywhere in a Markdown file under the docs directory: in prose, in a table, or in a fenced block.
var docsFiles = Directory.EnumerateFiles(docsDirectory, "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal);
foreach (var docsFile in docsFiles)
{
    var lines = File.ReadAllLines(docsFile);
    for (var i = 0; i < lines.Length; i++)
    {
        foreach (Match match in docsRegex.Matches(lines[i]))
        {
            if (!codeIds.ContainsKey(match.Value) && !retiredIds.Contains(match.Value))
            {
                Report(ToRelative(docsFile), i + 1, match.Index + 1, "DocsIdUnknown", $"no source file holds {match.Value}");
            }
        }
    }
}

var orderedFindings = findings.OrderBy(f => f.File, StringComparer.Ordinal).ThenBy(f => f.Line).ThenBy(f => f.Column);
foreach (var (file, line, column, code, message) in orderedFindings)
{
    Console.WriteLine($"{file}({line},{column}): error {code}: {message}");
}

Console.Error.WriteLine(
    $"info: the code holds {codeIds.Count} id(s), and {pagePath} lists {firstListings.Count}, {retiredIds.Count} of them retired.");
Console.Error.WriteLine($"=== lint-docs-ids: {findings.Count} finding(s) ===");
return findings.Count > 0 ? 1 : 0;

void Report(string file, int line, int column, string code, string message)
{
    findings.Add((file, line, column, code, message));
}

// The nearest heading above a level that ends with a range, among the open headings. Null when none has a range.
string? RangeHeading(int belowLevel)
{
    for (var level = belowLevel - 1; level >= 1; level--)
    {
        if (openHeadings[level] is { } heading && rangeRegex.IsMatch(heading))
        {
            return heading;
        }
    }

    return null;
}

// The cells of a table row, each without the white space around it. A pipe after a backslash is part of a cell.
string[] SplitCells(string row)
{
    var text = row.Trim();
    var cells = cellSeparatorRegex.Split(text).Select(cell => cell.Trim()).ToArray();
    return text is [.., not '\\', '|'] ? cells[1..^1] : cells[1..];
}

// Whether the range that ends a heading holds the number of an id, which is its last run of digits. An id
// without a number, and a number or a range too long to parse, get no check.
bool IsInRange(string id, string heading)
{
    var range = rangeRegex.Match(heading);
    var isParsed = int.TryParse(numberRegex.Match(id).Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
        & int.TryParse(range.Groups["low"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var low)
        & int.TryParse(range.Groups["high"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var high);
    return !isParsed || (number >= low && number <= high);
}

// The nearest directory named docs above a page, or null when the page is under none.
static string? FindDocsDirectory(string pageFullPath)
{
    for (var directory = Path.GetDirectoryName(pageFullPath); directory is not null; directory = Path.GetDirectoryName(directory))
    {
        if (string.Equals(Path.GetFileName(directory), DocsDirectoryName, StringComparison.Ordinal))
        {
            return directory;
        }
    }

    return null;
}

// Whether a file under a source directory sits under a directory named bin or obj, at any depth.
static bool IsBuildOutput(string sourceDirectory, string path)
{
    var segments = Path.GetRelativePath(sourceDirectory, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    return segments[..^1].Any(segment => segment is "bin" or "obj");
}

// Whether a file holds a NUL character among its first bytes. Git tells a binary file from a text file the same way.
static bool IsBinary(string path)
{
    Span<byte> buffer = stackalloc byte[8000];
    using var stream = File.OpenRead(path);
    var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
    return buffer[..read].Contains((byte)0);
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

static string ToRelative(string path)
{
    return Path.GetRelativePath(Environment.CurrentDirectory, path).Replace('\\', '/');
}
