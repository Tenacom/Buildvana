// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

/*
 * Runs the whole pre-push gate in one shot: `lint-docs.cs` on the documentation first, then `bv build`, then
 * ReSharper inspectcode, reporting the diagnostics of all three. The documentation check takes a second and
 * needs no build, so it runs whatever the build does. Inspection only runs if the build reported nothing,
 * because it analyzes the build output.
 *
 * With --gate, and when the home directory holds `docgen.json`, the generator of the documentation site runs
 * between the build and the inspection. `docgen.json` names the packages of the API reference, and the directory
 * where the build left them. The generator writes the site to `.buildvana-temp`, and every warning it reports is an
 * error, such as a `cref` that names no member. The generator is the local tool Meziantou.DocumentationGenerator,
 * pinned in `dotnet-tools.json`. `.claude/doc-layouts/site.md` describes the site.
 *
 * Run from the repo root:
 *   `dotnet run .claude/tools/inspect.cs --gate`  pre-push gate: builds with `bv pack`, so that tests run and
 *                                                 artifacts are produced, inspects at WARNING severity and
 *                                                 above, and exits non-zero if anything at all was reported.
 *   `dotnet run .claude/tools/inspect.cs`         VS Code task: builds with `bv build`, which is all inspection
 *                                                 needs, inspects at SUGGESTION severity and above (hints are
 *                                                 excluded: the Problems panel cannot tell them from
 *                                                 suggestions anyway), and exits zero whatever it finds, so that
 *                                                 the task is not reported as failed for merely having found
 *                                                 something. A build or inspectcode *failure* still exits 2:
 *                                                 nothing was analyzed then, so a clean panel would be a lie.
 *   `dotnet run .claude/tools/inspect.cs --all`   as the above, but down to HINT severity, so that the Problems
 *                                                 panel lists hints too. Rejected together with --gate rather
 *                                                 than ignored, because a switch that silently does nothing is
 *                                                 worse than one that refuses.
 *   `dotnet run .claude/tools/inspect.cs --docs`  the documentation phases of the gate alone: `lint-docs.cs`,
 *                                                 then the generator of the documentation site when the home
 *                                                 directory holds `docgen.json`. No build runs, so the generator
 *                                                 reads the packages that an earlier `bv pack` left. Exits
 *                                                 non-zero if anything at all was reported. Rejected together
 *                                                 with --gate or --all.
 *
 * Both modes write one `path(line,col): severity ID: message` per diagnostic to standard output and nothing
 * else, which is what the `$msCompile` problem matcher consumes; progress and failure context go to standard
 * error. A diagnostic of the generator has no file position, so its origin is the bare name `docgen`. The raw
 * output of the child processes, the SARIF report, and the inspectcode caches are left in `.buildvana-temp`. The
 * caches start empty on every run.
 */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

const int TailLineCount = 40;

// The configuration `bv` builds in, which is the build inspectcode reads.
const string BuildConfiguration = "Release";

// The configuration file of the generator of the documentation site. A repository without the file has no site.
const string DocgenConfigFileName = "docgen.json";

const string Usage = "Usage: dotnet run .claude/tools/inspect.cs [--gate | --all | --docs]";

var gate = false;
var all = false;
var docs = false;
foreach (var argument in args)
{
    if (string.Equals(argument, "--gate", StringComparison.Ordinal))
    {
        gate = true;
        continue;
    }

    if (string.Equals(argument, "--all", StringComparison.Ordinal))
    {
        all = true;
        continue;
    }

    if (string.Equals(argument, "--docs", StringComparison.Ordinal))
    {
        docs = true;
        continue;
    }

    Console.Error.WriteLine($"Unknown argument: {argument}");
    Console.Error.WriteLine(Usage);
    return 2;
}

if (gate && all)
{
    Console.Error.WriteLine("--all cannot be combined with --gate: the gate reports at WARNING severity and above.");
    Console.Error.WriteLine(Usage);
    return 2;
}

if (docs && (gate || all))
{
    Console.Error.WriteLine("--docs cannot be combined with --gate or --all: it runs neither the build nor the inspection.");
    Console.Error.WriteLine(Usage);
    return 2;
}

