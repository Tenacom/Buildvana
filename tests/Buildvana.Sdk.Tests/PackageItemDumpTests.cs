// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

// One MSBuild build manager serves the whole process, so target tests run one at a time.
[NotInParallel]
internal sealed class PackageItemDumpTests
{
    [Test]
    public async Task Dump_StatesTheItemsAndTheEvaluationTheyComeFrom()
    {
        using var fixture = new PackageItemDumpFixture();
        var dump = fixture.DumpPackageItems(
            """
              <PropertyGroup>
                <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
              </PropertyGroup>
              <ItemGroup>
                <PackageVersion Include="Serilog" Version="4.0.0" UpdatePolicy="patch-" />
                <GlobalPackageReference Include="Nerdbank.GitVersioning" Version="3.6.0" />
                <PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
              </ItemGroup>
            """).Single();

        await Assert.That(dump.ProjectFullPath).IsEqualTo(Path.Combine(fixture.ProjectDirectory, "Test.proj"));
        await Assert.That(dump.TargetFramework).IsNull();
        await Assert.That(dump.ManagePackageVersionsCentrally).IsTrue();
        var items = string.Join(",", dump.Items.Select(static i => i.ItemType + ":" + i.Id + ":" + i.Version));
        await Assert.That(items).IsEqualTo(
            "PackageVersion:Serilog:4.0.0,"
            + "GlobalPackageReference:Nerdbank.GitVersioning:3.6.0,"
            + "PackageReference:Newtonsoft.Json:13.0.3");
        await Assert.That(dump.Items[0].UpdatePolicy).IsEqualTo("patch-");
    }

    [Test]
    public async Task Dump_NamesTheFileThatDeclaresEachItem()
    {
        using var fixture = new PackageItemDumpFixture();
        const string content = """
                               <Project>
                                 <ItemGroup>
                                   <PackageVersion Include="Serilog" Version="4.0.0" />
                                 </ItemGroup>
                               </Project>
                               """;
        var declaringFile = fixture.WriteFile("Packages.props", content);
        var dump = fixture.DumpPackageItems("""  <Import Project="Packages.props" />""").Single();
        await Assert.That(dump.Items.Single().DefiningProjectFullPath).IsEqualTo(declaringFile);
    }

    [Test]
    public async Task Dump_OfAMultiTargetingProject_HasOneDumpPerTargetFramework()
    {
        using var fixture = new PackageItemDumpFixture();
        var dumps = fixture.DumpPackageItems(
            """
              <PropertyGroup>
                <TargetFrameworks>net9.0;net10.0</TargetFrameworks>
              </PropertyGroup>
              <ItemGroup>
                <PackageVersion Include="Serilog" Version="4.0.0" />
                <PackageVersion Include="System.Text.Json" Version="10.0.0" Condition="'$(TargetFramework)' == 'net10.0'" />
              </ItemGroup>
            """);

        await Assert.That(dumps.Count).IsEqualTo(2);
        await Assert.That(dumps[0].TargetFramework).IsEqualTo("net10.0");
        await Assert.That(dumps[1].TargetFramework).IsEqualTo("net9.0");
        await Assert.That(dumps[0].Items.Count).IsEqualTo(2);
        await Assert.That(dumps[1].Items.Single().Id).IsEqualTo("Serilog");
    }

    // MSBuild does not trim a metadatum stated as a child element, so the evaluated value keeps the white space
    // of the element. The readers of bv trim the value for this reason.
    [Test]
    public async Task Dump_OfAMetadatumStatedAsAChildElement_KeepsItsWhitespace()
    {
        using var fixture = new PackageItemDumpFixture();
        var dump = fixture.DumpPackageItems(
            """
              <ItemGroup>
                <PackageVersion Include="Serilog">
                  <Version>
                    4.0.0
                  </Version>
                </PackageVersion>
              </ItemGroup>
            """).Single();

        var version = dump.Items.Single().Version;
        await Assert.That(version).IsNotEqualTo("4.0.0");
        await Assert.That(version?.Trim()).IsEqualTo("4.0.0");
    }

    // OverrideLifecycle reads the dependency graph from the project assets file, and filters advisories by the
    // audit level. Both values come from the evaluation, so bv also follows a project that redirects its
    // intermediate output.
    [Test]
    public async Task Dump_StatesTheAssetsFileAndTheAuditLevelOfTheEvaluation()
    {
        using var fixture = new PackageItemDumpFixture();
        var dump = fixture.DumpPackageItems(
            """
              <PropertyGroup>
                <ProjectAssetsFile>$(MSBuildProjectDirectory)/artifacts/obj/project.assets.json</ProjectAssetsFile>
                <NuGetAuditLevel>moderate</NuGetAuditLevel>
              </PropertyGroup>
            """).Single();

        // The separators are the ones the property states, on both platforms: MSBuild normalizes a path in
        // an import or an item, never in a property value.
        await Assert.That(dump.ProjectAssetsFile).IsEqualTo(fixture.ProjectDirectory + "/artifacts/obj/project.assets.json");
        await Assert.That(dump.NuGetAuditLevel).IsEqualTo("moderate");
    }

    [Test]
    public async Task Dump_StatesAnImplicitlyDefinedReferenceLikeAnyOther()
    {
        using var fixture = new PackageItemDumpFixture();
        var dump = fixture.DumpPackageItems(
            """
              <ItemGroup>
                <PackageReference Include="Serilog" Version="4.0.0" IsImplicitlyDefined="true" />
              </ItemGroup>
            """).Single();

        await Assert.That(dump.Items.Single().IsImplicitlyDefined).IsTrue();
    }
}
