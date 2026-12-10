// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using Buildvana.Core;
using Buildvana.Core.Dependencies;
using Buildvana.Core.Testing;
using Buildvana.Tool.Services;
using Buildvana.Tool.Services.Dependencies;
using Buildvana.Tool.Services.Solution;
using Microsoft.VisualStudio.SolutionPersistence.Model;

internal sealed class OrphanDetectorTests
{
    private const string ProjectPath = "src/Test/Test.csproj";
    private const string AssetsPath = "src/Test/obj/project.assets.json";
    private const string CentralPinFileName = "Directory.Packages.props";

    // Alpha is in the graph as a transitive dependency, and the project has no reference to it.
    // A central pin of Alpha therefore has no effect.
    [Test]
    public async Task DetectAsync_NamesAPinTheProjectsDoNotReference()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0").Resolves("Beta", "2.0.0", direct: true));

        var orphans = await DetectAsync(Inventory(home, ["Alpha", "Beta"])).ConfigureAwait(false);

        await Assert.That(orphans.Select(static declaration => declaration.Id)).IsEquivalentTo(["Alpha"]);
    }

    // NuGet compares package ids without regard to case, and so does the detector.
    [Test]
    public async Task DetectAsync_MatchesReferencesWithoutRegardToCase()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0", direct: true));

        var orphans = await DetectAsync(Inventory(home, ["ALPHA"])).ConfigureAwait(false);

        await Assert.That(orphans).IsEmpty();
    }

    // A #:package directive without a version takes its version from central package management.
    // Its pin is in use, even when no project of the solution references the package.
    [Test]
    public async Task DetectAsync_SparesAPinAVersionlessDirectiveNames()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0"));

        var orphans = await DetectAsync(Inventory(home, ["Alpha"], directiveReferences: ["Alpha"])).ConfigureAwait(false);

        await Assert.That(orphans).IsEmpty();
    }

    // A reference under one target framework of a project keeps the pin in use.
    // Removing the pin would break the build of that framework.
    [Test]
    public async Task DetectAsync_SparesAPinReferencedUnderOneFrameworkAlone()
    {
        var assets = new AssetsFile()
            .Resolves("Alpha", "1.0.0", direct: true)
            .Resolves("Beta", "2.0.0", direct: true, targetFramework: "netstandard2.0");

        using var home = NewHome(assets);

        var orphans = await DetectAsync(Inventory(home, ["Alpha", "Beta"])).ConfigureAwait(false);

        await Assert.That(orphans).IsEmpty();
    }

    // Under transitive pinning, a central pin also sets the version of a transitive dependency.
    // The pin of any package in the graph is therefore in use.
    [Test]
    public async Task DetectAsync_WithTransitivePinning_SparesAPinTheGraphResolves()
    {
        using var home = NewHome(new AssetsFile().PinsTransitively().Resolves("Alpha", "1.0.0"));

        var orphans = await DetectAsync(Inventory(home, ["Alpha"])).ConfigureAwait(false);

        await Assert.That(orphans).IsEmpty();
    }

    // Under transitive pinning, the pin of a package outside the graph is still an orphan.
    [Test]
    public async Task DetectAsync_WithTransitivePinning_NamesAPinNoGraphResolves()
    {
        using var home = NewHome(new AssetsFile().PinsTransitively().Resolves("Beta", "2.0.0", direct: true));

        var orphans = await DetectAsync(Inventory(home, ["Alpha", "Beta"])).ConfigureAwait(false);

        await Assert.That(orphans.Select(static declaration => declaration.Id)).IsEquivalentTo(["Alpha"]);
    }

    // A PackageReference item is a reference itself, so it is never an orphan.
    // With no PackageVersion item to check, the detector runs no restore.
    [Test]
    public async Task DetectAsync_WithNoCentralDeclaration_RestoresNothingAndNamesNothing()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0"));
        var restorer = new FakeDependencyRestorer();

        var orphans = await DetectAsync(Inventory(home, ["Alpha"], itemType: "PackageReference"), restorer).ConfigureAwait(false);

        await Assert.That(orphans).IsEmpty();
        await Assert.That(restorer.Restores).IsEmpty();
    }

    [Test]
    public async Task DetectAsync_WithNoProjectStatingItsGraph_RestoresNothingAndNamesNothing()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0"));
        var restorer = new FakeDependencyRestorer();

        var orphans = await DetectAsync(Inventory(home, ["Alpha"], evaluated: false), restorer).ConfigureAwait(false);

        await Assert.That(orphans).IsEmpty();
        await Assert.That(restorer.Restores).IsEmpty();
    }

    // The transitive override files hold the references promoted by bv.
    // The detection restore leaves them out, so that a promotion cannot keep an orphaned pin in use.
    [Test]
    public async Task DetectAsync_RestoresOnceWithTheOverrideFilesSuppressed()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0"));
        var restorer = new FakeDependencyRestorer();

        _ = await DetectAsync(Inventory(home, ["Alpha"]), restorer).ConfigureAwait(false);

        await Assert.That(restorer.Restores).IsEquivalentTo([(true, true)]);
    }

    // The detection restore writes every graph without the transitive override files.
    // A caller that writes no override file asks for a second restore, which puts them back.
    [Test]
    public async Task DetectAsync_AskedToRestoreAfterwards_PutsTheOverrideFilesBack()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0"));
        var restorer = new FakeDependencyRestorer();

        _ = await DetectAsync(Inventory(home, ["Alpha"]), restorer, restoreOverridesAfterwards: true).ConfigureAwait(false);

        await Assert.That(restorer.Restores).IsEquivalentTo([(true, true), (false, true)]);
    }

    // Nothing was suppressed, so there is nothing to put back.
    [Test]
    public async Task DetectAsync_AskedToRestoreAfterwardsWithNoCentralDeclaration_RestoresNothing()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0"));
        var restorer = new FakeDependencyRestorer();
        var inventory = Inventory(home, ["Alpha"], itemType: "PackageReference");

        _ = await DetectAsync(inventory, restorer, restoreOverridesAfterwards: true).ConfigureAwait(false);

        await Assert.That(restorer.Restores).IsEmpty();
    }

    [Test]
    public async Task DetectAsync_WithARestoreThatFailedForAReasonOfItsOwn_ReportsAFailedStep()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0").Reports("NU1101", "Contoso.Widgets", "Error"));

        // ReSharper disable once AccessToDisposedClosure // the assertion invokes the delegate before returning
        var exception = await Assert.That(async () => await DetectAsync(Inventory(home, ["Alpha"])).ConfigureAwait(false))
            .Throws<BuildFailedException>();
        Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.");

        await Assert.That(exception.ExitCode).IsEqualTo(ExitCodes.ExternalProgramFailed);
    }

    // The restore keeps warnings from being errors, except in a project that declares TreatWarningsAsErrors in TreatAsLocalProperty.
    // In such a project an audit finding is an error, and the restore still writes every graph.
    [Test]
    public async Task DetectAsync_WithAnAuditFindingAsAnError_AnswersAllTheSame()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0").Reports("NU1902", "Alpha", "Error"));

        var orphans = await DetectAsync(Inventory(home, ["Alpha"])).ConfigureAwait(false);

        await Assert.That(orphans.Select(static declaration => declaration.Id)).IsEquivalentTo(["Alpha"]);
    }

    // NU1900 means that a package source could not be read in full, and NU1905 that an audit source has no data.
    // The references of a project do not depend on vulnerability data, so neither code stops the detection, even as an error.
    [Test]
    [Arguments("NU1900", "Warning")]
    [Arguments("NU1900", "Error")]
    [Arguments("NU1905", "Error")]
    public async Task DetectAsync_WithAnAuditCodeThatIsNoFinding_AnswersAllTheSame(string code, string level)
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0").Reports(code, level: level));

        var orphans = await DetectAsync(Inventory(home, ["Alpha"])).ConfigureAwait(false);

        await Assert.That(orphans.Select(static declaration => declaration.Id)).IsEquivalentTo(["Alpha"]);
    }

    private static TempHome NewHome(AssetsFile assets)
    {
        var home = new TempHome();
        home.WriteFile(ProjectPath, "<Project />");
        home.WriteFile(AssetsPath, assets.ToString());
        return home;
    }

    private static DependencyInventory Inventory(
        TempHome home,
        IReadOnlyList<string> pinnedIds,
        IReadOnlyList<string>? directiveReferences = null,
        string itemType = "PackageVersion",
        bool evaluated = true)
        => new() {
            Packages = [.. pinnedIds.Select(id => Pin(id, itemType))],
            DirectiveReferences = directiveReferences ?? [],
            Evaluations = evaluated ? [Evaluation(home)] : [],
        };

    private static VersionDeclaration Pin(string id, string itemType)
        => VersionDeclaration.Create(DependencyScope.Packages, id, "1.0.0", CentralPinFileName) with { ItemType = itemType };

    private static PackageItemDump Evaluation(TempHome home)
        => new() {
            ProjectFullPath = home.GetFullPath(ProjectPath),
            ProjectAssetsFile = home.GetFullPath(AssetsPath),
            TargetFramework = "net10.0",
            ManagePackageVersionsCentrally = true,
            NuGetAuditLevel = "low",
            Items = [],
        };

    private static Task<IReadOnlyList<VersionDeclaration>> DetectAsync(
        DependencyInventory inventory,
        IDependencyRestorer? restorer = null,
        bool restoreOverridesAfterwards = false)
    {
        // The restorer is the only thing that would use the solution, and it is faked, so an empty one does.
        var solution = new Lazy<SolutionContext>(static () => new SolutionContext("Test.slnx", new SolutionModel()));
        var detector = new OrphanDetector(solution, restorer ?? new FakeDependencyRestorer(), new CaptureReporter());
        return detector.DetectAsync(inventory, restoreOverridesAfterwards);
    }
}
