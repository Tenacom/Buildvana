// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.IO;
using Buildvana.Core;
using Buildvana.Core.Diagnostics;
using CommunityToolkit.Diagnostics;
using NuGet.Frameworks;
using NuGet.LibraryModel;
using NuGet.ProjectModel;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Reads the project assets file of a project.
/// </summary>
/// <remarks>
/// <para>A target graph has a name in the long form, such as <c>.NETCoreApp,Version=v10.0</c>, whatever
/// form the file uses. A runtime identifier follows the framework, after a <c>/</c>.</para>
/// </remarks>
internal static partial class ProjectAssetsReader
{
    /// <summary>
    /// Reads the project assets file of a project.
    /// </summary>
    /// <param name="projectFullPath">The full path of the project.</param>
    /// <param name="assetsFilePath">The full path of the project assets file.</param>
    /// <returns>The content of the file.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The file does not exist.</para>
    /// <para>- or -</para>
    /// <para>The file could not be read.</para>
    /// <para>- or -</para>
    /// <para>The file could not be parsed as a project assets file.</para>
    /// </exception>
    public static ProjectAssets Read(string projectFullPath, string assetsFilePath)
    {
        Guard.IsNotNullOrEmpty(projectFullPath);
        Guard.IsNotNullOrEmpty(assetsFilePath);
        var lockFile = ReadLockFile(projectFullPath, assetsFilePath);
        return new ProjectAssets {
            ProjectFullPath = projectFullPath,
            Packages = ReadPackages(lockFile),
            DirectReferences = ReadDirectReferences(lockFile),
            PinsTransitively = lockFile.PackageSpec.RestoreMetadata?.CentralPackageTransitivePinningEnabled ?? false,
            Logs = ReadLogs(lockFile),
        };
    }

    // A restore writes the assets file also when it fails, with its errors in the log.
    // A missing or unreadable file is therefore a failure of the restore, and not of the repository.
    private static LockFile ReadLockFile(string projectFullPath, string assetsFilePath)
    {
        if (!File.Exists(assetsFilePath))
        {
            throw new BuildFailedException(
                ExitCodes.ExternalProgramFailed,
                $"The restore of '{projectFullPath}' wrote no dependency graph: '{assetsFilePath}' does not exist.");
        }

        LockFile lockFile;
        var messages = new MessageCollector();
        try
        {
            lockFile = new LockFileFormat().Read(assetsFilePath, messages);
        }
        catch (Exception e) when (e.IsIORelatedException)
        {
            throw new BuildFailedException(
                ExitCodes.ExternalProgramFailed,
                $"Could not read '{assetsFilePath}': {e.Message}",
                e);
        }

        // For a file it cannot parse, LockFileFormat.Read logs the reason and returns version int.MinValue.
        // Every file it can parse has a project section, so a null PackageSpec also means a file it could not parse.
        var isUnreadable = lockFile.Version == int.MinValue || lockFile.PackageSpec is null;
        return isUnreadable
            ? throw new BuildFailedException(
                ExitCodes.ExternalProgramFailed,
                $"Could not read the dependency graph in '{assetsFilePath}'.{messages.Summary}")
            : lockFile;
    }

    private static List<ResolvedPackage> ReadPackages(LockFile lockFile)
    {
        var packages = new List<ResolvedPackage>();
        foreach (var target in lockFile.Targets)
        {
            var targetGraph = NameTargetGraph(target.TargetFramework, target.RuntimeIdentifier);
            foreach (var library in target.Libraries)
            {
                // A target also lists the projects of the solution, which no override can move.
                if (library is { Type: "package", Name: { } name, Version: { } version })
                {
                    packages.Add(new ResolvedPackage(targetGraph, name, version));
                }
            }
        }

        return packages;
    }

    // The assets file lists the references per target framework.
    // A promotion applies to the whole project, so the method merges the frameworks.
    private static List<string> ReadDirectReferences(LockFile lockFile)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var framework in lockFile.PackageSpec.TargetFrameworks)
        {
            AddPackageDependencies(ids, framework.Dependencies);
        }

        return [.. ids];
    }

    private static void AddPackageDependencies(HashSet<string> ids, IEnumerable<LibraryDependency> dependencies)
    {
        foreach (var dependency in dependencies)
        {
            if (dependency.LibraryRange.TypeConstraintAllows(LibraryDependencyTarget.Package))
            {
                _ = ids.Add(dependency.Name);
            }
        }
    }

    private static List<AssetsLogEntry> ReadLogs(LockFile lockFile)
    {
        var entries = new List<AssetsLogEntry>();
        foreach (var message in lockFile.LogMessages)
        {
            entries.Add(new AssetsLogEntry(
                message.Code,
                message.Level,
                message.LibraryId ?? string.Empty,
                message.Message ?? string.Empty,
                [.. NameTargetGraphs(message.TargetGraphs)]));
        }

        return entries;
    }

    private static IEnumerable<string> NameTargetGraphs(IReadOnlyList<string>? targetGraphs)
    {
        foreach (var targetGraph in targetGraphs ?? [])
        {
            var separator = targetGraph.IndexOf('/', StringComparison.Ordinal);
            var framework = separator < 0 ? targetGraph : targetGraph[..separator];
            var runtimeIdentifier = separator < 0 ? null : targetGraph[(separator + 1)..];
            yield return NameTargetGraph(NuGetFramework.Parse(framework), runtimeIdentifier);
        }
    }

    private static string NameTargetGraph(NuGetFramework framework, string? runtimeIdentifier)
        => string.IsNullOrEmpty(runtimeIdentifier) ? framework.DotNetFrameworkName : framework.DotNetFrameworkName + "/" + runtimeIdentifier;
}
