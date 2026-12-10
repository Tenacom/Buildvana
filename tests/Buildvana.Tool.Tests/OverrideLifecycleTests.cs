// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using Buildvana.Core;
using Buildvana.Core.Configuration;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Dependencies;
using Buildvana.Core.Testing;
using Buildvana.Runtime;
using Buildvana.Tool.Services.Dependencies;
using Buildvana.Tool.Services.Solution;
using Microsoft.VisualStudio.SolutionPersistence.Model;
using NuGet.Versioning;

internal sealed class OverrideLifecycleTests
{
    private const string ProjectPath = "src/Test/Test.csproj";
    private const string AssetsPath = "src/Test/obj/project.assets.json";
    private const string CentralFileName = "Directory.TransitiveOverrides.props";
    private const string CentralPinFileName = "Directory.Packages.props";
    private const string ProjectFileName = "src/Test/Test.TransitiveOverrides.props";
    private const string Vulnerable = "Newtonsoft.Json";

    [Test]
    public async Task RunAsync_WithNoFinding_WritesNoFileAndRestoresOnce()
    {
        using var home = NewHome(new AssetsFile().Resolves(Vulnerable, "13.0.3"));
        var restorer = new FakeDependencyRestorer();
        await RunAsync(home, restorer, new FakeVulnerabilityDataSource(), Versions()).ConfigureAwait(false);
        await Assert.That(File.Exists(home.GetFullPath(CentralFileName))).IsFalse();
        await Assert.That(restorer.Restores).IsEquivalentTo([(true, true)]);
    }

    // The central file states the version once, and the project's own file promotes the package to a
    // reference with no version of its own.
    [Test]
    public async Task RunAsync_WithAFinding_WritesTheVersionCentrallyAndPromotesIt()
    {
        using var home = NewHome(Finding("12.0.1"));
        var restorer = Lifting(home);
        await RunAsync(home, restorer, Advisories(), Versions()).ConfigureAwait(false);
        await Assert.That(home.ReadFile(CentralFileName)).Contains("""<PackageVersion Include="Newtonsoft.Json" Version="12.0.3" />""");
        await Assert.That(home.ReadFile(ProjectFileName))
            .Contains("""<PackageReference Include="Newtonsoft.Json" PrivateAssets="all" />""");
        await Assert.That(restorer.Restores).IsEquivalentTo([(true, true), (false, true)]);
    }

    [Test]
    public async Task RunAsync_ForAProjectManagingItsOwnVersions_WritesTheVersionInTheProjectsFile()
    {
        using var home = NewHome(Finding("12.0.1"));
        await RunAsync(home, Lifting(home), Advisories(), Versions(), managesCentrally: false).ConfigureAwait(false);
        await Assert.That(File.Exists(home.GetFullPath(CentralFileName))).IsFalse();
        await Assert.That(home.ReadFile(ProjectFileName))
            .Contains("""<PackageReference Include="Newtonsoft.Json" Version="12.0.3" PrivateAssets="all" />""");
    }

    // A package the repository pins safely gets no version of its own: the project catches up with a decision
    // the repository already made.
    [Test]
    public async Task RunAsync_WithACentralVersion_PromotesWithoutWritingAVersion()
    {
        using var home = NewHome(Finding("12.0.1"));
        await RunAsync(home, Lifting(home), Advisories(), Versions(), centralVersion: "12.0.3").ConfigureAwait(false);
        await Assert.That(File.Exists(home.GetFullPath(CentralFileName))).IsFalse();
        await Assert.That(home.ReadFile(ProjectFileName))
            .Contains("""<PackageReference Include="Newtonsoft.Json" PrivateAssets="all" />""");
    }

    // A pin the run removed is one the repository no longer states, whatever the evaluations say. The package
    // is then one nothing pins, and the sidecar files give it a version of its own.
    [Test]
    public async Task RunAsync_WithACentralVersionTheRunRemoved_WritesAVersionForThePackage()
    {
        using var home = NewHome(Finding("12.0.1"));
        await RunAsync(home, Lifting(home), Advisories(), Versions(), centralVersion: "12.0.3", removed: true).ConfigureAwait(false);
        await Assert.That(home.ReadFile(CentralFileName)).Contains("""<PackageVersion Include="Newtonsoft.Json" Version="12.0.3" />""");
    }

