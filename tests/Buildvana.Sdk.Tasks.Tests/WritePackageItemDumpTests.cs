// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json;
using Buildvana.Core.Dependencies;
using Buildvana.Core.Testing;
using Buildvana.Sdk.Tasks;
using Microsoft.Build.Framework;
using TaskItem = Microsoft.Build.Utilities.TaskItem;

internal sealed class WritePackageItemDumpTests
{
    private const string ProjectFullPath = @"C:\repo\src\Test\Test.csproj";

    [Test]
    public async Task Execute_WritesOneItemPerGivenItem()
    {
        await RunInTempDirectory(async (engine, directory) => {
            var task = CreateTask(engine, directory);
            task.PackageVersions = [Item("Newtonsoft.Json", ("Version", "13.0.3"))];
            task.GlobalPackageReferences = [Item("Nerdbank.GitVersioning", ("Version", "3.6.0"))];
            task.PackageReferences = [Item("Serilog", ("Version", "4.0.0"))];
            await Assert.That(task.Execute()).IsTrue();
            var dump = await ReadDumpAsync(directory).ConfigureAwait(false);
            var types = string.Join(",", dump.Items.Select(static i => i.ItemType + ":" + i.Id + ":" + i.Version));
            await Assert.That(types).IsEqualTo(
                "PackageVersion:Newtonsoft.Json:13.0.3,"
                + "GlobalPackageReference:Nerdbank.GitVersioning:3.6.0,"
                + "PackageReference:Serilog:4.0.0");
        }).ConfigureAwait(false);
    }

    [Test]
    public async Task Execute_ReadsTheMetadataThatDecidesTheManagement()
    {
        await RunInTempDirectory(async (engine, directory) => {
            var task = CreateTask(engine, directory);
            task.PackageVersions = [
                Item(
                    "Serilog",
                    ("Version", "4.0.0"),
                    ("VersionOverride", "4.1.0"),
                    ("UpdatePolicy", "patch-"),
                    ("IsImplicitlyDefined", "True"),
                    ("BV_DefiningProjectFullPath", @"C:\repo\Directory.Packages.props")),
            ];
            await Assert.That(task.Execute()).IsTrue();
            var item = (await ReadDumpAsync(directory).ConfigureAwait(false)).Items.Single();
            await Assert.That(item.VersionOverride).IsEqualTo("4.1.0");
            await Assert.That(item.UpdatePolicy).IsEqualTo("patch-");
            await Assert.That(item.IsImplicitlyDefined).IsTrue();
            await Assert.That(item.DefiningProjectFullPath).IsEqualTo(@"C:\repo\Directory.Packages.props");
        }).ConfigureAwait(false);
    }

    [Test]
    public async Task Execute_WithMetadataUnstated_WritesNothingForIt()
    {
        await RunInTempDirectory(async (engine, directory) => {
            var task = CreateTask(engine, directory);
            task.PackageVersions = [Item("Serilog", ("Version", "4.0.0"))];
            await Assert.That(task.Execute()).IsTrue();
            var item = (await ReadDumpAsync(directory).ConfigureAwait(false)).Items.Single();
            await Assert.That(item.VersionOverride).IsNull();
            await Assert.That(item.UpdatePolicy).IsNull();
            await Assert.That(item.IsImplicitlyDefined).IsFalse();
            var content = await File.ReadAllTextAsync(Directory.GetFiles(directory).Single()).ConfigureAwait(false);
            await Assert.That(content).DoesNotContain("versionOverride");
        }).ConfigureAwait(false);
    }

    [Test]
    public async Task Execute_WritesTheEvaluationItDescribes()
    {
        await RunInTempDirectory(async (engine, directory) => {
            var task = CreateTask(engine, directory);
            task.TargetFramework = "net10.0";
            task.ManagePackageVersionsCentrally = true;
            task.ProjectAssetsFile = @"C:\repo\artifacts\obj\Test\project.assets.json";
            task.NuGetAuditLevel = "moderate";
            await Assert.That(task.Execute()).IsTrue();
            var dump = await ReadDumpAsync(directory).ConfigureAwait(false);
            await Assert.That(dump.ProjectFullPath).IsEqualTo(ProjectFullPath);
            await Assert.That(dump.TargetFramework).IsEqualTo("net10.0");
            await Assert.That(dump.ManagePackageVersionsCentrally).IsTrue();
            await Assert.That(dump.ProjectAssetsFile).IsEqualTo(@"C:\repo\artifacts\obj\Test\project.assets.json");
            await Assert.That(dump.NuGetAuditLevel).IsEqualTo("moderate");
        }).ConfigureAwait(false);
    }