var repoRoot = FindHomeDirectory(Environment.CurrentDirectory);
if (repoRoot.Length == 0)
{
    Console.Error.WriteLine(
        $"Cannot find buildvana.jsonc, .git, or .git/HEAD in '{Environment.CurrentDirectory}' or any of its ancestors.");
    return 2;
}

var solutionFileName = FindSolutionFileName(repoRoot);
if (solutionFileName.Length == 0)
{
    Console.Error.WriteLine($"Cannot find a solution file in '{repoRoot}'.");
    return 2;
}

var scratchPath = Path.Combine(repoRoot, ".buildvana-temp");
var sarifPath = Path.Combine(scratchPath, "inspect.sarif");
var cachesPath = Path.Combine(scratchPath, "inspectcode-caches");

// bv's own narration: leveled lines (`info: ...`) and activity lines (`[1] Build: starting...`). Everything else
// a child writes is MSBuild's, which is far too verbose to echo.
var narrationRegex = new Regex(@"^(?:error|warning|info|detail|trace): |^\[\d+\] ", RegexOptions.CultureInvariant);

// MSBuild prints each diagnostic twice: once inline, prefixed with the build node id (`   29>path(4,10): ...`),
// and once indented in the end-of-build summary. Stripping the prefix makes the two occurrences identical, which
// is what makes them dedupable. The origin part is left alone: it is a file with a position for compiler and
// analyzer diagnostics, a bare project or tool name for the rest, and both forms are what `$msCompile` expects.
var nodePrefixRegex = new Regex(@"^\s*(?:\d+>)?\s*", RegexOptions.CultureInvariant);
var diagnosticRegex = new Regex(
    @"^.+?\s*:\s*(?<severity>error|warning)\s+[A-Za-z][A-Za-z0-9_]*\s*:",
    RegexOptions.CultureInvariant);

// The documentation check takes a second and needs no build, so it runs first, and its findings are printed
// before the build starts. A finding does not stop the build: the gate reports everything it can in one run.
var lintDocsPath = Path.Combine(repoRoot, ".claude", "tools", "lint-docs.cs");

// The regex names the `Docs` codes because a compiler error from `dotnet run` has the same shape. Matching any
// code would count a broken tool as a documentation finding, and the failure check below would never fire.
var findingRegex = new Regex(@"^.+\(\d+,\d+\): error Docs\w+: ", RegexOptions.CultureInvariant);
Console.Error.WriteLine("info: running lint-docs...");
var lintDocs = Run(
    "dotnet",
    ["run", lintDocsPath, repoRoot],
    repoRoot,
    line => (gate || docs) && line.StartsWith("=== ", StringComparison.Ordinal));
var docsDiagnostics = lintDocs.Lines.Where(line => findingRegex.IsMatch(line)).ToList();

// lint-docs exits 1 on findings. `dotnet run` exits 1 when it cannot build the tool, with compiler errors in
// place of findings, and lint-docs itself exits 2 on a usage error. Neither is a clean result.
var lintDocsFailed = lintDocs.ExitCode is not (0 or 1) || (lintDocs.ExitCode == 1 && docsDiagnostics.Count == 0);
if (lintDocsFailed)
{
    Console.Error.WriteLine($"lint-docs failed with exit code {lintDocs.ExitCode}.");
    foreach (var line in lintDocs.Lines.TakeLast(TailLineCount))
    {
        Console.Error.WriteLine(line);
    }

    return 2;
}

foreach (var diagnostic in docsDiagnostics)
{
    Console.WriteLine(diagnostic);
}

if (docs)
{
    _ = Directory.CreateDirectory(scratchPath);
    File.WriteAllLines(Path.Combine(scratchPath, "lint-docs.log"), lintDocs.Lines);
    var hasSite = File.Exists(Path.Combine(repoRoot, DocgenConfigFileName));
    var siteDiagnostics = new List<string>();
    if (hasSite && !TryRunGenerator(repoRoot, scratchPath, siteDiagnostics))
    {
        return 2;
    }

    var docsPassed = docsDiagnostics.Count == 0 && siteDiagnostics.Count == 0;
    if (docsPassed)
    {
        var docsPhases = hasSite ? "lint-docs nor the generator of the documentation site" : "lint-docs";
        Console.Error.WriteLine($"=== docs passed: neither {docsPhases} reported anything ===");
    }

    return docsPassed ? 0 : 1;
}

