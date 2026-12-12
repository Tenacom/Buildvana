// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Tool.Services.Solution;

internal sealed class SolutionDriverProjectTests
{
    private const string ProjectTargetName = "BV_DumpPackageItems";

    [Test]
    public async Task Create_StatesOneItemPerProject()
    {
        var project = SolutionDriverProject.Create([new(@"C:\repo\src\A\A.csproj"), new(@"C:\repo\src\B\B.csproj")], ProjectTargetName);
        await Assert.That(project).Contains("""<BV_SolutionProject Include="C:\repo\src\A\A.csproj" />""");
        await Assert.That(project).Contains("""<BV_SolutionProject Include="C:\repo\src\B\B.csproj" />""");
    }

    [Test]
    public async Task Create_WithATargetFramework_AsksTheProjectForThatTargetFramework()
    {
        var project = SolutionDriverProject.Create(
            [new(@"C:\repo\src\A\A.csproj", "net48"), new(@"C:\repo\src\A\A.csproj", "net10.0")],
            ProjectTargetName);
        await Assert.That(project)
            .Contains("""<BV_SolutionProject Include="C:\repo\src\A\A.csproj" AdditionalProperties="TargetFramework=net48" />""");
        await Assert.That(project)
            .Contains("""<BV_SolutionProject Include="C:\repo\src\A\A.csproj" AdditionalProperties="TargetFramework=net10.0" />""");
    }

    [Test]
    public async Task Create_AsksEachProjectForTheTarget()
    {
        var project = SolutionDriverProject.Create([new(@"C:\repo\src\A\A.csproj")], ProjectTargetName);
        await Assert.That(project).Contains($"""<Target Name="{SolutionDriverProject.TargetName}">""");
        await Assert.That(project).Contains(""""Targets="BV_DumpPackageItems"""");
    }

    // A project never reached by Buildvana SDK has no such target, and must not end the run.
    [Test]
    public async Task Create_SkipsAProjectWithoutTheTarget()
    {
        var project = SolutionDriverProject.Create([new(@"C:\repo\src\A\A.csproj")], ProjectTargetName);
        await Assert.That(project).Contains(""""SkipNonexistentTargets="true"""");
    }

    [Test]
    [Arguments(@"C:\repo\a;b\A.csproj", "a%3Bb")]
    [Arguments(@"C:\Program Files (x86)\A.csproj", "Program Files %28x86%29")]
    [Arguments(@"C:\repo\100%\A.csproj", "100%25")]
    [Arguments(@"C:\repo\$(x)\A.csproj", "%24%28x%29")]
    [Arguments(@"C:\repo\@list\A.csproj", "%40list")]
    [Arguments(@"C:\repo\a*b\A.csproj", "a%2Ab")]
    public async Task Create_EscapesWhatMsBuildWouldReadAsSyntax(string path, string expected)
    {
        await Assert.That(SolutionDriverProject.Create([new(path)], ProjectTargetName)).Contains(expected);
    }

    [Test]
    public async Task Create_EscapesWhatMsBuildWouldReadAsSyntax_InATargetFramework()
    {
        var project = SolutionDriverProject.Create([new(@"C:\repo\src\A\A.csproj", "net10.0;net48")], ProjectTargetName);
        await Assert.That(project).Contains("""AdditionalProperties="TargetFramework=net10.0%3Bnet48" """);
    }

    [Test]
    public async Task Create_EscapesWhatXmlWouldReadAsMarkup()
    {
        var project = SolutionDriverProject.Create([new(@"C:\repo\a&b\A.csproj")], ProjectTargetName);
        await Assert.That(project).Contains("a&amp;b");
    }
}
