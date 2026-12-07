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
/// Runs the SDK version check, and updates the Buildvana versions of the repository for <c>bv self-update</c>.
/// </summary>
/// <remarks>
/// <para>The Buildvana packages are released together, at one version, and each is built to work with the
/// others at that version. When the running bv and Buildvana SDK have different versions, a build can behave
/// wrongly without a diagnostic. For example, a hook may read <c>buildvana.jsonc</c> with another
/// Buildvana.Runtime than the one bv validated the file with.</para>
/// <para>The service compares two versions by SemVer precedence, which ignores build metadata. It writes no
/// build metadata to a file either.</para>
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
    /// <param name="home">The provider of the home directory, which holds <c>global.json</c> and the tool
    /// manifest.</param>
    /// <param name="config">The provider of the path of <c>buildvana.jsonc</c>.</param>
    /// <param name="jsonHelper">The JSON helper that reads and rewrites the JSON files.</param>
    /// <param name="processRunner">The process runner that runs the .NET CLI.</param>
    /// <param name="versionUpdater">The updater of the Buildvana versions that MSBuild files and file-based apps
    /// state.</param>
    /// <param name="targetResolver">The resolver that picks the target version of an update.</param>
    /// <param name="handoff">The handoff to the target version, for an update whose target version is not the
    /// version of the running bv.</param>
    /// <param name="ownVersion">The version of the running bv.</param>
    /// <param name="handedOffFrom">The value of the <see cref="SelfUpdateHandoff.FromEnvVar"/> environment variable,
    /// or <see langword="null"/> when the variable is not set. Another bv sets the variable when it hands a run
    /// off to this one. The value is the bv version that the tool manifest had before the other bv changed it, or
    /// an empty string when the manifest had no bv entry.</param>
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

    // Matches the part of the schema reference of buildvana.jsonc that holds a version. The version is the
    // segment between "Tenacom/Buildvana/" and "/schemas/", and the update replaces that segment alone.
    // The hook .buildvana/hooks/release/post-release.cs applies the same expression to the buildvana.jsonc of
    // this repository, at each release. Keep the two expressions identical.
    [GeneratedRegex("(Tenacom/Buildvana/)[^/]+(/schemas/)", RegexOptions.CultureInvariant)]
    private static partial Regex SchemaUrlRegex { get; }

    private string GlobalJsonPath => _home.GetFullPath(GlobalJsonFileName);

    private string OwnVersionText => _ownVersion.ToNormalizedString();

    /// <summary>
    /// Runs the SDK version check, which fails unless <c>global.json</c> states Buildvana SDK at the version of the
    /// running bv.
    /// </summary>
    /// <exception cref="BuildFailedException">
    /// <para><c>global.json</c> does not exist, or could not be read.</para>
    /// <para>- or -</para>
    /// <para><c>global.json</c> has no Buildvana SDK version, or has one that is not a valid version.</para>
    /// <para>- or -</para>
    /// <para>The Buildvana SDK version of <c>global.json</c> is not the version of the running bv.</para>
    /// </exception>
    public void EnsureSdkVersionMatch()
    {
        // --repair moves every Buildvana version to the version of the local bv. Without --repair,
        // `bv self-update` would move the repository to the latest version instead.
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
    /// Asynchronously moves every Buildvana version of the repository to the target version that
    /// <see cref="SelfUpdateTargetResolver"/> picks for <paramref name="request"/>.
    /// </summary>
    /// <remarks>
    /// <para>The method updates the bv entry of the tool manifest, the Buildvana SDK version of
    /// <c>global.json</c>, the Buildvana versions that MSBuild files and file-based apps state, and the schema
    /// reference of <c>buildvana.jsonc</c>. It creates the tool manifest and <c>global.json</c> when they are
    /// missing, and adds a missing entry to either.</para>
    /// <para>The method also downloads the target version of bv, so that the next <c>dotnet bv</c> can run it.
    /// When no package source has the target version, the method throws before it changes any file.</para>
    /// <para>The method leaves alone a Buildvana version that is not a literal, such as a property reference. It
    /// also leaves alone a schema reference that does not contain
    /// <c>Tenacom/Buildvana/&lt;version&gt;/schemas/</c>. The summary says so in both cases.</para>
    /// <para>After the update, the method reports each problem that the running bv finds in
    /// <c>buildvana.jsonc</c> as a warning.</para>
    /// <para>When a Buildvana version of the repository is above the target version, the update would lower it.
    /// The method then throws before it changes any file, unless <see cref="SelfUpdateRequest.Force"/> is
    /// set.</para>
    /// <para>When the target version is not the version of the running bv, the method updates the tool manifest
    /// alone. The target version then makes the rest of the update, in a process of its own. The result holds
    /// the exit code of that process and no summary, because that process prints its own.</para>
    /// </remarks>
    /// <param name="request">The request of the invocation, which says how to choose the target version, and
    /// whether the update may lower a version.</param>
    /// <param name="cancellationToken">A token that, when signalled, terminates the ongoing operation.</param>
    /// <returns>A task that represents the asynchronous operation. The task result holds the exit code of the
    /// run, and the summary of the update when the running bv made it.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>A file could not be read or written.</para>
    /// <para>- or -</para>
    /// <para>The home directory holds a tool manifest under <c>.config</c>.</para>
    /// <para>- or -</para>
    /// <para>The bv entry of the tool manifest has no version, or has one that is not a valid version.</para>
    /// <para>- or -</para>
    /// <para><see cref="SelfUpdateTargetResolver"/> could not pick a target version.</para>
    /// <para>- or -</para>
    /// <para>A Buildvana version of the repository is above the target version, and <paramref name="request"/>
    /// does not allow a downgrade.</para>
    /// <para>- or -</para>
    /// <para>The .NET CLI failed, or did not create the tool manifest in the home directory.</para>
    /// </exception>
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

        // The tool manifest goes first, because its step runs the .NET CLI, which asks the package sources for
        // the target version. A failure there leaves every file as it was.
        // When a later step fails, the manifest holds the target version already. The next run then reports the
        // manifest as unchanged, and takes the later steps again.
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

    // The .NET CLI parses the version of an entry with NuGetVersion.TryParse, as ToolManifest.ReadBvEntry does.
    // When that parse fails for the bv entry, the .NET CLI cannot read the tool manifest, so no `dotnet tool`
    // command can replace the entry. This method then fails with a message that tells the user to fix the file.
    private static void EnsureUsableManifestEntry(BvManifestEntry manifestEntry)
    {
        if (!manifestEntry.HasEntry || manifestEntry.Version is not null)
        {
            return;
        }

        var problem = manifestEntry.VersionText is null
            ? "has no version"
            : $"states version '{manifestEntry.VersionText}', which is not a valid version";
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

        // A raw string literal has the line endings of its source file, which depend on the Git checkout.
        // The written file has LF line endings and one trailing newline, whatever the checkout.
        UserFile.WriteAllText(path, content.ReplaceLineEndings("\n") + "\n");
    }

    private static bool IsSdkVersionPath(IReadOnlyList<string> propertyPath)
        => propertyPath is [MsbuildSdksPropertyName, SdkPackageId];

    // Throws when a Buildvana version of the repository is above the target version, unless `force` is set.
    // A version that is not a literal is not compared, because the update leaves it alone. The schema reference
    // of buildvana.jsonc is not compared either, because it selects no package.
    // The message starts with `targetDescription`, which says where the target version came from.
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
            newerVersions.Add($"the tool manifest has {ToolPackageId} {manifestVersion.ToNormalizedString()}");
        }

        if (sdkVersion is not null && VersionComparer.VersionRelease.Compare(sdkVersion, target) > 0)
        {
            newerVersions.Add($"{GlobalJsonFileName} has {SdkPackageId} {sdkVersion.ToNormalizedString()}");
        }

        foreach (var version in buildvanaVersions)
        {
            if (version.Version is not null && VersionComparer.VersionRelease.Compare(version.Version, target) > 0)
            {
                newerVersions.Add($"{version.RelativePath} has {version.Id} {version.Version.ToNormalizedString()}");
            }
        }

        if (newerVersions.Count == 0)
        {
            return;
        }

        var offenders = newerVersions.Count <= 2
            ? string.Join(" and ", newerVersions)
            : $"{string.Join(", ", newerVersions.GetRange(0, newerVersions.Count - 1))}, and {newerVersions[^1]}";
        throw new BuildFailedException(
            $"{targetDescription}, but {offenders}: updating would be a downgrade. "
            + $"Run 'dotnet {ToolPackageId} self-update --to <version>' with a version at or above every Buildvana version, "
            + $"or pass --force to downgrade to {targetText}.");
    }

    // Updates the tool manifest through the .NET CLI, which also downloads the target version. An edit of the
    // file alone would not download it.
    // The .NET CLI runs also when the manifest holds the target version already. `bv self-update` is exempt from
    // delegation, so the running bv need not be at the version of the local bv, and the machine may not have
    // that version. With --to and --repair, this run is also the one check that the target version exists.
    private async Task<string> UpdateToolManifestAsync(
        BvManifestEntry manifestEntry,
        NuGetVersion target,
        CancellationToken cancellationToken)
    {
        var targetText = target.ToNormalizedString();
        var currentVersion = manifestEntry.Version;
        var isUnchanged = currentVersion is not null && VersionComparer.VersionRelease.Equals(currentVersion, target);

        // `dotnet tool update` refuses to lower the version of a tool without --allow-downgrade.
        // EnsureNoUnforcedDowngrade has thrown already for a downgrade without --force, so the user asked for
        // every downgrade that reaches this point.
        var isDowngrade = currentVersion is not null && VersionComparer.VersionRelease.Compare(currentVersion, target) > 0;
        var manifestPath = _home.GetFullPath(ToolManifest.FileName);

        // Without a manifest, `dotnet tool install` creates one in a directory of its choice. It looks for a
        // `.git` directory in the directories above, then for a solution file, so it can pick a parent of the
        // home directory. `dotnet new tool-manifest` creates the file in the working directory, from the
        // .NET SDK 10 on. The check after the run is for an SDK that creates the file elsewhere, as the SDKs
        // before version 10 did under `.config`.
        if (!File.Exists(manifestPath))
        {
            await RunDotNetAsync(["new", "tool-manifest"], cancellationToken).ConfigureAwait(false);
            if (!File.Exists(manifestPath))
            {
                throw new BuildFailedException(
                    $"'dotnet new tool-manifest' did not create {ToolManifest.FileName} in the home directory.");
            }
        }

        // `tool update` replaces an entry, and `tool install` adds one. EnsureUsableManifestEntry has rejected an
        // entry without a valid version, so a null `currentVersion` means that the manifest has no bv entry.
        // --tool-manifest names the file, so that the .NET CLI does not look for a manifest above the home
        // directory.
        string[] args = isDowngrade ? ["tool", "update", ToolPackageId, "--version", targetText, "--allow-downgrade"]
            : currentVersion is not null ? ["tool", "update", ToolPackageId, "--version", targetText]
            : ["tool", "install", ToolPackageId, "--version", targetText];
        await RunDotNetAsync([.. args, "--tool-manifest", ToolManifest.FileName], cancellationToken).ConfigureAwait(false);
        return currentVersion is null ? $"{ToolPackageId}: {targetText} (tool manifest, added)"
            : isUnchanged ? ManifestLineWhenUnchanged(target)
            : $"{ToolPackageId}: {currentVersion.ToNormalizedString()} -> {targetText} (tool manifest)";
    }

    // In a handed-off run, the tool manifest holds the target version already, because the bv that handed the
    // run off moved it. `_handedOffFrom` holds the version that the manifest had before, so the line reports
    // the move that the other bv made. An empty value means that the manifest had no bv entry. A value that is
    // not a version gives the "unchanged" line.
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

    // The content of buildvana.jsonc may predate the configuration model of the running bv, so the load can
    // fail. A failure is a warning here, because the user decides how to migrate the file.
    // The load does not go through `_config`. The provider may hold a parse of the file from before the update
    // rewrote the schema reference.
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

    // A null Version comes with a MissingReason, which is a clause for a message. A Version that is not null
    // may still be an invalid version.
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
            BuildFailedException.ThrowIfNot(
                rewritten,
                $"{path} has a '{MsbuildSdksPropertyName}.{SdkPackageId}' property that is not a string.");
            _reporter.Detail($"Updated {GlobalJsonFileName}: used {SdkPackageId} version {version}.");
            return;
        }

        _ = _jsonHelper.InsertProperty(path, [MsbuildSdksPropertyName], SdkPackageId, JsonValue.Create(version));
        _reporter.Detail($"Added {SdkPackageId} {version} to {GlobalJsonFileName}.");
    }
}
