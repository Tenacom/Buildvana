// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text.Json;
using Buildvana.Core.Dependencies;
using Buildvana.Core.Testing;
using Microsoft.Build.Evaluation;
using Microsoft.Build.Execution;

// Runs the real package item dump target on a temporary project, and reads back the files it wrote.
// The project imports the module file under test and declares the task itself. A test then runs the logic of
// the target alone, without the rest of Buildvana SDK around it.
// The task is loaded in process. The task host requested by Buildvana SDK is a concern of MSBuild, not of the
// target.
internal sealed class PackageItemDumpFixture : IDisposable
{
    private readonly string _root;

    public PackageItemDumpFixture()
    {
        _root = Path.Combine(Path.GetTempPath(), "bvtest_" + Guid.NewGuid().ToString("N"));
        ProjectDirectory = Path.Combine(_root, "project");
        DumpDirectory = Path.Combine(_root, "dump");
        _ = Directory.CreateDirectory(ProjectDirectory);
        _ = Directory.CreateDirectory(DumpDirectory);
    }

    public string ProjectDirectory { get; }

    public string DumpDirectory { get; }

    public string WriteFile(string relativePath, string content)
    {
        var path = Path.Combine(ProjectDirectory, relativePath);
        var directory = Path.GetDirectoryName(path);
        Debug.Assert(directory is not null, "GetDirectoryName returns null only for a root, and a file path is not one.");
        _ = Directory.CreateDirectory(directory);
        File.WriteAllText(path, content);
        return path;
    }

    // Writes a project with the given body, and runs the package item dump target on it. The dumps come back
    // ordered by target framework, so that the dumps of a multi-targeting project have a known order.
    public IReadOnlyList<PackageItemDump> DumpPackageItems(string projectBody)
    {
        var tasksAssembly = Path.Combine(AppContext.BaseDirectory, "Buildvana.Sdk.Tasks.dll");
        var content = $"""
                       <Project>
                         <UsingTask TaskName="WritePackageItemDump" AssemblyFile="{tasksAssembly}" />
                       {projectBody}
                         <Import Project="{GetMetadata("RealDependenciesModuleTargetsPath")}" />
                       </Project>
                       """;
        Run(WriteFile("Test.proj", content));
        return [
            .. Directory.EnumerateFiles(DumpDirectory)
                .Select(ReadDump)
                .OrderBy(static dump => dump.TargetFramework, StringComparer.Ordinal),
        ];
    }

    public void Dispose() => TestDirectory.Delete(_root);

    private static string GetMetadata(string key)
        => typeof(PackageItemDumpFixture).Assembly.GetMetadata(key);

    private static PackageItemDump ReadDump(string path)
        => JsonSerializer.Deserialize(File.ReadAllText(path), PackageItemDumpJsonContext.Default.PackageItemDump)
            ?? throw new InvalidOperationException($"The package item dump '{path}' reads as null.");

    private void Run(string projectPath)
    {
        var globalProperties = new Dictionary<string, string?> {
            ["BV_PackageItemDumpDirectory"] = DumpDirectory + Path.DirectorySeparatorChar,
        };
        using var collection = new ProjectCollection(globalProperties);
        var logger = new RecordingMSBuildLogger();
        var parameters = new BuildParameters(collection) { Loggers = [logger] };
        var request = new BuildRequestData(projectPath, globalProperties, null, ["BV_DumpPackageItems"], null);
        var result = BuildManager.DefaultBuildManager.Build(parameters, request);
        if (result.OverallResult != BuildResultCode.Success)
        {
            throw new InvalidOperationException("The package item dump target failed: " + string.Join("; ", logger.Errors));
        }
    }
}
