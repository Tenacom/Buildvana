// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.Testing;
using Microsoft.Build.Evaluation;
using Microsoft.Build.Execution;
using Microsoft.Build.Framework;

// Runs the real Module.targets of the XmlDocumentation module against a project of a temporary home directory.
// The project stubs CoreCompile and GetBuildVersion, states the XML documentation file as the .NET SDK does, and declares
// the task itself, loaded in process.
// One MSBuild build manager serves the whole process, so target tests run one at a time.
[NotInParallel]
internal sealed class XmlDocumentationModuleTargetsTests
{
    private const string PagePath = "docs/01-guide.md";
    private const string PageUrl = "https://example.com/Site/guide.html";
    private const string SourcePath = "src/Type.cs";

    [Test]
    public async Task CoreCompile_WithDocumentationSite_PointsDocFileItemAtRewrittenFile()
    {
        using var home = CreateHome(withSite: true);
        var result = Run(home, isPrerelease: false);
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(result.DocFile).IsEqualTo(home.GetFullPath("obj/DocumentationLinks/Test.xml"));
        await Assert.That(result.DocFileContent).Contains($"href=\"{PageUrl}#usage\"");
        await Assert.That(result.FileWrites).Contains(home.GetFullPath("obj/Test.xml"));
    }

    [Test]
    public async Task CoreCompile_WithPrerelease_LinksPreviewPart()
    {
        using var home = CreateHome(withSite: true);
        var result = Run(home, isPrerelease: true);
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(result.DocFileContent).Contains("href=\"https://example.com/Site/preview/guide.html#usage\"");
    }

    [Test]
    public async Task CoreCompile_WithoutDocumentationSite_LeavesDocFileItemAlone()
    {
        using var home = CreateHome(withSite: false);
        var result = Run(home, isPrerelease: false);
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(result.DocFile).IsEqualTo("obj/Test.xml");
        await Assert.That(Directory.Exists(home.GetFullPath("obj/DocumentationLinks"))).IsFalse();
    }

    [Test]
    public async Task CoreCompile_WithPathToNoPage_ReportsPlaceInCompileItem()
    {
        using var home = CreateHome(withSite: true);
        File.Delete(home.GetFullPath(PagePath));
        var result = Run(home, isPrerelease: false);
        await Assert.That(result.Succeeded).IsFalse();
        var error = result.Errors.Single();
        await Assert.That((error.Code, error.File, error.LineNumber)).IsEqualTo(("BVSDK1801", home.GetFullPath(SourcePath), 1));
    }

    private static TempHome CreateHome(bool withSite)
    {
        var home = new TempHome();
        home.WriteFile(
            "obj/Test.xml",
            $"""
            <?xml version="1.0"?>
            <doc>
                <members>
                    <member name="T:Test.Type">
                        <seealso href="{PagePath}#usage">Usage</seealso>
                    </member>
                </members>
            </doc>
            """);
        home.WriteFile(
            SourcePath,
            $"""
            /// <seealso href="{PagePath}#usage">Usage</seealso>
            public class Type;
            """);

        if (!withSite)
        {
            return home;
        }

        home.WriteFile("docgen.json", """{ "site": { "url": "https://example.com", "basePath": "/Site/" }, "content": { "root": "docs" } }""");
        home.WriteFile(PagePath, "---\ntitle: Guide\n---\n\n## Usage\n");

        return home;
    }

    private static (
        bool Succeeded,
        string DocFile,
        string DocFileContent,
        IReadOnlyList<string> FileWrites,
        IReadOnlyList<BuildErrorEventArgs> Errors) Run(TempHome home, bool isPrerelease)
    {
        var tasksAssembly = Path.Combine(AppContext.BaseDirectory, "Buildvana.Sdk.Tasks.dll");
        var projectPath = home.GetFullPath("Test.proj");
        var projectText = $"""
            <Project>
              <PropertyGroup>
                <HomeDirectory>{home.RootPath}{Path.DirectorySeparatorChar}</HomeDirectory>
                <GenerateDocumentationFile>true</GenerateDocumentationFile>
                <IntermediateOutputPath>obj/</IntermediateOutputPath>
              </PropertyGroup>
              <ItemGroup>
                <DocFileItem Include="obj/Test.xml" />
                <Compile Include="{SourcePath}" />
              </ItemGroup>
              <UsingTask TaskName="RewriteDocumentationLinks" AssemblyFile="{tasksAssembly}" />
              <Import Project="{GetRealTargetsPath()}" />
              <Target Name="GetBuildVersion">
                <PropertyGroup>
                  <BV_IsPrerelease>{(isPrerelease ? "true" : "false")}</BV_IsPrerelease>
                </PropertyGroup>
              </Target>
              <Target Name="CoreCompile" />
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
            ["CoreCompile"],
            null,
            BuildRequestDataFlags.ProvideProjectStateAfterBuild);
        var result = BuildManager.DefaultBuildManager.Build(parameters, request);
        var state = result.ProjectStateAfterBuild;
        var docFile = state?.GetItems("DocFileItem").SingleOrDefault()?.EvaluatedInclude ?? string.Empty;
        List<string> fileWrites = state is null ? [] : [.. state.GetItems("FileWrites").Select(item => item.EvaluatedInclude)];
        var docFileContent = File.Exists(docFile) ? File.ReadAllText(docFile) : string.Empty;
        return (result.OverallResult == BuildResultCode.Success, docFile, docFileContent, fileWrites, logger.ErrorEvents);
    }

    private static string GetRealTargetsPath()
        => typeof(XmlDocumentationModuleTargetsTests).Assembly.GetMetadata("RealXmlDocumentationModuleTargetsPath");
}