// The gate stands in for the whole pre-push sanity check, so it packs: that runs the tests and leaves the
// artifacts in place for inspection. Everything else only needs the build that `--no-build` inspection reads.
var buildCommand = gate ? "pack" : "build";
Console.Error.WriteLine($"info: running `bv {buildCommand}`...");
var build = Run("dotnet", ["bv", buildCommand, "--no-color", "--nologo"], repoRoot, narrationRegex.IsMatch);

// Only now: the build starts with a clean, which deletes the scratch directory.
_ = Directory.CreateDirectory(scratchPath);
File.WriteAllLines(Path.Combine(scratchPath, "lint-docs.log"), lintDocs.Lines);
File.WriteAllLines(Path.Combine(scratchPath, "build.log"), build.Lines);

var buildDiagnostics = new List<string>();
var seenDiagnostics = new HashSet<string>(StringComparer.Ordinal);
var buildErrorCount = 0;
var buildWarningCount = 0;
foreach (var line in build.Lines)
{
    var normalized = nodePrefixRegex.Replace(line, string.Empty).TrimEnd();
    var match = diagnosticRegex.Match(normalized);
    var isNewDiagnostic = match.Success && seenDiagnostics.Add(normalized);
    if (!isNewDiagnostic)
    {
        continue;
    }

    buildDiagnostics.Add(normalized);
    if (string.Equals(match.Groups["severity"].Value, "error", StringComparison.Ordinal))
    {
        buildErrorCount++;
    }
    else
    {
        buildWarningCount++;
    }
}

// A warning does not necessarily fail the build (`TreatWarningsAsErrors` does not cover every diagnostic), so
// neither the exit code nor the parsed diagnostics alone are a sufficient gate: it takes both.
var buildIsClean = buildDiagnostics.Count == 0 && build.ExitCode == 0;
if (!buildIsClean)
{
    if (gate)
    {
        Console.Error.WriteLine($"=== bv {buildCommand}: {buildErrorCount} error(s), {buildWarningCount} warning(s) ===");
    }

    foreach (var diagnostic in buildDiagnostics)
    {
        Console.WriteLine(diagnostic);
    }

    if (buildDiagnostics.Count == 0)
    {
        Console.Error.WriteLine($"bv {buildCommand} failed with exit code {build.ExitCode} and reported no parseable diagnostics.");
        Console.Error.WriteLine($"Last {TailLineCount} lines of {Path.Combine(scratchPath, "build.log")}:");
        foreach (var line in build.Lines.TakeLast(TailLineCount))
        {
            Console.Error.WriteLine(line);
        }
    }

    // A build that merely reported something is a finding, and the non-gate modes deliberately do not fail for
    // findings. A build that *failed* is not a finding: nothing was analyzed, so the result is not "clean", and
    // saying so takes an exit code — the diagnostics alone may carry no file position, in which case the Problems
    // panel stays empty and a zero exit reads as success. Same reasoning as the inspectcode failure below.
    return gate ? 1
        : build.ExitCode == 0 ? 0
        : 2;
}

// The generator reads the packages that `docgen.json` names, which only `bv pack` produces, so it runs after a
// build in the gate alone. Its findings do not stop the inspection: the gate reports everything it can in one run.
var docgenDiagnostics = new List<string>();
var runDocgen = gate && File.Exists(Path.Combine(repoRoot, DocgenConfigFileName));
if (runDocgen && !TryRunGenerator(repoRoot, scratchPath, docgenDiagnostics))
{
    return 2;
}

// --all has to name the lowest severity rather than leave the option out: inspectcode's own default is
// WARNING, so omitting it would silently produce exactly what the gate produces.
var severity = all ? "HINT" : gate ? "WARNING" : "SUGGESTION";

// inspectcode reuses its cached results for files that have not changed, so a change to the inspection
// settings would reach only the changed files. An empty cache on every run reports every file afresh.
if (Directory.Exists(cachesPath))
{
    Directory.Delete(cachesPath, recursive: true);
}

Console.Error.WriteLine($"info: running inspectcode at severity {severity} (this takes a while)...");

