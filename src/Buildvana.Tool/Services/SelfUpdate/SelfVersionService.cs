// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.Configuration;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.HomeDirectory;
using Buildvana.Core.IO;
using Buildvana.Core.Json;
using Buildvana.Core.Process;
using Buildvana.Tool.Utilities;
using CommunityToolkit.Diagnostics;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.SelfUpdate;

/// <summary>
/// Compares bv's own version with the repository's Buildvana SDK version (the <c>Buildvana.Sdk</c> entry
/// under <c>msbuild-sdks</c> in <c>global.json</c>), and updates the repository's Buildvana versions
/// on request.
/// </summary>
/// <remarks>
/// <para>bv, Buildvana SDK, and Buildvana.Runtime are released in lockstep and designed as a matched group;
/// a version mismatch between the running bv and the SDK produces silent behavior drift (e.g. hooks
/// deserializing configuration with a different Buildvana.Runtime than the bv that validated it). Commands
/// whose registration declares <c>usesSdk</c> therefore refuse to run on a mismatch (see
/// <see cref="EnsureSdkVersionMatch"/>), unless the check is skipped with <c>--skip-sdk-check</c>.</para>
/// <para>Versions are compared by SemVer precedence; build metadata is never written to <c>global.json</c>,
/// as it is not significant for versioning.</para>
/// </remarks>
internal sealed partial class SelfVersionService
{
    private const string GlobalJsonFileName = "global.json";
    private const string MsbuildSdksPropertyName = "msbuild-sdks";
    private const string SdkPackageId = BuildvanaFamily.SdkPackageId;
    private const string ToolPackageId = ToolManifest.BvPackageId;
    private const string SchemaPropertyName = "$schema";

    private readonly IReporter _reporter;
    private readonly IHomeDirectoryProvider _home;
    private readonly BuildvanaJsonConfigProvider _config;
    private readonly IJsonHelper _jsonHelper;
    private readonly IProcessRunner _processRunner;
    private readonly BuildvanaVersionUpdater _versionUpdater;
    private readonly SelfUpdateTargetResolver _targetResolver;
    private readonly SelfUpdateHandoff _handoff;
    private readonly NuGetVersion _ownVersion;
    private readonly string? _handedOffFrom;

    /// <summary>
    /// Initializes a new instance of the <see cref="SelfVersionService"/> class.
    /// </summary>
    /// <param name="reporter">The reporter to log to.</param>
    /// <param name="home">The provider of the home directory, where <c>global.json</c> and the tool manifest live.</param>
    /// <param name="config">The provider of the configuration file whose schema reference is rewritten.</param>
    /// <param name="jsonHelper">The JSON helper used to read and rewrite versions.</param>
    /// <param name="processRunner">The process runner used to invoke <c>dotnet tool update</c>.</param>
    /// <param name="versionUpdater">The finder and stamper of the family pins declared in the repository's own files.</param>
    /// <param name="targetResolver">The picker of the version an update moves the repository to.</param>
    /// <param name="handoff">The runner of the target version, for an update whose target is not this bv.</param>
    /// <param name="ownVersion">The version of the running bv.</param>
    /// <param name="handedOffFrom">The value of the <see cref="SelfUpdateHandoff.FromEnvVar"/> environment variable,
    /// or <see langword="null"/> when no other bv handed this run off. The value is the bv version that the tool
    /// manifest had before the other bv changed it, or an empty string when the manifest had no bv entry.</param>
    public SelfVersionService(
        IReporter reporter,
        IHomeDirectoryProvider home,
        BuildvanaJsonConfigProvider config,
        IJsonHelper jsonHelper,
        IProcessRunner processRunner,
        BuildvanaVersionUpdater versionUpdater,
        SelfUpdateTargetResolver targetResolver,
        SelfUpdateHandoff handoff,
        NuGetVersion ownVersion,
        string? handedOffFrom = null)
    {
        Guard.IsNotNull(reporter);
        Guard.IsNotNull(home);
        Guard.IsNotNull(config);
        Guard.IsNotNull(jsonHelper);
        Guard.IsNotNull(processRunner);
        Guard.IsNotNull(versionUpdater);
        Guard.IsNotNull(targetResolver);
        Guard.IsNotNull(handoff);
        Guard.IsNotNull(ownVersion);
        _reporter = reporter;
        _home = home;
        _config = config;
        _jsonHelper = jsonHelper;
        _processRunner = processRunner;
        _versionUpdater = versionUpdater;
        _targetResolver = targetResolver;
        _handoff = handoff;
        _ownVersion = ownVersion;
        _handedOffFrom = handedOffFrom;
    }

