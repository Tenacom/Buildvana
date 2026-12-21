// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using Buildvana.Core.Testing;
using Buildvana.Tool.Utilities;

internal sealed class MsBuildPackageItemEditorTests
{
    private const string FileName = "Directory.Packages.props";

    [Test]
    public async Task ReadItems_FindsAttributeFormItems_InDocumentOrder()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="1.0.0" />
                <PackageVersion Include="Beta" Version="2.0.0-preview.3" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items).IsEquivalentTo([
            new MsBuildPackageItem("PackageVersion", "Alpha", "1.0.0"),
            new MsBuildPackageItem("PackageVersion", "Beta", "2.0.0-preview.3"),
        ]);
    }

    // dotnet package preserves reversed attribute order, so files it wrote must stay readable.
    [Test]
    public async Task ReadItems_FindsItems_RegardlessOfAttributeOrder()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Version="1.2.3" Include="Alpha" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items).IsEquivalentTo([new MsBuildPackageItem("PackageVersion", "Alpha", "1.2.3")]);
    }

    [Test]
    public async Task ReadItems_FindsItems_WithSingleQuotedAttributes()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include='Alpha' Version='1.2.3' />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items).IsEquivalentTo([new MsBuildPackageItem("PackageVersion", "Alpha", "1.2.3")]);
    }

    [Test]
    public async Task ReadItems_FindsVersionChildElements()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha">
                  <Version>1.2.3</Version>
                </PackageVersion>
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items).IsEquivalentTo([new MsBuildPackageItem("PackageVersion", "Alpha", "1.2.3")]);
    }

    [Test]
    public async Task ReadItems_PrefersTheVersionAttribute_OverAVersionChildElement()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="1.0.0">
                  <Version>9.9.9</Version>
                </PackageVersion>
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items).IsEquivalentTo([new MsBuildPackageItem("PackageVersion", "Alpha", "1.0.0")]);
    }

    // A Version child that holds markup states no version text, and yields no item.
    [Test]
    public async Task ReadItems_IgnoresAVersionChildContainingMarkup()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha">
                  <Version>1.0.0<!-- pinned --></Version>
                </PackageVersion>
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items.Count).IsEqualTo(0);
    }

    // Update-form items are invisible by design: whoever manages references through Update items manages
    // their versions too.
    [Test]
    public async Task ReadItems_IgnoresUpdateFormItems()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageReference Update="Alpha" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageReference"]);

        await Assert.That(items.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ReadItems_IgnoresItemsWithoutAVersion()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageReference Include="Alpha" />
                <PackageReference Include="Beta">
                  <PrivateAssets>all</PrivateAssets>
                </PackageReference>
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageReference"]);

        await Assert.That(items.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ReadItems_IgnoresCommentedOutItems()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <!-- <PackageVersion Include="Alpha" Version="1.0.0" /> -->
                <PackageVersion Include="Beta" Version="2.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items).IsEquivalentTo([new MsBuildPackageItem("PackageVersion", "Beta", "2.0.0")]);
    }

    [Test]
    public async Task ReadItems_IgnoresItemsInsideACdataSection()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <![CDATA[ <PackageVersion Include="Alpha" Version="1.0.0" /> ]]>
                <PackageVersion Include="Beta" Version="2.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items).IsEquivalentTo([new MsBuildPackageItem("PackageVersion", "Beta", "2.0.0")]);
    }

    [Test]
    public async Task ReadItems_IgnoresItemsInsideAProcessingInstruction()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <?pi <PackageVersion Include="Alpha" Version="1.0.0" /> ?>
                <PackageVersion Include="Beta" Version="2.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items).IsEquivalentTo([new MsBuildPackageItem("PackageVersion", "Beta", "2.0.0")]);
    }

    [Test]
    public async Task ReadItems_ReadsOnlyTheWantedItemTypes()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <GlobalPackageReference Include="Alpha" Version="1.0.0" />
                <PackageVersion Include="Beta" Version="2.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["GlobalPackageReference"]);

        await Assert.That(items).IsEquivalentTo([new MsBuildPackageItem("GlobalPackageReference", "Alpha", "1.0.0")]);
    }

    // MSBuild compares item types without regard to case, and so does the editor.
    // The item keeps the spelling of the file.
    [Test]
    public async Task ReadItems_MatchesItemTypesCaseInsensitively()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <packageVERSION Include="Alpha" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items).IsEquivalentTo([new MsBuildPackageItem("packageVERSION", "Alpha", "1.0.0")]);
    }

    // XML allows a raw '>' in a quoted attribute value, and an MSBuild condition may hold one.
    // A scanner that searched for the closing '>' of the tag would stop inside the condition.
    [Test]
    public async Task ReadItems_ParsesAConditionContainingAGreaterThanSign()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Condition="'$(N)' > '1'" Include="Alpha" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items).IsEquivalentTo([new MsBuildPackageItem("PackageVersion", "Alpha", "1.0.0")]);
    }

    [Test]
    public async Task ReadItems_ReturnsPropertyReferenceVersionsVerbatim()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="$(AlphaVersion)" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items).IsEquivalentTo([new MsBuildPackageItem("PackageVersion", "Alpha", "$(AlphaVersion)")]);
    }

    // Two declarations of one id, such as one per target framework, are two items.
    [Test]
    public async Task ReadItems_ReturnsEveryDeclarationOfAnId()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Condition="'$(TargetFramework)' == 'net10.0'" Include="Alpha" Version="2.0.0" />
                <PackageVersion Condition="'$(TargetFramework)' == 'netstandard2.0'" Include="Alpha" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items).IsEquivalentTo([
            new MsBuildPackageItem("PackageVersion", "Alpha", "2.0.0"),
            new MsBuildPackageItem("PackageVersion", "Alpha", "1.0.0"),
        ]);
    }

    // Malformed content throws nothing, and the scan skips what it cannot parse.
    // The quote without its pair hides the rest of the file, so the scan finds only the item before it.
    [Test]
    public async Task ReadItems_ToleratesMalformedContent()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="1.0.0" />
                <PackageVersion Include="Broken Version=
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var items = MsBuildPackageItemEditor.ReadItems(path, ["PackageVersion"]);

        await Assert.That(items).IsEquivalentTo([new MsBuildPackageItem("PackageVersion", "Alpha", "1.0.0")]);
    }

    [Test]
    public async Task RewriteVersions_SplicesOnlyTheVersions()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <!-- Centrally managed versions. -->
              <ItemGroup Label="Run-time dependencies">
                <PackageVersion Include="Alpha" Version="1.0.0" />
                <PackageVersion Version='2.0.0' Include='Beta' Condition="'$(N)' > '1'" />
                <!-- <PackageVersion Include="Gamma" Version="9.9.9" /> -->
                <PackageVersion Include="Delta">
                  <Version>3.0.0</Version>
                </PackageVersion>
                <PackageVersion Include="Epsilon" Version="$(EpsilonVersion)" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);
        var newVersions = new Dictionary<string, string> {
            ["Alpha"] = "1.0.1",
            ["Beta"] = "2.0.1",
            ["Gamma"] = "9.9.10",
            ["Delta"] = "3.0.1",
        };

        var changed = MsBuildPackageItemEditor.RewriteVersions(path, ["PackageVersion"], p => newVersions.GetValueOrDefault(p.Id));

        await Assert.That(changed).IsTrue();
        await Assert.That(home.ReadFile(FileName)).IsEqualTo("""
            <Project>
              <!-- Centrally managed versions. -->
              <ItemGroup Label="Run-time dependencies">
                <PackageVersion Include="Alpha" Version="1.0.1" />
                <PackageVersion Version='2.0.1' Include='Beta' Condition="'$(N)' > '1'" />
                <!-- <PackageVersion Include="Gamma" Version="9.9.9" /> -->
                <PackageVersion Include="Delta">
                  <Version>3.0.1</Version>
                </PackageVersion>
                <PackageVersion Include="Epsilon" Version="$(EpsilonVersion)" />
              </ItemGroup>
            </Project>
            """);
    }

    [Test]
    public async Task RewriteVersions_RewritesEveryDeclarationOfAnId()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Condition="'$(TargetFramework)' == 'net10.0'" Include="Alpha" Version="2.0.0" />
                <PackageVersion Condition="'$(TargetFramework)' == 'netstandard2.0'" Include="Alpha" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var changed = MsBuildPackageItemEditor.RewriteVersions(path, ["PackageVersion"], _ => "3.0.0");

        await Assert.That(changed).IsTrue();
        await Assert.That(home.ReadFile(FileName)).IsEqualTo("""
            <Project>
              <ItemGroup>
                <PackageVersion Condition="'$(TargetFramework)' == 'net10.0'" Include="Alpha" Version="3.0.0" />
                <PackageVersion Condition="'$(TargetFramework)' == 'netstandard2.0'" Include="Alpha" Version="3.0.0" />
              </ItemGroup>
            </Project>
            """);
    }

    [Test]
    [Arguments(null)]
    [Arguments("1.0.0")]
    public async Task RewriteVersions_LeavesTheFileAlone_WhenNothingChanges(string? newVersionText)
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var changed = MsBuildPackageItemEditor.RewriteVersions(path, ["PackageVersion"], _ => newVersionText);

        await Assert.That(changed).IsFalse();
        await Assert.That(home.ReadFile(FileName)).IsEqualTo(content);
    }

    [Test]
    public async Task RewriteVersions_PreservesCrlfLineEndings()
    {
        using var home = new TempHome();
        var path = Path.Combine(home.RootPath, FileName);
        const string content = "<Project>\r\n  <PackageVersion Include=\"Alpha\" Version=\"1.0.0\" />\r\n</Project>\r\n";
        const string expected = "<Project>\r\n  <PackageVersion Include=\"Alpha\" Version=\"1.0.1\" />\r\n</Project>\r\n";
        await File.WriteAllTextAsync(path, content).ConfigureAwait(false);

        var changed = MsBuildPackageItemEditor.RewriteVersions(path, ["PackageVersion"], _ => "1.0.1");

        await Assert.That(changed).IsTrue();
        var rewritten = await File.ReadAllTextAsync(path).ConfigureAwait(false);
        await Assert.That(rewritten).IsEqualTo(expected);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task RewriteVersions_PreservesTheByteOrderMark(bool hasByteOrderMark)
    {
        using var home = new TempHome();
        var path = Path.Combine(home.RootPath, FileName);
        const string content = """
            <Project>
              <PackageVersion Include="Alpha" Version="1.0.0" />
            </Project>
            """;
        var contentBytes = Encoding.UTF8.GetBytes(content);
        await File.WriteAllBytesAsync(path, hasByteOrderMark ? [0xEF, 0xBB, 0xBF, .. contentBytes] : contentBytes).ConfigureAwait(false);

        var changed = MsBuildPackageItemEditor.RewriteVersions(path, ["PackageVersion"], _ => "1.0.1");

        await Assert.That(changed).IsTrue();
        var rewrittenBytes = await File.ReadAllBytesAsync(path).ConfigureAwait(false);
        var hasMark = rewrittenBytes is [0xEF, 0xBB, 0xBF, ..];
        await Assert.That(hasMark).IsEqualTo(hasByteOrderMark);
    }

    // The removed element takes its indentation and its line ending with it. The item group it leaves empty
    // stays: nothing beyond the removal is reformatted.
    [Test]
    public async Task RemoveItems_RemovesAnAttributeFormItem_WithItsWholeLine()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """;
        const string expected = """
            <Project>
              <ItemGroup>
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var changed = MsBuildPackageItemEditor.RemoveItems(path, ["PackageVersion"], static item => item.Id == "Alpha");

        await Assert.That(changed).IsTrue();
        await Assert.That(home.ReadFile(FileName)).IsEqualTo(expected);
    }

    [Test]
    public async Task RemoveItems_RemovesAnItemStatedWithAVersionChildElement()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha">
                  <Version>1.0.0</Version>
                </PackageVersion>
                <PackageVersion Include="Beta" Version="2.0.0" />
              </ItemGroup>
            </Project>
            """;
        const string expected = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Beta" Version="2.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var changed = MsBuildPackageItemEditor.RemoveItems(path, ["PackageVersion"], static item => item.Id == "Alpha");

        await Assert.That(changed).IsTrue();
        await Assert.That(home.ReadFile(FileName)).IsEqualTo(expected);
    }

    [Test]
    public async Task RemoveItems_RemovesAnItemWithAnEndTagOfItsOwn()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="1.0.0"></PackageVersion>
                <PackageVersion Include="Beta" Version="2.0.0" />
              </ItemGroup>
            </Project>
            """;
        const string expected = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Beta" Version="2.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var changed = MsBuildPackageItemEditor.RemoveItems(path, ["PackageVersion"], static item => item.Id == "Alpha");

        await Assert.That(changed).IsTrue();
        await Assert.That(home.ReadFile(FileName)).IsEqualTo(expected);
    }

    // What shares the element's line is not this editor's to move, so only the element goes.
    [Test]
    public async Task RemoveItems_RemovesAnElementSharingItsLine_AndLeavesTheRest()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="1.0.0" /> <!-- keep this -->
              </ItemGroup>
            </Project>
            """;
        const string expected = """
            <Project>
              <ItemGroup>
                 <!-- keep this -->
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var changed = MsBuildPackageItemEditor.RemoveItems(path, ["PackageVersion"], static item => item.Id == "Alpha");

        await Assert.That(changed).IsTrue();
        await Assert.That(home.ReadFile(FileName)).IsEqualTo(expected);
    }

    // Two declarations with different target framework conditions are two items.
    // A caller that names both removes both.
    [Test]
    public async Task RemoveItems_RemovesEveryDeclarationTheCallerNames()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="1.0.0" Condition="'$(TargetFramework)' == 'net9.0'" />
                <PackageVersion Include="Alpha" Version="2.0.0" Condition="'$(TargetFramework)' == 'net10.0'" />
              </ItemGroup>
            </Project>
            """;
        const string expected = """
            <Project>
              <ItemGroup>
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var changed = MsBuildPackageItemEditor.RemoveItems(path, ["PackageVersion"], static item => item.Id == "Alpha");

        await Assert.That(changed).IsTrue();
        await Assert.That(home.ReadFile(FileName)).IsEqualTo(expected);
    }

    // MSBuild rejects an item element nested in another, but the scan finds both.
    // The nested element goes with the element around it, and nothing after that element goes.
    [Test]
    public async Task RemoveItems_RemovesAnItemNestedInARemovedItem_AndLeavesWhatFollows()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="1.0.0">
                  <PackageVersion Include="Beta" Version="2.0.0" />
                </PackageVersion>
                <PackageVersion Include="Gamma" Version="3.0.0" />
              </ItemGroup>
            </Project>
            """;
        const string expected = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Gamma" Version="3.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var changed = MsBuildPackageItemEditor.RemoveItems(path, ["PackageVersion"], static item => item.Id is "Alpha" or "Beta");

        await Assert.That(changed).IsTrue();
        await Assert.That(home.ReadFile(FileName)).IsEqualTo(expected);
    }

    [Test]
    public async Task RemoveItems_RemovesANestedItem_AndLeavesTheItemAroundIt()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="1.0.0">
                  <PackageVersion Include="Beta" Version="2.0.0" />
                </PackageVersion>
              </ItemGroup>
            </Project>
            """;
        const string expected = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="1.0.0">
                </PackageVersion>
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var changed = MsBuildPackageItemEditor.RemoveItems(path, ["PackageVersion"], static item => item.Id == "Beta");

        await Assert.That(changed).IsTrue();
        await Assert.That(home.ReadFile(FileName)).IsEqualTo(expected);
    }

    // The second element starts where the first one ends, so it is not nested in the first.
    [Test]
    public async Task RemoveItems_RemovesAnItemThatStartsWhereARemovedItemEnds()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="1.0"></PackageVersion><PackageVersion Include="Beta" Version="2.0" /><!-- keep -->
              </ItemGroup>
            </Project>
            """;
        const string expected = """
            <Project>
              <ItemGroup>
                <!-- keep -->
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var changed = MsBuildPackageItemEditor.RemoveItems(path, ["PackageVersion"], static _ => true);

        await Assert.That(changed).IsTrue();
        await Assert.That(home.ReadFile(FileName)).IsEqualTo(expected);
    }

    [Test]
    public async Task RemoveItems_LeavesCommentedOutItemsAlone()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <!-- <PackageVersion Include="Alpha" Version="1.0.0" /> -->
                <PackageVersion Include="Beta" Version="2.0.0" />
              </ItemGroup>
            </Project>
            """;
        const string expected = """
            <Project>
              <ItemGroup>
                <!-- <PackageVersion Include="Alpha" Version="1.0.0" /> -->
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var changed = MsBuildPackageItemEditor.RemoveItems(path, ["PackageVersion"], static item => item.Id == "Beta");

        await Assert.That(changed).IsTrue();
        await Assert.That(home.ReadFile(FileName)).IsEqualTo(expected);
    }

    [Test]
    public async Task RemoveItems_WithNothingToRemove_LeavesTheFileAlone()
    {
        using var home = new TempHome();
        const string content = """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Alpha" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """;
        var path = WriteFile(home, content);

        var changed = MsBuildPackageItemEditor.RemoveItems(path, ["PackageVersion"], static _ => false);

        await Assert.That(changed).IsFalse();
        await Assert.That(home.ReadFile(FileName)).IsEqualTo(content);
    }

    [Test]
    public async Task RemoveItems_PreservesCrlfLineEndings()
    {
        using var home = new TempHome();
        var path = Path.Combine(home.RootPath, FileName);
        const string content = "<Project>\r\n  <PackageVersion Include=\"Alpha\" Version=\"1.0.0\" />\r\n"
            + "  <PackageVersion Include=\"Beta\" Version=\"2.0.0\" />\r\n</Project>\r\n";

        const string expected = "<Project>\r\n  <PackageVersion Include=\"Beta\" Version=\"2.0.0\" />\r\n</Project>\r\n";
        await File.WriteAllTextAsync(path, content).ConfigureAwait(false);

        var changed = MsBuildPackageItemEditor.RemoveItems(path, ["PackageVersion"], static item => item.Id == "Alpha");

        await Assert.That(changed).IsTrue();
        var rewritten = await File.ReadAllTextAsync(path).ConfigureAwait(false);
        await Assert.That(rewritten).IsEqualTo(expected);
    }

    private static string WriteFile(TempHome home, string content)
    {
        home.WriteFile(FileName, content);
        return Path.Combine(home.RootPath, FileName);
    }
}
