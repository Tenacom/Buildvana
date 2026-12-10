// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core;
using Buildvana.Core.Json;
using Buildvana.Core.Testing;
using Buildvana.Tool.Services.Dependencies;

internal sealed class ToolDeclarationReaderTests
{
    [Test]
    public async Task Read_WithNoManifest_ReadsNothing()
    {
        using var home = new TempHome();
        await Assert.That(CreateReader(home).Read()).IsEmpty();
    }

    [Test]
    public async Task Read_StatesEveryToolTheManifestHas()
    {
        const string content = """
                               {
                                 "version": 1,
                                 "isRoot": true,
                                 "tools": {
                                   "dotnet-format": { "version": "5.1.250801", "commands": ["dotnet-format"] },
                                   "ngbv": { "version": "0.5.1", "commands": ["ngbv"] }
                                 }
                               }
                               """;
        using var home = new TempHome();
        Write(home, content);
        var declarations = CreateReader(home).Read();
        await Assert.That(declarations.Select(static declaration => declaration.Id + " " + declaration.VersionText))
            .IsEquivalentTo(["dotnet-format 5.1.250801", "ngbv 0.5.1"]);
        await Assert.That(declarations[0].Scope).IsEqualTo(DependencyScope.Tools);
        await Assert.That(declarations[0].DeclaringFile).IsEqualTo("dotnet-tools.json");
    }

    // A manifest in a subdirectory is a file the repository owns, and its pins belong to it, the way the
    // packages scope reads every project file. The repository walk yields docs/ before the root file.
    [Test]
    public async Task Read_StatesTheDeclarationsOfEveryManifestUnderTheHomeDirectory()
    {
        using var home = new TempHome();
        home.WriteFile("dotnet-tools.json", """{ "tools": { "ngbv": { "version": "0.5.1" } } }""");
        home.WriteFile("docs/dotnet-tools.json", """{ "tools": { "docfx": { "version": "2.78.3" } } }""");
        var declarations = CreateReader(home).Read();
        await Assert.That(declarations.Select(static declaration => declaration.Id + " " + declaration.DeclaringFile))
            .IsEquivalentTo(["docfx docs/dotnet-tools.json", "ngbv dotnet-tools.json"]);
    }

    // Build debris and ignored directories are not the repository's: a manifest there is nobody's pin.
    [Test]
    public async Task Read_LeavesIgnoredDirectoriesAlone()
    {
        using var home = new TempHome();
        home.WriteFile(".gitignore", "/scratch/\n");
        home.WriteFile("bin/dotnet-tools.json", """{ "tools": { "ngbv": { "version": "0.5.1" } } }""");
        home.WriteFile("scratch/dotnet-tools.json", """{ "tools": { "ngbv": { "version": "0.5.1" } } }""");
        await Assert.That(CreateReader(home).Read()).IsEmpty();
    }

    // A subdirectory with a home marker is the home directory of another repository, such as a sample or a
    // Git submodule: a run of bv there manages its manifest.
    [Test]
    [Arguments("buildvana.jsonc")]
    [Arguments(".git")]
    [Arguments(".git/HEAD")]
    public async Task Read_LeavesNestedHomeDirectoriesAlone(string marker)
    {
        using var home = new TempHome();
        home.WriteFile("dotnet-tools.json", """{ "tools": { "ngbv": { "version": "0.5.1" } } }""");
        home.WriteFile($"samples/MyProduct/{marker}", "{}");
        home.WriteFile("samples/MyProduct/dotnet-tools.json", """{ "tools": { "bv": { "version": "2.2.6-preview" } } }""");
        home.WriteFile("samples/MyProduct/docs/dotnet-tools.json", """{ "tools": { "docfx": { "version": "2.78.3" } } }""");
        var declarations = CreateReader(home).Read();
        await Assert.That(declarations.Select(static declaration => declaration.Id + " " + declaration.DeclaringFile))
            .IsEquivalentTo(["ngbv dotnet-tools.json"]);
    }