    // The well-known shape of the configuration file's schema reference: the version segment between the
    // repository slug and the schema path is the only part the update rewrites. Anything else is left alone.
    // The dogfooding post-release hook (.buildvana/hooks/release/post-release.cs) applies the same expression to the
    // same file when a release moves this repository's own self-references; keep the two copies identical.
    [GeneratedRegex("(Tenacom/Buildvana/)[^/]+(/schemas/)", RegexOptions.CultureInvariant)]
    private static partial Regex SchemaUrlRegex { get; }

    private string GlobalJsonPath => _home.GetFullPath(GlobalJsonFileName);

    private string OwnVersionText => _ownVersion.ToNormalizedString();

    /// <summary>
    /// Ensures that the repository's Buildvana SDK version matches this bv's version.
    /// </summary>
    /// <remarks>
    /// The fix suggested for every failure is <c>dotnet bv self-update --repair</c>, which moves every
    /// Buildvana version to the bv version of the tool manifest. A plain <c>bv self-update</c> would move
    /// the repository to the latest version instead.
    /// </remarks>
    /// <exception cref="BuildFailedException">The check failed — e.g. <c>global.json</c> could not be read,
    /// has no Buildvana SDK version, or has a version different from this bv's; the message names the
    /// failure.</exception>
    public void EnsureSdkVersionMatch()
    {
        const string fix = $"Run 'dotnet {ToolPackageId} self-update --repair', or pass --skip-sdk-check to skip this check.";

        var (version, missingReason) = ReadBuildvanaSdkVersion();
        if (version is null)
        {
            throw new BuildFailedException(
                $"SDK version check failed: {missingReason}. This bv is version {OwnVersionText}. {fix}");
        }

        if (!NuGetVersion.TryParse(version, out var sdkVersion))
        {
            throw new BuildFailedException(
                $"SDK version check failed: the {SdkPackageId} version in {GlobalJsonFileName} ('{version}') is not a valid version. "
                + $"This bv is version {OwnVersionText}. {fix}");
        }

        if (!VersionComparer.VersionRelease.Equals(sdkVersion, _ownVersion))
        {
            throw new BuildFailedException(
                $"SDK version check failed: {GlobalJsonFileName} has {SdkPackageId} {sdkVersion.ToNormalizedString()}, "
                + $"but this bv is version {OwnVersionText}. {fix}");
        }

        _reporter.Detail($"SDK version check passed: {GlobalJsonFileName} has {SdkPackageId} {version}.");
    }

