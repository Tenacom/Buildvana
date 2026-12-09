// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.Testing;
using Microsoft.Build.Evaluation;
using Microsoft.Build.Execution;

// Runs the real targets of the Inno Setup part of the AlternatePack module against a temporary project,
// and reads the InnoSetup items and the InnoSetupConstant items back after the build. The project states
// AppShortName, which InitializeInnoSetupProperties would default, the version properties the constants
// and the output name read, and the artifacts directory OutputDir resolves against. CompleteInnoSetupMetadata
// used to count the InnoSetup items itself, but it is batched over them, so the count was always 1, and
// its OutputName default read UniqueOutputName before the default was written, so a single item came out
// as MyApp-Main_1.2.3. The default also appended the version whatever its value, so an empty version ended
// the name in an underscore.
// One MSBuild build manager serves the whole process, so target tests run one at a time.
[NotInParallel]
internal sealed class InnoSetupTargetsTests
{
    private const string AppShortName = "MyApp";
    private const string VersionPrefix = "1.2.3";
    private const string Version = "1.2.3-preview+0123456789";

    [Test]
    public async Task CompleteInnoSetupMetadata_WithOneItem_UsesThePlainOutputName()
    {
        const string items = """
            <InnoSetup Include="Main" Script="main.iss" />
            """;
        var result = Run(items);
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(result.Items["Main"].GetMetadataValue("UniqueOutputName")).IsEqualTo("false");
        await Assert.That(result.Items["Main"].GetMetadataValue("OutputName")).IsEqualTo($"{AppShortName}_{Version}");
    }

    [Test]
    public async Task CompleteInnoSetupMetadata_WithTwoItems_AddsTheIdentityToTheOutputName()
    {
        const string items = """
            <InnoSetup Include="Main" Script="main.iss" />
            <InnoSetup Include="Lite" Script="lite.iss" />
            """;
        var result = Run(items);
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(result.Items["Main"].GetMetadataValue("UniqueOutputName")).IsEqualTo("true");
        await Assert.That(result.Items["Main"].GetMetadataValue("OutputName")).IsEqualTo($"{AppShortName}-Main_{Version}");
        await Assert.That(result.Items["Lite"].GetMetadataValue("UniqueOutputName")).IsEqualTo("true");
        await Assert.That(result.Items["Lite"].GetMetadataValue("OutputName")).IsEqualTo($"{AppShortName}-Lite_{Version}");
    }

    [Test]
    public async Task CompleteInnoSetupMetadata_WithUniqueOutputNameStated_KeepsIt()
    {
        const string items = """
            <InnoSetup Include="Main" Script="main.iss" />
            <InnoSetup Include="Lite" Script="lite.iss" UniqueOutputName="false" />
            """;
        var result = Run(items);
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(result.Items["Main"].GetMetadataValue("UniqueOutputName")).IsEqualTo("true");
        await Assert.That(result.Items["Lite"].GetMetadataValue("UniqueOutputName")).IsEqualTo("false");
        await Assert.That(result.Items["Lite"].GetMetadataValue("OutputName")).IsEqualTo($"{AppShortName}_{Version}");
    }

    [Test]
    public async Task CompleteInnoSetupMetadata_WithNoVersion_LeavesTheVersionOutOfTheOutputName()
    {
        const string items = """
            <InnoSetup Include="Main" Script="main.iss" />
            """;
        var result = Run(items, string.Empty);
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(result.Items["Main"].GetMetadataValue("OutputName")).IsEqualTo(AppShortName);
    }

    // AppVersion and AppSemanticVersion defaulted to VersionPrefix and AssemblyInformationalVersion. Nothing sets
    // AssemblyInformationalVersion, so APP_SEMANTIC_VERSION was empty.
    [Test]
    public async Task InitializeInnoSetupProperties_DefaultsTheVersionConstantsToTheVersionProperties()
    {
        var (succeeded, project) = Build(string.Empty, Version, ["InitializeInnoSetupProperties"]);
        await Assert.That(succeeded).IsTrue();
        var state = await Assert.That(project).IsNotNull();
        var constants = state.GetItems("InnoSetupConstant").ToDictionary(static item => item.EvaluatedInclude);
        await Assert.That(constants["APP_VERSION"].GetMetadataValue("Value")).IsEqualTo(VersionPrefix);
        await Assert.That(constants["APP_SEMANTIC_VERSION"].GetMetadataValue("Value")).IsEqualTo(Version);
    }

    private static (bool Succeeded, Dictionary<string, ProjectItemInstance> Items) Run(
        string items,
        string version = Version)
    {
        var (succeeded, project) = Build(items, version, ["InitializeInnoSetupMetadata", "CompleteInnoSetupMetadata"]);
        var innoSetups = project?.GetItems("InnoSetup") ?? [];
        return (succeeded, innoSetups.ToDictionary(static item => item.EvaluatedInclude));
    }

    private static (bool Succeeded, ProjectInstance? Project) Build(string items, string version, string[] targets)
    {
        using var home = new TempHome();
        var artifactsDirectory = home.GetFullPath("artifacts") + Path.DirectorySeparatorChar;
        var projectPath = home.GetFullPath("Test.proj");
        var projectText = $"""
            <Project>
              <PropertyGroup>
                <ArtifactsDirectory>{artifactsDirectory}</ArtifactsDirectory>
                <Configuration>Release</Configuration>
                <AppShortName>{AppShortName}</AppShortName>
                <VersionPrefix>{VersionPrefix}</VersionPrefix>
                <InformationalVersion>{version}</InformationalVersion>
              </PropertyGroup>
              <ItemGroup>
                {items}
              </ItemGroup>
              <Import Project="{GetRealTargetsPath()}" />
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
        var result = BuildManager.DefaultBuildManager.Build(parameters, request);
        return (result.OverallResult == BuildResultCode.Success, result.ProjectStateAfterBuild);
    }

    private static string GetRealTargetsPath()
        => typeof(InnoSetupTargetsTests).Assembly.GetMetadata("RealAlternatePackInnoSetupTargetsPath");
}
