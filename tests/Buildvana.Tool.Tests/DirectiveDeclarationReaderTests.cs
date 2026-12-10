// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.Testing;
using Buildvana.Runtime;
using Buildvana.Tool.Services.Dependencies;

internal sealed class DirectiveDeclarationReaderTests
{
    private const string ToolApp = """
                                   #!/usr/bin/env dotnet
                                   #:package Serilog@4.0.0
                                   #:package Spectre.Console
                                   #:sdk Microsoft.Build.NoTargets@3.7.0
                                   #:sdk Microsoft.NET.Sdk

                                   Console.WriteLine("hello");
                                   """;

    [Test]
    public async Task Read_StatesOneDeclarationPerVersionedDirective()
    {
        using var home = new TempHome();
        home.WriteFile("tools/report.cs", ToolApp);
        var declarations = Read(home);
        await Assert.That(declarations.Select(static declaration => declaration.Scope + " " + declaration.Id + " " + declaration.VersionText))
            .IsEquivalentTo(["Packages Serilog 4.0.0", "Sdks Microsoft.Build.NoTargets 3.7.0"]);
        await Assert.That(declarations[0].DeclaringFile).IsEqualTo("tools/report.cs");
    }

    // A .cs file that no fileBasedApps pattern matches is a source file, and declares no version.
    [Test]
    public async Task Read_IgnoresAFileOutsideTheScope()
    {
        using var home = new TempHome();
        home.WriteFile("src/App/Program.cs", ToolApp);
        await Assert.That(Read(home)).IsEmpty();
    }

    [Test]
    public async Task Read_ReadsTheBuiltInHooksScope()
    {
        using var home = new TempHome();
        home.WriteFile(".buildvana/hooks/release/post-release.cs", ToolApp);
        var declarations = Read(home, new BuildvanaConfig());
        await Assert.That(declarations.Select(static declaration => declaration.Id)).Contains("Serilog");
    }

    // bv self-update moves the Buildvana packages, all at once.
    [Test]
    public async Task Read_LeavesAFamilyDirectiveOut()
    {
        using var home = new TempHome();
        home.WriteFile("tools/report.cs", "#:sdk Buildvana.Sdk@2.1.0\n#:package Buildvana.Runtime@2.1.0\n");
        await Assert.That(Read(home)).IsEmpty();
    }

    // A directive with nothing after its '@' declares an unmanaged version, so the report names the file.
    [Test]
    public async Task Read_StatesADirectiveWithAnEmptyVersionAsUnmanaged()
    {
        using var home = new TempHome();
        home.WriteFile("tools/report.cs", "#:package Serilog@\n");
        await Assert.That(Read(home).Single().Management).IsEqualTo(VersionManagement.UnreadableVersion);
    }

    // A #:package directive without a version resolves through central package management.
    // Its id is therefore a reference to a central version. A #:sdk directive references no package.
    [Test]
    public async Task Read_StatesAVersionlessPackageDirectiveAsAReference()
    {
        using var home = new TempHome();
        home.WriteFile("tools/report.cs", ToolApp);
        var read = ReadAll(home);
        await Assert.That(read.References).IsEquivalentTo(["Spectre.Console"]);
    }

    // Two apps may reference one package, and the reader names the package once.
    [Test]
    public async Task Read_NamesAReferencedPackageOnce()
    {
        using var home = new TempHome();
        home.WriteFile("tools/first.cs", "#:package Spectre.Console\n");
        home.WriteFile("tools/second.cs", "#:package spectre.console\n");
        var read = ReadAll(home);
        await Assert.That(read.References.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Read_IgnoresBuildOutput()
    {
        using var home = new TempHome();
        home.WriteFile("tools/obj/generated.cs", ToolApp);
        await Assert.That(Read(home)).IsEmpty();
    }

    private static IReadOnlyList<VersionDeclaration> Read(TempHome home, BuildvanaConfig? config = null)
        => ReadAll(home, config).Declarations;

    private static DirectiveDeclarations ReadAll(TempHome home, BuildvanaConfig? config = null)
        => new DirectiveDeclarationReader(home.Provider, config ?? new BuildvanaConfig { FileBasedApps = ["/tools/"] }).Read();
}