    /// <summary>
    /// Updates the repository's Buildvana pins — the bv entry in the tool manifest, the Buildvana SDK entry in
    /// <c>global.json</c>, the family pins declared in the repository's own files, and the configuration
    /// file's schema reference — to the target version <see cref="SelfUpdateTargetResolver"/> picks for
    /// <paramref name="request"/>.
    /// </summary>
    /// <remarks>
    /// <para>The tool manifest is updated through <c>dotnet tool update</c> (or <c>dotnet tool install</c> when
    /// there is no bv entry yet, after <c>dotnet new tool-manifest</c> when there is no manifest at all), which
    /// also downloads the version so the next <c>dotnet bv</c> invocation can run it. The <c>global.json</c>
    /// pin is rewritten in place, creating the file or the <c>msbuild-sdks</c> section as needed. Family pins found by
    /// <see cref="BuildvanaVersionUpdater"/> — package items in MSBuild-syntax files, versioned directives in
    /// file-based apps — are spliced in place, except those whose version is not a literal (a property
    /// reference, a range, a floating version), which are reported and left alone. The configuration file's
    /// schema reference is rewritten only when it matches the well-known
    /// <c>Tenacom/Buildvana/&lt;version&gt;/schemas/</c> URL shape; afterwards the configuration file is
    /// loaded against this bv's model, and any problems are reported as warnings — the file keeps working for
    /// the commands that do not read it, and the user decides how to migrate it.</para>
    /// <para>A target the request states, with <c>--to</c> or <c>--repair</c>, is not checked against any
    /// source: the <c>dotnet tool update</c> step is the existence check. That step always runs, even when the
    /// manifest already pins the target — a matching pin proves neither that the version is obtainable nor
    /// that it is downloaded — and it runs before any file is written, so a version no configured source knows
    /// fails the update with the repository untouched.</para>
    /// <para>When an existing pin is newer than the target version, the update would be a downgrade and fails
    /// unless the request allows one.</para>
    /// <para>When the target version is not this bv's own, the steps after the tool manifest are handed to
    /// the target version, through <see cref="SelfUpdateHandoff"/>: it knows its own configuration model and
    /// its own family pin rules, and this bv may predate both. The result then carries the handed-off run's
    /// exit code and no summary, because that run prints its own.</para>
    /// </remarks>
    /// <param name="request">What the invocation asks for: the target version, and whether a downgrade is allowed.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the ongoing operation.</param>
    /// <returns>The exit code of the run, and the per-target summary of what changed when this bv performed
    /// the update itself.</returns>
    /// <exception cref="BuildFailedException">The update failed — e.g. a file could not be read or written,
    /// no target could be picked, <c>dotnet tool update</c> failed, or an existing pin is newer than the target
    /// version and the request allows no downgrade; the message names the failure.</exception>
    public async Task<SelfUpdateResult> UpdateRepositoryAsync(
        SelfUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        Guard.IsNotNull(request);
        var manifestEntry = ToolManifest.ReadBvEntry(_jsonHelper, _home.HomeDirectory);
        EnsureUsableManifestEntry(manifestEntry);
        var (target, targetDescription) = await _targetResolver
            .ResolveAsync(request, manifestEntry, cancellationToken)
            .ConfigureAwait(false);
        var (sdkVersionText, _) = ReadBuildvanaSdkVersion();
        NuGetVersion? sdkVersion = null;
        if (sdkVersionText is not null && NuGetVersion.TryParse(sdkVersionText, out var parsedSdkVersion))
        {
            sdkVersion = parsedSdkVersion;
        }

        var buildvanaVersions = _versionUpdater.FindVersions();
        EnsureNoUnforcedDowngrade(manifestEntry.Version, sdkVersion, buildvanaVersions, target, targetDescription, request.Force);

        // Manifest first: pinning it spawns the dotnet CLI, the one step with an external actor, so a failure
        // there leaves the repository untouched. A failed file write after it leaves the manifest already
        // pinned — a state a rerun reports as "unchanged" while retrying the writes, so the window self-heals.
        var toolManifestLine = await UpdateToolManifestAsync(manifestEntry, target, cancellationToken).ConfigureAwait(false);
        if (!VersionComparer.VersionRelease.Equals(target, _ownVersion))
        {
            var exitCode = await _handoff
                .RunAsync(target, request.Force, manifestEntry.Version, cancellationToken)
                .ConfigureAwait(false);
            return SelfUpdateResult.HandedOff(exitCode);
        }

        var globalJsonLine = UpdateGlobalJson(sdkVersionText, sdkVersion, target);
        var otherFileLines = _versionUpdater.UpdateVersions(buildvanaVersions, target);
        var configFileLine = UpdateConfigSchemaReference(target);
        return SelfUpdateResult.InPlace(new SelfUpdateSummary(toolManifestLine, globalJsonLine, otherFileLines, configFileLine));
    }

    // The dotnet CLI reads the manifest with the same version parser bv uses, so an entry whose version bv
    // cannot parse is an entry no `dotnet tool` verb can rewrite either — the CLI fails reading the manifest
    // before it gets to the entry. The only way forward is fixing the file by hand, so say so up front instead
    // of forwarding a confusing CLI error.
    private static void EnsureUsableManifestEntry(BvManifestEntry manifestEntry)
    {
        if (!manifestEntry.HasEntry || manifestEntry.Version is not null)
        {
            return;
        }

        var problem = manifestEntry.VersionText is null
            ? "has no version"
            : $"pins version '{manifestEntry.VersionText}', which is not a valid version";
        throw new BuildFailedException(
            $"Cannot update this repository: the {ToolPackageId} entry in {ToolManifest.FileName} {problem}. "
            + $"Fix or remove the entry, then run '{ToolPackageId} self-update' again.");
    }

    private static void CreateGlobalJson(string path, string version)
    {
        var content = $$"""
            {
              "{{MsbuildSdksPropertyName}}": {
                "{{SdkPackageId}}": "{{version}}"
              }
            }
            """;

        // Normalize to LF + a single trailing newline: a raw string literal carries the source file's own
        // line endings, and the written file must not depend on how this file was checked out.
        UserFile.WriteAllText(path, content.ReplaceLineEndings("\n") + "\n");
    }