// The source generator of TUnit writes one file per test class, and one per test that a class inherits. A project
// has those files once per target framework, and inspectcode spends most of its time on them, where no finding is
// wanted. With EnableTUnitSourceGeneration set to false, a target of the TUnit package removes the generator from
// the project. The property goes to inspectcode alone, so the build above keeps the generator.
string[] inspectArguments = [
    "dnx",
    "JetBrains.ReSharper.GlobalTools",
    "inspectcode",
    "--swea",
    $"--caches-home={cachesPath}",
    $"--severity={severity}",
    $"--output={sarifPath}",
    "--format=Sarif",
    $"--properties:Configuration={BuildConfiguration};EnableTUnitSourceGeneration=false",
    "--no-build",
    solutionFileName,
    "--yes",
];

// ReSharper 2026.2.1 on the .NET 10.0.12 runtime crashes in coreclr.dll with an access violation during
// solution-wide analysis, in inspectcode itself or in its Roslyn worker, and runs to the end with tiered
// compilation off. The tool asks for .NET 8 as "8.0.0.0", a version the host matches under LatestMajor alone,
// so no roll-forward setting can move it to an older runtime. Remove once a ReSharper or runtime release no
// longer needs it.
var inspectEnvironment = new Dictionary<string, string> { ["DOTNET_TieredCompilation"] = "0" };
var inspect = Run("dotnet", inspectArguments, repoRoot, _ => false, inspectEnvironment);
File.WriteAllLines(Path.Combine(scratchPath, "inspect.log"), inspect.Lines);
if (inspect.ExitCode != 0)
{
    Console.Error.WriteLine($"inspectcode failed with exit code {inspect.ExitCode}.");
    Console.Error.WriteLine($"Last {TailLineCount} lines of {Path.Combine(scratchPath, "inspect.log")}:");
    foreach (var line in inspect.Lines.TakeLast(TailLineCount))
    {
        Console.Error.WriteLine(line);
    }

    return 2;
}

if (!File.Exists(sarifPath))
{
    Console.Error.WriteLine($"inspectcode produced no report at {sarifPath}.");
    return 2;
}

JsonDocument report;
try
{
    using var stream = File.OpenRead(sarifPath);
    report = JsonDocument.Parse(stream);
}
catch (JsonException exception)
{
    Console.Error.WriteLine($"Malformed SARIF at {sarifPath}: {exception.Message}");
    return 2;
}

var inspectDiagnostics = new List<string>();
var inspectErrorCount = 0;
var inspectWarningCount = 0;
var inspectInfoCount = 0;
using (report)
{
    var run = GetFirstRun(report.RootElement);

    // A result carries its own level only when it departs from its rule's configured one, so the rule table is
    // not an optimization: without it every inherited level would read as the fallback.
    var ruleLevels = GetRuleLevels(run);
    foreach (var result in GetResults(run))
    {
        var ruleId = GetString(result, "ruleId");
        var level = GetString(result, "level");
        if (level.Length == 0)
        {
            level = ruleLevels.TryGetValue(ruleId, out var ruleLevel) ? ruleLevel : "warning";
        }

        var word = level switch
        {
            "error" => "error",
            "warning" => "warning",
            _ => "info",
        };

        var message = result.TryGetProperty("message", out var messageElement) ? GetString(messageElement, "text") : string.Empty;
        var (path, line, column) = GetFirstLocation(result, repoRoot);
        inspectDiagnostics.Add($"{path}({line},{column}): {word} {ruleId}: {message}");
        switch (word)
        {
            case "error":
                inspectErrorCount++;
                break;
            case "warning":
                inspectWarningCount++;
                break;
            default:
                inspectInfoCount++;
                break;
        }
    }
}

if (gate)
{
    var counts = $"{inspectErrorCount} error(s), {inspectWarningCount} warning(s), {inspectInfoCount} info(s)";
    Console.Error.WriteLine($"=== inspectcode: {counts} ===");
}

foreach (var diagnostic in inspectDiagnostics)
{
    Console.WriteLine(diagnostic);
}

var gatePassed = gate && docsDiagnostics.Count == 0 && docgenDiagnostics.Count == 0 && inspectDiagnostics.Count == 0;
if (gatePassed)
{
    var phases = runDocgen
        ? $"lint-docs, bv {buildCommand}, the generator of the documentation site, nor inspectcode"
        : $"lint-docs, bv {buildCommand}, nor inspectcode";
    Console.Error.WriteLine($"=== gate passed: neither {phases} reported anything ===");
}

return gate && !gatePassed ? 1 : 0;