    // The evaluations were taken before the run wrote the pins, so a pin it moved is stated there at the
    // version it left behind. What the lifecycle judges is the version now in the file.
    [Test]
    public async Task RunAsync_WithACentralVersionTheRunMoved_JudgesTheVersionTheRunWrote()
    {
        using var home = NewHome(Finding("12.0.1"));
        await RunAsync(home, Lifting(home), Advisories(), Versions(), centralVersion: "12.0.2", movedTo: "12.0.3").ConfigureAwait(false);
        await Assert.That(File.Exists(home.GetFullPath(CentralFileName))).IsFalse();
        await Assert.That(home.ReadFile(ProjectFileName))
            .Contains("""<PackageReference Include="Newtonsoft.Json" PrivateAssets="all" />""");
    }

    // Two files may pin one package at one version, and each of them moves on its own. A move in a file this
    // project does not read says nothing about the pin it does read.
    [Test]
    public async Task RunAsync_WithACentralVersionAnotherFileMoved_JudgesTheVersionItsOwnFileStates()
    {
        using var home = NewHome(Finding("12.0.1"));
        var reporter = new CaptureReporter();
        await RunAsync(
            home,
            new FakeDependencyRestorer(),
            Advisories(),
            Versions(),
            centralVersion: "12.0.1",
            movedTo: "12.0.3",
            movedIn: "samples/Directory.Packages.props",
            reporter: reporter).ConfigureAwait(false);

        await Assert.That(File.Exists(home.GetFullPath(ProjectFileName))).IsFalse();
        var warning = reporter.Messages.Single(static message => message.Level == MessageLevel.Warning).Message;
        await Assert.That(warning).Contains("states 12.0.1 for it, which an advisory covers");
    }

    [Test]
    public async Task RunAsync_WithAFindingItCannotLift_WarnsAndWritesNothing()
    {
        using var home = NewHome(Finding("12.0.1"));
        var reporter = new CaptureReporter();
        var versions = new FakePackageVersionSource().Knows(Vulnerable, ["12.0.1"]);
        await RunAsync(home, new FakeDependencyRestorer(), Advisories(), versions, reporter: reporter).ConfigureAwait(false);
        await Assert.That(File.Exists(home.GetFullPath(CentralFileName))).IsFalse();
        var warnings = reporter.Messages
            .Where(static message => message.Level == MessageLevel.Warning)
            .Select(static message => message.Message);
        await Assert.That(warnings.Any(static warning => warning.Contains("no override can lift it", StringComparison.Ordinal))).IsTrue();
    }

    // Two advisories cover the package, and only the second covers the version the project resolves. A link
    // to the first would point away from the finding the warning is about.
    [Test]
    public async Task RunAsync_WithAFindingItCannotLift_LinksAnAdvisoryCoveringTheResolvedVersion()
    {
        using var home = NewHome(Finding("12.0.1"));
        var reporter = new CaptureReporter();
        var advisories = new FakeVulnerabilityDataSource()
            .Knows(Vulnerable, "[13.0.0, 13.0.1]", url: "https://example.invalid/elsewhere")
            .Knows(Vulnerable, "(, 12.0.2]", url: "https://example.invalid/here");

        var versions = new FakePackageVersionSource().Knows(Vulnerable, ["12.0.1"]);
        await RunAsync(home, new FakeDependencyRestorer(), advisories, versions, reporter: reporter).ConfigureAwait(false);
        var warning = reporter.Messages.Single(static message => message.Level == MessageLevel.Warning).Message;
        await Assert.That(warning).Contains("https://example.invalid/here");
    }

    // The second pass's graph no longer reports what the first one lifted. Writing only the latest findings
    // would drop that override and bring the vulnerability back.
    [Test]
    public async Task RunAsync_KeepsAnOverrideALaterPassNoLongerReports()
    {
        using var home = NewHome(Finding("12.0.1"));
        var restorer = new FakeDependencyRestorer();
        restorer.OnRestore = suppressed => {
            if (suppressed)
            {
                return 0;
            }

            // The first active restore lifts the first package and turns up a second finding.
            // ReSharper disable once AccessToDisposedClosure // the lifecycle runs the restorer before the home directory is disposed
            home.WriteFile(
                AssetsPath,
                new AssetsFile()
                    .Resolves(Vulnerable, "12.0.3")
                    .Resolves("Serilog", "1.0.0")
                    .Reports("NU1902", "Serilog")
                    .ToString());

            // ReSharper disable once AccessToDisposedClosure // the lifecycle runs the restorer before the home directory is disposed
            restorer.OnRestore = _ => Settle(home);
            return 0;
        };

        var advisories = Advisories().Knows("Serilog", "(, 1.0.0]");
        var versions = Versions().Knows("Serilog", ["1.0.0", "1.1.0"]);
        await RunAsync(home, restorer, advisories, versions).ConfigureAwait(false);
        var central = home.ReadFile(CentralFileName);
        await Assert.That(central).Contains("""<PackageVersion Include="Newtonsoft.Json" Version="12.0.3" />""");
        await Assert.That(central).Contains("""<PackageVersion Include="Serilog" Version="1.1.0" />""");
    }