    private static bool IsSdkVersionPath(IReadOnlyList<string> propertyPath)
        => propertyPath is [MsbuildSdksPropertyName, SdkPackageId];

    // The update never downgrades silently: a --to or --repair run in a repository whose pins went past the
    // target, or a default run whose sources list nothing as new as the pins, must not roll the repository
    // back. Pins are compared to the target version, and the message opens with the resolver's own account of
    // where that version came from, then offers the two ways out: --to with a version every pin is at or
    // below, or --force for the deliberate downgrade (e.g. bisecting a regression). The guard covers every
    // version pin the update can parse: the tool manifest, global.json, and the literal-versioned family pins.
    // What it skips cannot trip it by construction: the $schema reference is cosmetic metadata, and a
    // non-literal family pin is never stamped. When any covered pin is newer the update throws right here,
    // before anything is touched.
    private static void EnsureNoUnforcedDowngrade(
        NuGetVersion? manifestVersion,
        NuGetVersion? sdkVersion,
        IReadOnlyList<BuildvanaVersion> buildvanaVersions,
        NuGetVersion target,
        string targetDescription,
        bool force)
    {
        if (force)
        {
            return;
        }

        var targetText = target.ToNormalizedString();
        var newerVersions = new List<string>();
        if (manifestVersion is not null && VersionComparer.VersionRelease.Compare(manifestVersion, target) > 0)
        {
            newerVersions.Add($"the tool manifest pins {ToolPackageId} {manifestVersion.ToNormalizedString()}");
        }

        if (sdkVersion is not null && VersionComparer.VersionRelease.Compare(sdkVersion, target) > 0)
        {
            newerVersions.Add($"{GlobalJsonFileName} pins {SdkPackageId} {sdkVersion.ToNormalizedString()}");
        }

        foreach (var version in buildvanaVersions)
        {
            if (version.Version is not null && VersionComparer.VersionRelease.Compare(version.Version, target) > 0)
            {
                newerVersions.Add($"{version.RelativePath} pins {version.Id} {version.Version.ToNormalizedString()}");
            }
        }

        if (newerVersions.Count == 0)
        {
            return;
        }

        // Oxford-comma list from three phrases on: two read fine joined bare, five joined with "and" do not.
        var offenders = newerVersions.Count <= 2
            ? string.Join(" and ", newerVersions)
            : $"{string.Join(", ", newerVersions.GetRange(0, newerVersions.Count - 1))}, and {newerVersions[^1]}";
        throw new BuildFailedException(
            $"{targetDescription}, but {offenders}: updating would be a downgrade. "
            + $"Run 'dotnet {ToolPackageId} self-update --to <version>' with a version at or above every pin, "
            + $"or pass --force to downgrade to {targetText}.");
    }

    // Pins the target version in the tool manifest through the dotnet CLI, which rewrites the manifest and
    // downloads the version in one go — hand-editing the manifest would leave the pin unrestored. The choice
    // between update and install is keyed on entry presence, mirroring the CLI's own contract: update rewrites
    // an existing entry, and install adds one. (An entry with an unusable version never reaches this point;
    // EnsureUsableManifestEntry rejects it up front. An entry is therefore present exactly when it has a version,
    // and the code tests the version.) The manifest itself is created with `dotnet new
    // tool-manifest`, in the home directory, when there is none. Left to `dotnet tool install`, the CLI picks
    // the directory by its own markers — a `.git` directory anywhere above, then a solution file — which can be
    // an ancestor of the home directory. --tool-manifest names the file for the same reason. The template writes
    // the file in the working directory from the .NET SDK 10 on, and the check after the run is there in case a
    // later SDK writes elsewhere: the CLI would fail on the --tool-manifest path and leave a file bv refuses.
    // The CLI runs even when the manifest already pins the target: self-update is delegation-exempt, so the
    // pinned version need not be the one running, or even be present on the machine — and with --to this run
    // is the promised existence check. The dotnet CLI takes an already-pinned version in stride.
    private async Task<string> UpdateToolManifestAsync(
        BvManifestEntry manifestEntry,
        NuGetVersion target,
        CancellationToken cancellationToken)
    {
        var targetText = target.ToNormalizedString();
        var currentVersion = manifestEntry.Version;
        var isUnchanged = currentVersion is not null && VersionComparer.VersionRelease.Equals(currentVersion, target);

        // The dotnet CLI has a downgrade guard of its own: `tool update` refuses to move a tool to a lower
        // version unless --allow-downgrade is passed. A downgrade only reaches this point forced (see
        // EnsureNoUnforcedDowngrade), so pass the flag exactly when bv has itself authorized the downgrade,
        // leaving the CLI's guard armed on every other path.
        var isDowngrade = currentVersion is not null && VersionComparer.VersionRelease.Compare(currentVersion, target) > 0;
        var manifestPath = _home.GetFullPath(ToolManifest.FileName);
        if (!File.Exists(manifestPath))
        {
            await RunDotNetAsync(["new", "tool-manifest"], cancellationToken).ConfigureAwait(false);
            if (!File.Exists(manifestPath))
            {
                throw new BuildFailedException(
                    $"'dotnet new tool-manifest' did not create {ToolManifest.FileName} in the home directory.");
            }
        }

        string[] args = isDowngrade ? ["tool", "update", ToolPackageId, "--version", targetText, "--allow-downgrade"]
            : currentVersion is not null ? ["tool", "update", ToolPackageId, "--version", targetText]
            : ["tool", "install", ToolPackageId, "--version", targetText];
        await RunDotNetAsync([.. args, "--tool-manifest", ToolManifest.FileName], cancellationToken).ConfigureAwait(false);
        return currentVersion is null ? $"{ToolPackageId}: {targetText} (tool manifest, added)"
            : isUnchanged ? ManifestLineWhenUnchanged(target)
            : $"{ToolPackageId}: {currentVersion.ToNormalizedString()} -> {targetText} (tool manifest)";
    }