// Finds the home directory, which `bv` builds from, as "Location of the home directory" in the Buildvana
// documentation describes it: the nearest directory, the start directory included, that holds any of the
// markers below.
static string FindHomeDirectory(string startDirectory)
{
    for (var directory = new DirectoryInfo(startDirectory); directory is not null; directory = directory.Parent)
    {
        var path = directory.FullName;
        var hasConfigFile = File.Exists(Path.Combine(path, "buildvana.jsonc"));

        // A regular repository has a .git directory containing HEAD. A worktree or submodule has a .git file.
        var hasGitMarker = File.Exists(Path.Combine(path, ".git", "HEAD"))
            || File.Exists(Path.Combine(path, ".git"));

        if (hasConfigFile || hasGitMarker)
        {
            return path;
        }
    }

    return string.Empty;
}

// The solution file `bv` builds: a `*.slnx` in the home directory, or a `*.sln` when there is no `*.slnx`.
// Buildvana supports one solution file per home directory, so the first match is the only one.
static string FindSolutionFileName(string homeDirectory)
{
    var candidates = Directory.GetFiles(homeDirectory, "*.slnx");
    if (candidates.Length == 0)
    {
        candidates = Directory.GetFiles(homeDirectory, "*.sln");
    }

    return candidates.Length > 0 ? Path.GetFileName(candidates[0]) : string.Empty;
}

// Runs the generator of the documentation site, adds each of its diagnostics to the list, and prints them. Returns
// false when the generator failed without a diagnostic, which means that nothing was checked.
static bool TryRunGenerator(string repoRoot, string scratchPath, List<string> diagnostics)
{
    Console.Error.WriteLine("info: running the generator of the documentation site...");

    string[] arguments = [
        "Meziantou.DocumentationGenerator",
        "build",
        "--output",
        Path.Combine(scratchPath, "docgen-site"),
        "--warnaserror",
    ];

    var docgen = Run("dotnet", arguments, repoRoot, _ => false);
    var logPath = Path.Combine(scratchPath, "docgen.log");
    File.WriteAllLines(logPath, docgen.Lines);

    // A diagnostic of the generator is `<origin>: error DG1234: <message>`, where the origin names a package, a
    // target framework, and a symbol, or a file of the site. It becomes the message of a diagnostic of `docgen`.
    var docgenRegex = new Regex(
        @"^(?<origin>.+?): (?<severity>error|warning) (?<code>DG\d+): (?<message>.*)$",
        RegexOptions.CultureInvariant);
    foreach (var line in docgen.Lines)
    {
        var match = docgenRegex.Match(line);
        if (match.Success)
        {
            var groups = match.Groups;
            var message = $"{groups["origin"].Value}: {groups["message"].Value}";
            diagnostics.Add($"docgen: {groups["severity"].Value} {groups["code"].Value}: {message}");
        }
    }

    // The generator exits 1 on a failed build, with or without diagnostics. `dotnet` exits non-zero as well when
    // the tool is not in the manifest.
    if (docgen.ExitCode != 0 && diagnostics.Count == 0)
    {
        Console.Error.WriteLine($"The generator of the documentation site failed with exit code {docgen.ExitCode}.");
        Console.Error.WriteLine($"Last {TailLineCount} lines of {logPath}:");
        foreach (var line in docgen.Lines.TakeLast(TailLineCount))
        {
            Console.Error.WriteLine(line);
        }

        return false;
    }

    Console.Error.WriteLine($"=== docgen: {diagnostics.Count} diagnostic(s) ===");
    foreach (var diagnostic in diagnostics)
    {
        Console.WriteLine(diagnostic);
    }

    return true;
}