    // The .NET SDK before version 10 created the manifest under .config, and the dotnet CLI still reads it
    // there. bv does not, and says so instead of managing a file the CLI would write into.
    [Test]
    public async Task Read_WithAManifestUnderDotConfig_NamesEachOneAndItsMove()
    {
        using var home = new TempHome();
        home.WriteFile(".config/dotnet-tools.json", """{ "tools": { } }""");
        home.WriteFile("docs/.config/dotnet-tools.json", """{ "tools": { } }""");

        // ReSharper disable once AccessToDisposedClosure // the assertion invokes the delegate before returning
        var exception = Assert.Throws<BuildFailedException>(() => CreateReader(home).Read());

        await Assert.That(exception.Message).Contains("git mv .config/dotnet-tools.json dotnet-tools.json");
        await Assert.That(exception.Message).Contains("git mv docs/.config/dotnet-tools.json docs/dotnet-tools.json");
    }

    // Where the destination exists, a move would fail on it, and the dotnet CLI reads the two files as one
    // manifest: the message asks for a merge there, and names the move elsewhere.
    [Test]
    public async Task Read_WithAManifestUnderDotConfigNextToOne_NamesTheMerge()
    {
        using var home = new TempHome();
        home.WriteFile(".config/dotnet-tools.json", """{ "tools": { } }""");
        home.WriteFile("dotnet-tools.json", """{ "tools": { } }""");
        home.WriteFile("docs/.config/dotnet-tools.json", """{ "tools": { } }""");

        // ReSharper disable once AccessToDisposedClosure // the assertion invokes the delegate before returning
        var exception = Assert.Throws<BuildFailedException>(() => CreateReader(home).Read());

        await Assert.That(exception.Message)
            .Contains("merge the tools of .config/dotnet-tools.json into dotnet-tools.json, then delete .config/dotnet-tools.json");
        await Assert.That(exception.Message).Contains("git mv docs/.config/dotnet-tools.json docs/dotnet-tools.json");
    }

    // A manifest under .config is reported before any manifest is parsed, so a repository with both problems
    // hears about the move first.
    [Test]
    public async Task Read_WithAManifestUnderDotConfigAndAnUnparseableOne_NamesTheMove()
    {
        using var home = new TempHome();
        home.WriteFile("docs/.config/dotnet-tools.json", """{ "tools": { } }""");
        home.WriteFile("dotnet-tools.json", "{ not json");

        // ReSharper disable once AccessToDisposedClosure // the assertion invokes the delegate before returning
        await Assert.That(() => CreateReader(home).Read())
            .Throws<BuildFailedException>()
            .WithMessageContaining("git mv docs/.config/dotnet-tools.json docs/dotnet-tools.json", StringComparison.Ordinal);
    }

    // The bv entry of the home directory's manifest moves with the family, so bv dependencies never sees it.
    [Test]
    public async Task Read_LeavesTheFamilyToolOfTheHomeManifestOut()
    {
        const string content = """
                               {
                                 "tools": {
                                   "bv": { "version": "2.1.367-preview", "commands": ["bv"] },
                                   "ngbv": { "version": "0.5.1", "commands": ["ngbv"] }
                                 }
                               }
                               """;
        using var home = new TempHome();
        Write(home, content);
        await Assert.That(CreateReader(home).Read().Single().Id).IsEqualTo("ngbv");
    }

    // Delegation and bv self-update read the home directory's manifest alone, so a bv entry in any other
    // manifest is a tool pin like any other.
    [Test]
    public async Task Read_StatesTheFamilyToolOfASubdirectoryManifest()
    {
        using var home = new TempHome();
        home.WriteFile("dotnet-tools.json", """{ "tools": { "bv": { "version": "2.1.40-preview" } } }""");
        home.WriteFile("tools/dotnet-tools.json", """{ "tools": { "bv": { "version": "2.1.30-preview" } } }""");
        var declarations = CreateReader(home).Read();
        await Assert.That(declarations.Select(static declaration => declaration.Id + " " + declaration.DeclaringFile))
            .IsEquivalentTo(["bv tools/dotnet-tools.json"]);
    }

    [Test]
    [Arguments("{ }")]
    [Arguments("""{ "tools": { } }""")]
    [Arguments("""{ "tools": { "ngbv": { "commands": ["ngbv"] } } }""")]
    public async Task Read_WithNoUsableEntry_ReadsNothing(string content)
    {
        using var home = new TempHome();
        Write(home, content);
        await Assert.That(CreateReader(home).Read()).IsEmpty();
    }

    private static ToolDeclarationReader CreateReader(TempHome home) => new(home.Provider, new JsonHelper());

    private static void Write(TempHome home, string content) => home.WriteFile("dotnet-tools.json", content);
}