    // A handed-off run finds the manifest already at the target, because the bv that handed off moved it
    // there: the summary line reports that move, from the pin that bv found, instead of "unchanged". An
    // empty value says the manifest had no bv entry, and a value that is not a version is ignored.
    private string ManifestLineWhenUnchanged(NuGetVersion target)
    {
        var targetText = target.ToNormalizedString();
        if (_handedOffFrom is null)
        {
            return $"{ToolPackageId}: {targetText} (tool manifest, unchanged)";
        }

        if (_handedOffFrom.Length == 0)
        {
            return $"{ToolPackageId}: {targetText} (tool manifest, added)";
        }

        if (NuGetVersion.TryParse(_handedOffFrom, out var previous) && !VersionComparer.VersionRelease.Equals(previous, target))
        {
            return $"{ToolPackageId}: {previous.ToNormalizedString()} -> {targetText} (tool manifest)";
        }

        return $"{ToolPackageId}: {targetText} (tool manifest, unchanged)";
    }

    private async Task RunDotNetAsync(string[] args, CancellationToken cancellationToken)
        => _ = await _processRunner.RunAsync(
            DotNetMuxer.Path,
            args,
            workingDirectory: _home.HomeDirectory,
            onStdout: line => _reporter.ChildOutput(line, null),
            onStderr: line => _reporter.ChildError(line, null),
            cancellationToken: cancellationToken).ConfigureAwait(false);

    private string UpdateGlobalJson(string? currentVersionText, NuGetVersion? currentVersion, NuGetVersion target)
    {
        var targetText = target.ToNormalizedString();
        if (currentVersion is not null && VersionComparer.VersionRelease.Equals(currentVersion, target))
        {
            return $"{SdkPackageId}: {targetText} ({GlobalJsonFileName}, unchanged)";
        }

        WriteBuildvanaSdkVersion(targetText);
        return currentVersionText is not null
            ? $"{SdkPackageId}: {currentVersionText} -> {targetText} ({GlobalJsonFileName})"
            : $"{SdkPackageId}: {targetText} ({GlobalJsonFileName}, added)";
    }

    // Rewrites the version segment of the configuration file's $schema URL in place, when the URL has the
    // well-known shape; a hand-rolled or absent reference is reported, not touched. Runs on whichever candidate
    // the home directory holds; no file at all means nothing to update or validate.
    private string? UpdateConfigSchemaReference(NuGetVersion target)
    {
        var path = _config.Path;
        if (path is null)
        {
            return null;
        }

        var targetText = target.ToNormalizedString();
        var fileName = Path.GetFileName(path);
        string? schemaReference = null;
        var changed = _jsonHelper.RewriteStringValues(path, (propertyPath, value) => {
            if (propertyPath is not [SchemaPropertyName])
            {
                return null;
            }

            schemaReference = value;
            var rewritten = SchemaUrlRegex.Replace(value, m => m.Groups[1].Value + targetText + m.Groups[2].Value);
            return string.Equals(rewritten, value, StringComparison.Ordinal) ? null : rewritten;
        });

        var line = schemaReference is null ? $"{fileName}: no schema reference found"
            : changed ? $"{fileName}: schema reference updated"
            : SchemaUrlRegex.IsMatch(schemaReference) ? $"{fileName}: schema reference unchanged"
            : $"{fileName}: schema reference not recognized, left unchanged";
        ReportConfigValidationProblems(path, fileName);
        return line;
    }