static (int ExitCode, List<string> Lines) Run(
    string executable,
    IReadOnlyList<string> arguments,
    string workingDirectory,
    Func<string, bool> shouldEcho,
    IReadOnlyDictionary<string, string>? environment = null)
{
    var startInfo = new ProcessStartInfo(executable)
    {
        WorkingDirectory = workingDirectory,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
    };

    foreach (var argument in arguments)
    {
        startInfo.ArgumentList.Add(argument);
    }

    if (environment is not null)
    {
        foreach (var (name, value) in environment)
        {
            startInfo.Environment[name] = value;
        }
    }

    var lines = new List<string>();
    using var process = new Process { StartInfo = startInfo };

    // Both streams are merged and lines are classified by shape, never by origin: which stream carries bv's own
    // narration depends on the bv version (up to 2.1.145-preview everything goes to standard output; the split
    // that sends narration to standard error is in the source but not yet in a published package), while an
    // MSBuild diagnostic is recognizable wherever it surfaces.
    void Collect(object sender, DataReceivedEventArgs e)
    {
        if (e.Data is null)
        {
            return;
        }

        lock (lines)
        {
            lines.Add(e.Data);
            if (shouldEcho(e.Data))
            {
                Console.Error.WriteLine(e.Data);
            }
        }
    }

    process.OutputDataReceived += Collect;
    process.ErrorDataReceived += Collect;
    _ = process.Start();
    process.BeginOutputReadLine();
    process.BeginErrorReadLine();
    process.WaitForExit();
    return (process.ExitCode, lines);
}

static JsonElement GetFirstRun(JsonElement root)
{
    var hasRuns = root.TryGetProperty("runs", out var runs) && runs.ValueKind == JsonValueKind.Array;
    return hasRuns && runs.GetArrayLength() > 0 ? runs[0] : default;
}

static IEnumerable<JsonElement> GetResults(JsonElement run)
{
    if (run.ValueKind != JsonValueKind.Object)
    {
        return [];
    }

    if (!run.TryGetProperty("results", out var results))
    {
        return [];
    }

    return results.ValueKind == JsonValueKind.Array ? results.EnumerateArray() : [];
}

static Dictionary<string, string> GetRuleLevels(JsonElement run)
{
    var levels = new Dictionary<string, string>(StringComparer.Ordinal);
    if (run.ValueKind != JsonValueKind.Object)
    {
        return levels;
    }

    if (!run.TryGetProperty("tool", out var tool) || !tool.TryGetProperty("driver", out var driver))
    {
        return levels;
    }

    if (!driver.TryGetProperty("rules", out var rules) || rules.ValueKind != JsonValueKind.Array)
    {
        return levels;
    }

    foreach (var rule in rules.EnumerateArray())
    {
        if (!rule.TryGetProperty("defaultConfiguration", out var configuration))
        {
            continue;
        }

        var id = GetString(rule, "id");
        if (id.Length == 0)
        {
            continue;
        }

        var level = GetString(configuration, "level");
        if (level.Length > 0)
        {
            levels[id] = level;
        }
    }

    return levels;
}

static (string Path, int Line, int Column) GetFirstLocation(JsonElement result, string repoRoot)
{
    if (!result.TryGetProperty("locations", out var locations) || locations.ValueKind != JsonValueKind.Array)
    {
        return ("?", 1, 1);
    }

    if (locations.GetArrayLength() == 0 || !locations[0].TryGetProperty("physicalLocation", out var physical))
    {
        return ("?", 1, 1);
    }

    var uri = physical.TryGetProperty("artifactLocation", out var artifact) ? GetString(artifact, "uri") : string.Empty;
    var hasRegion = physical.TryGetProperty("region", out var region);
    var line = hasRegion ? GetInt32(region, "startLine", 1) : 1;
    var column = hasRegion ? GetInt32(region, "startColumn", 1) : 1;
    return (ResolvePath(repoRoot, uri), line, column);
}

static string ResolvePath(string repoRoot, string uri)
{
    if (uri.Length == 0)
    {
        return "?";
    }

    var unescaped = Uri.UnescapeDataString(uri);
    if (Uri.TryCreate(unescaped, UriKind.Absolute, out var absolute) && absolute.IsFile)
    {
        return absolute.LocalPath;
    }

    return Path.GetFullPath(Path.Combine(repoRoot, unescaped.Replace('/', Path.DirectorySeparatorChar)));
}

static string GetString(JsonElement element, string propertyName)
{
    if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(propertyName, out var property))
    {
        return string.Empty;
    }

    return property.ValueKind == JsonValueKind.String ? property.GetString() ?? string.Empty : string.Empty;
}

static int GetInt32(JsonElement element, string propertyName, int fallback)
{
    if (!element.TryGetProperty(propertyName, out var property) || property.ValueKind != JsonValueKind.Number)
    {
        return fallback;
    }

    return property.TryGetInt32(out var value) ? value : fallback;
}