    [Test]
    public async Task RunAsync_WithASourceTheRestoreCouldNotRead_ReportsAFailedStep()
    {
        using var home = NewHome(new AssetsFile().Resolves(Vulnerable, "12.0.1").Reports("NU1900"));

        // ReSharper disable once AccessToDisposedClosure // the assertion invokes the delegate before returning
        var exception = await Assert.That(async () => await RunAsync(home, new FakeDependencyRestorer(), Advisories(), Versions())
            .ConfigureAwait(false)).Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");

        await Assert.That(exception.ExitCode).IsEqualTo(3);
        await Assert.That(exception.Message).Contains("could not read a package source");
    }

    [Test]
    public async Task RunAsync_WithARestoreThatFailedForAnotherReason_ReportsAFailedStep()
    {
        using var home = NewHome(new AssetsFile().Resolves(Vulnerable, "12.0.1").Reports("NU1101", "Contoso.Widgets", "Error"));

        // ReSharper disable once AccessToDisposedClosure // the assertion invokes the delegate before returning
        var exception = await Assert.That(async () => await RunAsync(home, new FakeDependencyRestorer(), Advisories(), Versions())
            .ConfigureAwait(false)).Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");

        await Assert.That(exception.ExitCode).IsEqualTo(3);
        await Assert.That(exception.Message).Contains("NU1101");
    }

    // An audit source with no data at all is NuGet's own warning, and it says nothing about bv's own step,
    // even in a project that makes it an error.
    [Test]
    [Arguments("Warning")]
    [Arguments("Error")]
    public async Task RunAsync_WithAnAuditSourceThatHasNoData_PassesTheWarningOn(string level)
    {
        using var home = NewHome(new AssetsFile().Resolves(Vulnerable, "13.0.3").Reports("NU1905", level: level));
        var reporter = new CaptureReporter();
        await RunAsync(home, new FakeDependencyRestorer(), new FakeVulnerabilityDataSource(), Versions(), reporter: reporter)
            .ConfigureAwait(false);

        var warnings = reporter.Messages.Where(static message => message.Level == MessageLevel.Warning);
        await Assert.That(warnings.Any(static warning => warning.Message.Contains("NU1905", StringComparison.Ordinal))).IsTrue();
    }