    // The configuration file's content may predate this bv's model; loading it with this version's validating
    // loader turns the drift into actionable diagnostics. Problems are warnings, not errors: the file keeps
    // working for the commands that do not read it, and the user decides how to migrate it.
    // The file has just been rewritten, so this reads it afresh rather than through the provider, whose parse
    // (if a command in this run asked for one) predates the rewrite.
    private void ReportConfigValidationProblems(string path, string fileName)
    {
        try
        {
            _ = BuildvanaJsonConfigProvider.LoadFile(path);
        }
        catch (BuildFailedException e)
        {
            _reporter.Warning($"{fileName} does not load cleanly with this bv version: {e.Message}");
            foreach (var diagnostic in e.Diagnostics)
            {
                _reporter.ChildError(diagnostic.ToString(), Verbosity.Quiet);
            }
        }
    }

    // Reads the pinned SDK version from global.json. A null version comes with a reason phrase for messages;
    // note that the returned version, when present, is not guaranteed to parse as a NuGetVersion.
    private (string? Version, string MissingReason) ReadBuildvanaSdkVersion()
    {
        var path = GlobalJsonPath;
        if (!File.Exists(path))
        {
            return (null, $"there is no {GlobalJsonFileName} in {_home.HomeDirectory}");
        }

        var root = _jsonHelper.LoadObject(path);
        if (!root.TryGetPropertyValue(MsbuildSdksPropertyName, out var sdksNode) || sdksNode is not JsonObject sdks)
        {
            return (null, $"{GlobalJsonFileName} has no '{MsbuildSdksPropertyName}' section");
        }

        string? version = null;
        var hasVersion = sdks.TryGetPropertyValue(SdkPackageId, out var versionNode)
            && versionNode is JsonValue versionValue
            && versionValue.TryGetValue(out version);
        return hasVersion
            ? (version, string.Empty)
            : (null, $"{GlobalJsonFileName} does not have a {SdkPackageId} version under '{MsbuildSdksPropertyName}'");
    }

    // Rewrites the global.json pin to the given version, creating the file, the msbuild-sdks section, or the
    // Buildvana.Sdk entry as needed.
    private void WriteBuildvanaSdkVersion(string version)
    {
        var path = GlobalJsonPath;
        if (!File.Exists(path))
        {
            CreateGlobalJson(path, version);
            _reporter.Detail($"Created {GlobalJsonFileName}, using {SdkPackageId} {version}.");
            return;
        }

        var root = _jsonHelper.LoadObject(path);
        if (!root.TryGetPropertyValue(MsbuildSdksPropertyName, out var sdksNode) || sdksNode is not JsonObject sdks)
        {
            var section = new JsonObject { [SdkPackageId] = version };
            var inserted = _jsonHelper.InsertProperty(path, [], MsbuildSdksPropertyName, section);
            BuildFailedException.ThrowIfNot(inserted, $"{path} has a '{MsbuildSdksPropertyName}' property that is not an object.");
            _reporter.Detail($"Added a '{MsbuildSdksPropertyName}' section to {GlobalJsonFileName}, using {SdkPackageId} {version}.");
            return;
        }

        if (sdks.ContainsKey(SdkPackageId))
        {
            var rewritten = _jsonHelper.RewriteStringValues(path, (propertyPath, _) => IsSdkVersionPath(propertyPath) ? version : null);
            BuildFailedException.ThrowIfNot(rewritten, $"{path} has a '{MsbuildSdksPropertyName}.{SdkPackageId}' property that is not a string.");
            _reporter.Detail($"Updated {GlobalJsonFileName}: used {SdkPackageId} version {version}.");
            return;
        }

        _ = _jsonHelper.InsertProperty(path, [MsbuildSdksPropertyName], SdkPackageId, JsonValue.Create(version));
        _reporter.Detail($"Added {SdkPackageId} {version} to {GlobalJsonFileName}.");
    }
}
