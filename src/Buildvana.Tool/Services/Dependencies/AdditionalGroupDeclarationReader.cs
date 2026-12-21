// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.HomeDirectory;
using Buildvana.Runtime;
using Buildvana.Tool.Utilities;
using Louis.Processes;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Reads the version declarations of the additional package groups stated in <c>buildvana.jsonc</c>.
/// </summary>
/// <remarks>
/// <para>The reader runs MSBuild on each file of a group, on its own. An item imported from a file outside
/// the group gives no version declaration.</para>
/// <para>A file of two groups belongs to the first of them, in the order of <c>buildvana.jsonc</c>.</para>
/// </remarks>
internal sealed class AdditionalGroupDeclarationReader(
    IHomeDirectoryProvider home,
    BuildvanaConfig config,
    IProcessRunner processRunner,
    IReporter reporter)
{
    /// <summary>
    /// Asynchronously reads the version declarations of every additional package group.
    /// </summary>
    /// <param name="cancellationToken">A token that, when signalled, terminates the spawned process.</param>
    /// <returns>The version declarations, file by file in the order of <see cref="RepositoryFiles"/>. None of
    /// them has the id of a Buildvana package.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>MSBuild could not evaluate a file of a group.</para>
    /// <para>- or -</para>
    /// <para>A file could not be read.</para>
    /// </exception>
    public async Task<IReadOnlyList<VersionDeclaration>> ReadAsync(CancellationToken cancellationToken = default)
    {
        var groups = config.Dependencies.AdditionalPackages;
        if (groups.Count == 0)
        {
            return [];
        }

        var matcher = new AdditionalGroupMatcher(groups);
        var declarations = new List<VersionDeclaration>();
        var index = new VersionDeclarationIndex(home, [.. Items(groups)]);
        foreach (var relativePath in RepositoryFiles.CreateFinder(home).GetFiles())
        {
            if (matcher.Match(relativePath) is { } match)
            {
                await ReadFileAsync(declarations, index, match.Group, match.Files, relativePath, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        return declarations;
    }

    private static IEnumerable<string> Items(IReadOnlyList<AdditionalPackagesConfig> groups)
    {
        foreach (var group in groups)
        {
            yield return group.Items;
        }
    }

    // MSBuild answers -getItem with a JSON object that holds one array per item type.
    // Each element of an array holds the metadata of one item, and its Identity.
    private static JsonArray? ReadItems(string output, string itemName, string path)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(output);
        }
        catch (JsonException e)
        {
            throw new BuildFailedException(ExitCodes.ExternalProgramFailed, $"Could not read the items of '{path}': {e.Message}", e);
        }

        return root?["Items"]?[itemName] as JsonArray;
    }

    private static string? ReadMetadata(JsonNode? item, string name)
        => item?[name] is JsonValue value && value.TryGetValue<string>(out var text) ? EvaluatedMetadata.Stated(text) : null;

    private async Task ReadFileAsync(
        List<VersionDeclaration> declarations,
        VersionDeclarationIndex index,
        AdditionalPackagesConfig group,
        PathPatternSet pattern,
        string relativePath,
        CancellationToken cancellationToken)
    {
        var output = await EvaluateAsync(relativePath, group.Items, cancellationToken).ConfigureAwait(false);
        foreach (var item in ReadItems(output, group.Items, relativePath) ?? [])
        {
            if (ReadDeclaration(index, group, pattern, item) is { } declaration)
            {
                declarations.Add(declaration);
            }
        }
    }

    private VersionDeclaration? ReadDeclaration(
        VersionDeclarationIndex index,
        AdditionalPackagesConfig group,
        PathPatternSet pattern,
        JsonNode? item)
    {
        var id = ReadMetadata(item, "Identity");
        var versionText = ReadMetadata(item, "Version");
        if (id is null || versionText is null || BuildvanaFamily.Contains(id))
        {
            return null;
        }

        // An item imported from a file outside the group is not part of the group.
        var declaringFile = ReadMetadata(item, "DefiningProjectFullPath");
        if (declaringFile is null
            || !home.TryGetRelativePath(declaringFile, out var declaringRelativePath)
            || !pattern.Contains(declaringRelativePath))
        {
            return null;
        }

        var declaration = VersionDeclaration.Create(DependencyScope.Packages, id, versionText, declaringRelativePath) with {
            ItemType = group.Items,
            MetadataPolicy = ReadMetadata(item, "UpdatePolicy"),
            GroupCaption = group.Caption,
        };

        return declaration.Management == VersionManagement.Managed
            ? declaration with { Management = index.Classify(declaringRelativePath, group.Items, id, versionText) }
            : declaration;
    }

    private async Task<string> EvaluateAsync(string relativePath, string itemName, CancellationToken cancellationToken)
    {
        reporter.Detail($"Reading the '{itemName}' items of '{relativePath}'...");
        string[] args = ["msbuild", home.GetFullPath(relativePath), "-nologo", $"-getItem:{itemName}"];
        var options = new ProcessRunOptions { OutputEncoding = DotNetMuxer.OutputEncoding, ThrowOnNonZeroExitCode = false };
        var result = await processRunner
            .RunOrFailBuildAsync(DotNetMuxer.Path, args, options, cancellationToken)
            .ConfigureAwait(false);

        if (result.ExitCode == 0)
        {
            return result.StandardOutput;
        }

        foreach (var line in result.StandardOutput.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            reporter.ChildError(line, Verbosity.Quiet);
        }

        throw new BuildFailedException(
            ExitCodes.ExternalProgramFailed,
            $"MSBuild could not evaluate '{relativePath}' (exit code {result.ExitCode}).");
    }
}