    // A graph that reports a new package at every pass is a graph that never settles, and the bound on the
    // passes is what turns that into a failed step instead of a command that never returns.
    [Test]
    public async Task RunAsync_WhenTheGraphNeverSettles_ReportsAFailedStep()
    {
        using var home = NewHome(NeverSettling(1));
        var pass = 1;
        var restorer = new FakeDependencyRestorer {
            OnRestore = suppressed => {
                if (suppressed)
                {
                    return 0;
                }

                pass++;

                // ReSharper disable once AccessToDisposedClosure // the lifecycle runs the restorer before the home directory is disposed
                home.WriteFile(AssetsPath, NeverSettling(pass).ToString());
                return 0;
            },
        };

        var advisories = new FakeVulnerabilityDataSource();
        var versions = new FakePackageVersionSource();
        for (var index = 1; index <= 12; index++)
        {
            _ = advisories.Knows($"Contoso.Package{index}", "(, 1.0.0]");
            _ = versions.Knows($"Contoso.Package{index}", ["1.0.0", "1.1.0"]);
        }

        // ReSharper disable once AccessToDisposedClosure // the assertion invokes the delegate before returning
        var exception = await Assert.That(async () => await RunAsync(home, restorer, advisories, versions).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");

        await Assert.That(exception.ExitCode).IsEqualTo(1);
        await Assert.That(exception.Message).Contains("did not settle");
    }

    private static AssetsFile Finding(string version)
        => new AssetsFile().Resolves(Vulnerable, version).Reports("NU1902", Vulnerable);

    private static AssetsFile NeverSettling(int pass)
        => new AssetsFile().Resolves($"Contoso.Package{pass}", "1.0.0").Reports("NU1902", $"Contoso.Package{pass}");

    private static FakeVulnerabilityDataSource Advisories()
        => new FakeVulnerabilityDataSource().Knows(Vulnerable, "(, 12.0.2]");

    private static FakePackageVersionSource Versions()
        => new FakePackageVersionSource().Knows(Vulnerable, ["12.0.1", "12.0.2", "12.0.3"]);

    private static TempHome NewHome(AssetsFile assets)
    {
        var home = new TempHome();
        home.WriteFile(ProjectPath, "<Project />");
        home.WriteFile(AssetsPath, assets.ToString());
        return home;
    }

    // What a restore that applied the override would leave behind: the package resolved at the version the
    // override states, and no finding about it. The suppressed restore leaves the graph alone, because that
    // graph is the one the test wrote, and it is what the lifecycle reads first.
    private static FakeDependencyRestorer Lifting(TempHome home)
    {
        var restorer = new FakeDependencyRestorer { OnRestore = suppressed => suppressed ? 0 : Settle(home) };
        return restorer;
    }

    private static int Settle(TempHome home)
    {
        home.WriteFile(AssetsPath, new AssetsFile().Resolves(Vulnerable, "12.0.3").ToString());
        return 0;
    }

    private static Task RunAsync(
        TempHome home,
        FakeDependencyRestorer restorer,
        FakeVulnerabilityDataSource advisories,
        FakePackageVersionSource versions,
        bool managesCentrally = true,
        string? centralVersion = null,
        string? movedTo = null,
        string movedIn = CentralPinFileName,
        bool removed = false,
        CaptureReporter? reporter = null)
    {
        var actualReporter = reporter ?? new CaptureReporter();

        // The restorer is the only thing that would use the solution, and it is faked, so an empty one does.
        var solution = new Lazy<SolutionContext>(static () => new SolutionContext("Test.slnx", new SolutionModel()));
        var lifecycle = new OverrideLifecycle(
            solution,
            home.Provider,
            restorer,
            advisories,
            versions,
            new EffectivePolicyResolver(new DependenciesConfig()),
            new SidecarWriter(home.Provider, actualReporter),
            actualReporter);

        return lifecycle.RunAsync(
            [Evaluation(home, managesCentrally, centralVersion)],
            Moved(centralVersion, movedTo, movedIn),
            Removed(centralVersion, removed));
    }

    // What the run removed: a pin the evaluations still state, and that the repository no longer does.
    private static IReadOnlyList<VersionDeclaration> Removed(string? centralVersion, bool removed)
    {
        if (centralVersion is null || !removed)
        {
            return [];
        }

        var declaration = VersionDeclaration.Create(DependencyScope.Packages, Vulnerable, centralVersion, CentralPinFileName) with {
            ItemType = "PackageVersion",
        };

        return [declaration];
    }

    // What the run made of a central pin: it moved when the test says it did, and the evaluation states the
    // version it left behind. The file that declares it is part of what tells one pin from another.
    private static IReadOnlyList<VersionResolution> Moved(string? centralVersion, string? movedTo, string movedIn)
    {
        if (centralVersion is null || movedTo is null)
        {
            return [];
        }

        var declaration = VersionDeclaration.Create(DependencyScope.Packages, Vulnerable, centralVersion, movedIn) with {
            ItemType = "PackageVersion",
        };

        var resolution = new VersionResolution {
            Declaration = declaration,
            Policy = new PackageUpdatePolicy(PackageUpdatePolicyKind.Minor, AllowPrerelease: false),
            State = VersionResolutionState.Updated,
            Target = NuGetVersion.Parse(movedTo),
        };

        return [resolution];
    }

    private static PackageItemDump Evaluation(TempHome home, bool managesCentrally, string? centralVersion)
    {
        var item = new DumpedPackageItem {
            ItemType = "PackageVersion",
            Id = Vulnerable,
            Version = centralVersion,
            DefiningProjectFullPath = home.GetFullPath(CentralPinFileName),
        };

        return new PackageItemDump {
            ProjectFullPath = home.GetFullPath(ProjectPath),
            ProjectAssetsFile = home.GetFullPath(AssetsPath),
            TargetFramework = "net10.0",
            ManagePackageVersionsCentrally = managesCentrally,
            NuGetAuditLevel = "low",
            Items = centralVersion is null ? [] : [item],
        };
    }
}
