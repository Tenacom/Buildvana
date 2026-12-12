// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.Testing;
using Microsoft.Build.Definition;
using Microsoft.Build.Evaluation;

// Evaluates the real Module.targets of the Testing module, imported from Directory.Build.targets,
// in a multi-targeting Microsoft.NET.Sdk project of a temporary home directory.
// The project sets IsTestProject and IsTestingPlatformApplication, as the build files of a test framework package do.
// BV_TestTargetFrameworks and TargetFramework are global properties, as on the command line of dotnet test
// and in its evaluation of an inner build.
// Evaluation-only: no targets are executed, so assertions are limited to properties and items.
internal sealed class TestingModuleTests
{
    [Test]
    public async Task Evaluate_NoTestTargetFrameworks_KeepsTheTestApplication()
    {
        using var home = new TempHome();
        var result = Evaluate(home, testTargetFrameworks: null, targetFramework: "net10.0");
        await Assert.That(result).IsEqualTo(("true", "true"));
    }

    [Test]
    [Arguments("net10.0", "net10.0")]
    [Arguments("net9.0;net10.0", "net10.0")]
    [Arguments("net9.0;net10.0", "net9.0")]
    [Arguments("NET10.0", "net10.0")]
    [Arguments("net10.0", "Net10.0")]
    public async Task Evaluate_TargetFrameworkInTheList_KeepsTheTestApplication(
        string testTargetFrameworks,
        string targetFramework)
    {
        using var home = new TempHome();
        var result = Evaluate(home, testTargetFrameworks, targetFramework);
        await Assert.That(result).IsEqualTo(("true", "true"));
    }

    [Test]
    [Arguments("net9.0", "net10.0")]
    [Arguments("net8.0;net9.0", "net10.0")]
    [Arguments("net10.0-windows", "net10.0")]
    [Arguments("net10.0", "net10.0-windows")]
    public async Task Evaluate_TargetFrameworkOutsideTheList_TurnsTheTestApplicationOff(
        string testTargetFrameworks,
        string targetFramework)
    {
        using var home = new TempHome();
        var result = Evaluate(home, testTargetFrameworks, targetFramework);
        await Assert.That(result).IsEqualTo(("false", "false"));
    }

    [Test]
    public async Task Evaluate_OuterBuild_KeepsTheTestApplication()
    {
        using var home = new TempHome();
        var result = Evaluate(home, testTargetFrameworks: "net9.0", targetFramework: null);
        await Assert.That(result).IsEqualTo(("true", "true"));
    }

    private static (string IsTestProject, string IsTestingPlatformApplication) Evaluate(
        TempHome home,
        string? testTargetFrameworks,
        string? targetFramework)
    {
        var targetsText = $"""
            <Project>
              <Import Project="{GetRealTargetsPath()}" />
            </Project>
            """;
        home.WriteFile("Directory.Build.targets", targetsText);
        const string projectText = """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFrameworks>net9.0;net10.0</TargetFrameworks>
                <OutputType>Exe</OutputType>
                <IsTestProject>true</IsTestProject>
                <IsTestingPlatformApplication>true</IsTestingPlatformApplication>
              </PropertyGroup>
            </Project>
            """;
        home.WriteFile("src/Test/Test.csproj", projectText);

        var globalProperties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (testTargetFrameworks is not null)
        {
            globalProperties["BV_TestTargetFrameworks"] = testTargetFrameworks;
        }

        if (targetFramework is not null)
        {
            globalProperties["TargetFramework"] = targetFramework;
        }

        using var collection = new ProjectCollection();
        var options = new ProjectOptions { ProjectCollection = collection, GlobalProperties = globalProperties };
        var project = Project.FromFile(home.GetFullPath("src/Test/Test.csproj"), options);
        return (project.GetPropertyValue("IsTestProject"), project.GetPropertyValue("IsTestingPlatformApplication"));
    }

    private static string GetRealTargetsPath()
        => typeof(TestingModuleTests).Assembly.GetMetadata("RealTestingModuleTargetsPath");
}