    [Test]
    public async Task Execute_WithNoTargetFramework_WritesNoneInTheDump()
    {
        await RunInTempDirectory(async (engine, directory) => {
            await Assert.That(CreateTask(engine, directory).Execute()).IsTrue();
            var dump = await ReadDumpAsync(directory).ConfigureAwait(false);
            await Assert.That(dump.TargetFramework).IsNull();
        }).ConfigureAwait(false);
    }

    // An evaluation the .NET SDK never reached states neither of the two, and the dump says so rather than
    // inventing a path in the project directory.
    [Test]
    public async Task Execute_WithNoAssetsFileAndNoAuditLevel_WritesNoneForEither()
    {
        await RunInTempDirectory(async (engine, directory) => {
            await Assert.That(CreateTask(engine, directory).Execute()).IsTrue();
            var dump = await ReadDumpAsync(directory).ConfigureAwait(false);
            await Assert.That(dump.ProjectAssetsFile).IsNull();
            await Assert.That(dump.NuGetAuditLevel).IsNull();
        }).ConfigureAwait(false);
    }

    [Test]
    public async Task Execute_ForTwoTargetFrameworks_WritesTwoFiles()
    {
        await RunInTempDirectory(async (engine, directory) => {
            var first = CreateTask(engine, directory);
            first.TargetFramework = "net9.0";
            var second = CreateTask(engine, directory);
            second.TargetFramework = "net10.0";
            await Assert.That(first.Execute()).IsTrue();
            await Assert.That(second.Execute()).IsTrue();
            await Assert.That(Directory.GetFiles(directory).Length).IsEqualTo(2);
        }).ConfigureAwait(false);
    }

    [Test]
    public async Task Execute_ForTwoProjectsOfOneName_WritesTwoFiles()
    {
        await RunInTempDirectory(async (engine, directory) => {
            var first = CreateTask(engine, directory);
            var second = CreateTask(engine, directory);
            second.ProjectFullPath = @"C:\repo\other\Test.csproj";
            await Assert.That(first.Execute()).IsTrue();
            await Assert.That(second.Execute()).IsTrue();
            await Assert.That(Directory.GetFiles(directory).Length).IsEqualTo(2);
        }).ConfigureAwait(false);
    }

    [Test]
    public async Task Execute_WithMissingOutputDirectory_LogsError()
    {
        var engine = new RecordingBuildEngine();
        var task = CreateTask(engine, string.Empty);
        await Assert.That(task.Execute()).IsFalse();
        await Assert.That(engine.Errors.Count).IsEqualTo(1);
        await Assert.That(engine.Errors[0].Message).Contains("BVSDK1050");
    }

    private static WritePackageItemDump CreateTask(IBuildEngine engine, string outputDirectory)
        => new() {
            BuildEngine = engine,
            OutputDirectory = outputDirectory,
            ProjectFullPath = ProjectFullPath,
        };

    private static TaskItem Item(string id, params (string Name, string Value)[] metadata)
        => new(id, metadata.ToDictionary(static m => m.Name, static m => m.Value));

    private static async Task<PackageItemDump> ReadDumpAsync(string directory)
    {
        var path = Directory.GetFiles(directory).Single();
        var content = await File.ReadAllTextAsync(path).ConfigureAwait(false);
        return JsonSerializer.Deserialize(content, PackageItemDumpJsonContext.Default.PackageItemDump)
            ?? throw new InvalidOperationException($"The package item dump '{path}' reads as null.");
    }

    private static async Task RunInTempDirectory(Func<RecordingBuildEngine, string, Task> test)
    {
        var tempDirectory = Directory.CreateTempSubdirectory();
        try
        {
            await test(new RecordingBuildEngine(), tempDirectory.FullName).ConfigureAwait(false);
        }
        finally
        {
            TestDirectory.Delete(tempDirectory.FullName);
        }
    }
}
