// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Process;
using Buildvana.Core.Testing;
using Buildvana.Runtime;
using Buildvana.Tool.Services.Dependencies;

// The reader evaluates each of a group's files with `dotnet msbuild -getItem`, so the process runner is a
// fake here, scripted to answer with the JSON MSBuild would have written.
internal sealed class AdditionalGroupDeclarationReaderTests
{
    private const string GroupFile = "src/Sdk/PackageVersions.props";

    private const string GroupFileContent =
        """
        <Project>
          <ItemGroup>
            <BV_PackageVersion Include="StyleCop.Analyzers" Version="1.2.0-beta.556" UpdatePolicy="patch-" />
            <BV_PackageVersion Include="Tools.InnoSetup" Version="7.1.0" />
          </ItemGroup>
        </Project>
        """;

    [Test]
    public async Task ReadAsync_StatesTheDeclarationsOfEveryGroupFile()
    {
        using var home = new TempHome();
        home.WriteFile(GroupFile, GroupFileContent);
        var runner = Answer(home, ("StyleCop.Analyzers", "1.2.0-beta.556", "patch-"), ("Tools.InnoSetup", "7.1.0", null));
        var declarations = await ReadAsync(home, runner).ConfigureAwait(false);
        await Assert.That(declarations.Select(static declaration => declaration.Id + " " + declaration.VersionText))
            .IsEquivalentTo(["StyleCop.Analyzers 1.2.0-beta.556", "Tools.InnoSetup 7.1.0"]);
        await Assert.That(declarations[0].GroupCaption).IsEqualTo("SDK package injections");
        await Assert.That(declarations[0].ItemType).IsEqualTo("BV_PackageVersion");
        await Assert.That(declarations[0].MetadataPolicy).IsEqualTo("patch-");
        await Assert.That(declarations[0].DeclaringFile).IsEqualTo(GroupFile);
        await Assert.That(declarations[0].Management).IsEqualTo(VersionManagement.Managed);
    }

    [Test]
    public async Task ReadAsync_AsksMsBuildForTheGroupsItemName()
    {
        using var home = new TempHome();
        home.WriteFile(GroupFile, GroupFileContent);
        var runner = Answer(home, ("Tools.InnoSetup", "7.1.0", null));
        _ = await ReadAsync(home, runner).ConfigureAwait(false);
        var args = string.Join(" ", runner.Runs.Single().Args);
        await Assert.That(args).Contains("msbuild");
        await Assert.That(args).Contains("-getItem:BV_PackageVersion");
        await Assert.That(args).Contains("PackageVersions.props");
    }

    [Test]
    public async Task ReadAsync_WithNoGroup_EvaluatesNothing()
    {
        using var home = new TempHome();
        var runner = new FakeProcessRunner();
        var declarations = await new AdditionalGroupDeclarationReader(home.Provider, new BuildvanaConfig(), runner, NullReporter.Instance)
            .ReadAsync()
            .ConfigureAwait(false);
        await Assert.That(declarations).IsEmpty();
        await Assert.That(runner.Runs).IsEmpty();
    }

    // An item an import brought in from outside the group's glob belongs to whatever declares it.
    [Test]
    public async Task ReadAsync_LeavesOutAnItemDeclaredOutsideTheGlob()
    {
        using var home = new TempHome();
        home.WriteFile(GroupFile, GroupFileContent);
        var elsewhere = home.GetFullPath("src/Other/Imported.props");
        var runner = Answer([("Tools.InnoSetup", "7.1.0", null)], declaringFile: elsewhere);
        await Assert.That(await ReadAsync(home, runner).ConfigureAwait(false)).IsEmpty();
    }

    [Test]
    public async Task ReadAsync_LeavesTheFamilyOut()
    {
        using var home = new TempHome();
        home.WriteFile(GroupFile, GroupFileContent);
        var runner = Answer(home, ("Buildvana.Runtime", "2.1.0", null));
        await Assert.That(await ReadAsync(home, runner).ConfigureAwait(false)).IsEmpty();
    }

    // The file states the version through a property, so what evaluation produced is not what an update
    // could write back.
    [Test]
    public async Task ReadAsync_OfAVersionStatedThroughAProperty_IsIndirect()
    {
        const string content = """
                               <Project>
                                 <PropertyGroup>
                                   <InnoSetupVersion>7.1.0</InnoSetupVersion>
                                 </PropertyGroup>
                                 <ItemGroup>
                                   <BV_PackageVersion Include="Tools.InnoSetup" Version="$(InnoSetupVersion)" />
                                 </ItemGroup>
                               </Project>
                               """;

        using var home = new TempHome();
        home.WriteFile(GroupFile, content);
        var runner = Answer(home, ("Tools.InnoSetup", "7.1.0", null));
        var declarations = await ReadAsync(home, runner).ConfigureAwait(false);
        await Assert.That(declarations.Single().Management).IsEqualTo(VersionManagement.IndirectVersion);
    }

