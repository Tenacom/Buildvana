// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.Testing;
using Microsoft.Build.Evaluation;
using Microsoft.Build.Execution;
using TUnit.Assertions.Enums;

// Runs the real PublishFolder targets of the AlternatePack module against a temporary project, and reads
// the PublishFolder metadata back after the build. The Publish target of the project stands in for the one
// of the .NET SDK, and records the properties it sees. The project states the artifacts directory, the configuration,
// and the informational version the zip file name embeds.
// ProcessPublishFoldersMetadata used to copy PublishDir into the property it read Temporary from, so every folder
// came out as not temporary, and UniqueZipFileName used to default to false whatever the count of zipped folders,
// so two zipped folders with default names shared one zip path.
// One MSBuild build manager serves the whole process, so target tests run one at a time.
[NotInParallel]
internal sealed class PublishToFoldersTargetsTests
{
    private const string Version = "1.2.3";

    [Test]
    public async Task ProcessPublishFoldersMetadata_WithTemporaryTrue_KeepsTemporaryTrue()
    {
        const string items = """
            <PublishFolder Include="Portable" Temporary="true" />
            <PublishFolder Include="Installer" />
            """;
        var result = Run(items);
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(result.Items["Portable"].GetMetadataValue("Temporary")).IsEqualTo("true");
        await Assert.That(result.Items["Installer"].GetMetadataValue("Temporary")).IsEqualTo("false");
    }

    [Test]
    public async Task ProcessPublishFoldersMetadata_WithOneZippedFolder_UsesThePlainZipFileName()
    {
        const string items = """
            <PublishFolder Include="Portable" CreateZipFile="true" />
            <PublishFolder Include="Installer" />
            """;
        var result = Run(items);
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(result.Items["Portable"].GetMetadataValue("UniqueZipFileName")).IsEqualTo("false");
        await Assert.That(result.Items["Portable"].GetMetadataValue("ZipFileName")).IsEqualTo($"Test_{Version}.zip");
        await Assert.That(result.Items["Installer"].GetMetadataValue("CreateZipFile")).IsEqualTo("false");
    }

    [Test]
    public async Task ProcessPublishFoldersMetadata_WithTwoZippedFolders_AddsTheIdentityToTheZipFileName()
    {
        const string items = """
            <PublishFolder Include="Portable" CreateZipFile="true" />
            <PublishFolder Include="Extra" ZipFileName="extra.zip" />
            """;
        var result = Run(items);
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(result.Items["Portable"].GetMetadataValue("UniqueZipFileName")).IsEqualTo("true");
        await Assert.That(result.Items["Portable"].GetMetadataValue("ZipFileName")).IsEqualTo($"Test-Portable_{Version}.zip");
        await Assert.That(result.Items["Extra"].GetMetadataValue("UniqueZipFileName")).IsEqualTo("true");
        await Assert.That(result.Items["Extra"].GetMetadataValue("ZipFileName")).IsEqualTo("extra.zip");
    }

    [Test]
    public async Task ProcessPublishFoldersMetadata_WithUniqueZipFileNameStated_KeepsIt()
    {
        const string items = """
            <PublishFolder Include="Portable" CreateZipFile="true" UniqueZipFileName="false" />
            <PublishFolder Include="Extra" ZipFileName="extra.zip" />
            """;
        var result = Run(items);
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(result.Items["Portable"].GetMetadataValue("UniqueZipFileName")).IsEqualTo("false");
        await Assert.That(result.Items["Portable"].GetMetadataValue("ZipFileName")).IsEqualTo($"Test_{Version}.zip");
    }

    [Test]
    public async Task InvokePublishTargetForPublishFolders_WithoutMetadata_KeepsTheProjectProperties()
    {
        const string items = """
            <PublishFolder Include="Portable" />
            """;
        string[] expected = ["TargetFramework=net10.0", "RuntimeIdentifier=win-x64", "SelfContained="];
        var result = Publish(items);
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(result.Properties["Portable"]).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    [Test]
    public async Task InvokePublishTargetForPublishFolders_WithMetadata_PassesItAsProperties()
    {
        const string items = """
            <PublishFolder Include="Linux" TargetFramework="net9.0" RuntimeIdentifier="linux-x64" Properties="SelfContained=true" />
            """;
        string[] expected = ["TargetFramework=net9.0", "RuntimeIdentifier=linux-x64", "SelfContained=true"];
        var result = Publish(items);
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(result.Properties["Linux"]).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    private static (bool Succeeded, Dictionary<string, ProjectItemInstance> Items) Run(string items)
    {
        using var home = new TempHome();
        var result = Build(home, items, ["InitializePublishFoldersMetadata", "ProcessPublishFoldersMetadata"]);
        var publishFolders = result.ProjectStateAfterBuild?.GetItems("PublishFolder") ?? [];
        return (
            result.OverallResult == BuildResultCode.Success,
            publishFolders.ToDictionary(static item => item.EvaluatedInclude));
    }

    // The Publish target of the project writes the properties it sees to <PublishingFolder>.txt.
    private static (bool Succeeded, Dictionary<string, string[]> Properties) Publish(string items)
    {
        using var home = new TempHome();
        var result = Build(
            home,
            items,
            ["InitializePublishFoldersMetadata", "ProcessPublishFoldersMetadata", "InvokePublishTargetForPublishFolders"]);
        var properties = Directory.GetFiles(home.RootPath, "*.txt")
            .ToDictionary(static path => Path.GetFileNameWithoutExtension(path), File.ReadAllLines);
        return (result.OverallResult == BuildResultCode.Success, properties);
    }

    private static BuildResult Build(TempHome home, string items, string[] targets)
    {
        var artifactsDirectory = home.GetFullPath("artifacts") + Path.DirectorySeparatorChar;
        var projectPath = home.GetFullPath("Test.proj");
        var projectText = $"""
            <Project>
              <PropertyGroup>
                <ArtifactsDirectory>{artifactsDirectory}</ArtifactsDirectory>
                <Configuration>Release</Configuration>
                <InformationalVersion>{Version}</InformationalVersion>
                <TargetFramework>net10.0</TargetFramework>
                <RuntimeIdentifier>win-x64</RuntimeIdentifier>
              </PropertyGroup>
              <ItemGroup>
                {items}
              </ItemGroup>
              <Import Project="{GetRealTargetsPath()}" />
              <Target Name="Publish">
                <ItemGroup>
                  <SeenProperty Include="TargetFramework=$(TargetFramework)" />
                  <SeenProperty Include="RuntimeIdentifier=$(RuntimeIdentifier)" />
                  <SeenProperty Include="SelfContained=$(SelfContained)" />
                </ItemGroup>
                <WriteLinesToFile File="$(MSBuildProjectDirectory)/$(PublishingFolder).txt" Lines="@(SeenProperty)" Overwrite="true" />
              </Target>
            </Project>
            """;
        home.WriteFile("Test.proj", projectText);

        var globalProperties = new Dictionary<string, string?>();
        using var collection = new ProjectCollection(globalProperties);
        var logger = new RecordingMSBuildLogger();
        var parameters = new BuildParameters(collection) { Loggers = [logger] };
        var request = new BuildRequestData(
            projectPath,
            globalProperties,
            null,
            targets,
            null,
            BuildRequestDataFlags.ProvideProjectStateAfterBuild);
        return BuildManager.DefaultBuildManager.Build(parameters, request);
    }

    private static string GetRealTargetsPath()
        => typeof(PublishToFoldersTargetsTests).Assembly.GetMetadata("RealAlternatePackPublishToFoldersTargetsPath");
}