    [Test]
    public async Task ReadAsync_OfAVersionAppliedByAnUpdate_IsOfUnknownOrigin()
    {
        const string content = """
                               <Project>
                                 <ItemGroup>
                                   <BV_PackageVersion Include="Tools.InnoSetup" Version="7.1.0" />
                                   <BV_PackageVersion Update="Tools.InnoSetup" Version="7.0.0" />
                                 </ItemGroup>
                               </Project>
                               """;

        using var home = new TempHome();
        home.WriteFile(GroupFile, content);
        var runner = Answer(home, ("Tools.InnoSetup", "7.0.0", null));
        var declarations = await ReadAsync(home, runner).ConfigureAwait(false);
        await Assert.That(declarations.Single().Management).IsEqualTo(VersionManagement.UnknownOrigin);
    }

    // MSBuild carries the layout of a Version child element into the value it evaluates, and the group's
    // file states that same layout: the pin is as managed as one whose version is an attribute. The `\n` of
    // the evaluated version are JSON escapes, since the value below is written into MSBuild's JSON answer.
    [Test]
    public async Task ReadAsync_OfAVersionStatedAsAChildElement_IsManaged()
    {
        const string content = """
                               <Project>
                                 <ItemGroup>
                                   <BV_PackageVersion Include="Tools.InnoSetup">
                                     <Version>
                                       7.1.0
                                     </Version>
                                   </BV_PackageVersion>
                                 </ItemGroup>
                               </Project>
                               """;

        using var home = new TempHome();
        home.WriteFile(GroupFile, content);
        var runner = Answer(home, ("Tools.InnoSetup", @"\n      7.1.0\n    ", null));
        var declaration = (await ReadAsync(home, runner).ConfigureAwait(false)).Single();
        await Assert.That(declaration.Management).IsEqualTo(VersionManagement.Managed);
        await Assert.That(declaration.VersionText).IsEqualTo("7.1.0");
    }

    [Test]
    public async Task ReadAsync_WhenEvaluationFails_ReportsAFailedStep()
    {
        using var home = new TempHome();
        home.WriteFile(GroupFile, GroupFileContent);
        var runner = new FakeProcessRunner {
            OnRun = static (executable, _)
                => new ProcessResult(executable, 1, "error MSB4025: no.", string.Empty, TimeSpan.Zero),
        };

        var reader = CreateReader(home, runner);
        var exception = await Assert.That(async () => await reader.ReadAsync().ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");
        await Assert.That(exception.ExitCode).IsEqualTo(3);
    }

    private static Task<IReadOnlyList<VersionDeclaration>> ReadAsync(TempHome home, IProcessRunner runner)
        => CreateReader(home, runner).ReadAsync();

    private static AdditionalGroupDeclarationReader CreateReader(TempHome home, IProcessRunner runner)
    {
        var config = new BuildvanaConfig {
            Dependencies = new DependenciesConfig {
                AdditionalPackages = [
                    new AdditionalPackagesConfig {
                        Caption = "SDK package injections",
                        Files = "src/Sdk/PackageVersions.props",
                        Items = "BV_PackageVersion",
                        Policy = "minor",
                    },
                ],
            },
        };

        return new AdditionalGroupDeclarationReader(home.Provider, config, runner, NullReporter.Instance);
    }

    private static FakeProcessRunner Answer(TempHome home, params (string Id, string Version, string? Policy)[] items)
        => Answer(items, home.GetFullPath(GroupFile));

    private static FakeProcessRunner Answer(
        IReadOnlyList<(string Id, string Version, string? Policy)> items,
        string declaringFile)
    {
        var elements = items.Select(item => $$"""
                                              {
                                                "Identity": "{{item.Id}}",
                                                "Version": "{{item.Version}}",
                                                "UpdatePolicy": "{{item.Policy}}",
                                                "DefiningProjectFullPath": {{JsonPath(declaringFile)}}
                                              }
                                              """);

        var output = $$"""
                       { "Items": { "BV_PackageVersion": [ {{string.Join(",", elements)}} ] } }
                       """;

        return new FakeProcessRunner {
            OnRun = (executable, _) => new ProcessResult(executable, 0, output, string.Empty, TimeSpan.Zero),
        };
    }

    private static string JsonPath(string path) => "\"" + path.Replace(@"\", @"\\", StringComparison.Ordinal) + "\"";
}
