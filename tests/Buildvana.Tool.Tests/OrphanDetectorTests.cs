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

    // Alpha is in the graph, but the project states no reference to it: it is there because something else
    // pulls it in, and a central pin of it binds nothing.
    [Test]
    public async Task DetectAsync_NamesAPinTheProjectsDoNotReference()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0").Resolves("Beta", "2.0.0", direct: true));

        var orphans = await DetectAsync(Inventory(home, ["Alpha", "Beta"])).ConfigureAwait(false);

        await Assert.That(orphans.Select(static declaration => declaration.Id)).IsEquivalentTo(["Alpha"]);
    }

    // NuGet compares package ids without regard to case, and so does the reference the assets file states.
    [Test]
    public async Task DetectAsync_MatchesReferencesWithoutRegardToCase()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0", direct: true));

        var orphans = await DetectAsync(Inventory(home, ["ALPHA"])).ConfigureAwait(false);

        await Assert.That(orphans).IsEmpty();
    }

    // A versionless directive resolves through central package management, so the pin it resolves through is
    // in use however little the solution's own projects say about it.
    [Test]
    public async Task DetectAsync_SparesAPinAVersionlessDirectiveNames()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0"));

        var orphans = await DetectAsync(Inventory(home, ["Alpha"], directiveReferences: ["Alpha"])).ConfigureAwait(false);

        await Assert.That(orphans).IsEmpty();
    }

    // A project multi-targets, and a reference stated under one framework alone is a reference all the same:
    // the pin answers for the whole project, and removing it would break that framework.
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

    // Transitive pinning is the mechanism whereby a pin raises the version of a package no project
    // references, so under it a package the graph resolves at all is one its pin binds.
    [Test]
    public async Task DetectAsync_WithTransitivePinning_SparesAPinTheGraphResolves()
    {
        using var home = NewHome(new AssetsFile().PinsTransitively().Resolves("Alpha", "1.0.0"));

        var orphans = await DetectAsync(Inventory(home, ["Alpha"])).ConfigureAwait(false);

        await Assert.That(orphans).IsEmpty();
    }

    // Transitive pinning does not spare every pin. One whose package the graph never resolves raises nothing
    // there either.
    [Test]
    public async Task DetectAsync_WithTransitivePinning_NamesAPinNoGraphResolves()
    {
        using var home = NewHome(new AssetsFile().PinsTransitively().Resolves("Beta", "2.0.0", direct: true));

        var orphans = await DetectAsync(Inventory(home, ["Alpha", "Beta"])).ConfigureAwait(false);

        await Assert.That(orphans.Select(static declaration => declaration.Id)).IsEquivalentTo(["Alpha"]);
    }

    // A PackageReference is the reference itself, so no pin of that shape can be an orphan. Nothing is
    // restored either: the question is answered before a restore could be worth its cost.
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

    // The override files hold bv's own references. A promotion that made a pin look alive would keep it alive
    // for good, so the restore that answers this question leaves those files out of the evaluation.
    [Test]
    public async Task DetectAsync_RestoresOnceWithTheOverrideFilesSuppressed()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0"));
        var restorer = new FakeDependencyRestorer();

        _ = await DetectAsync(Inventory(home, ["Alpha"]), restorer).ConfigureAwait(false);

        await Assert.That(restorer.Restores).IsEquivalentTo([(true, true)]);
    }

    // The detection restore rewrites every graph without the override files, and a caller that writes none
    // of them back would leave the repository building against a graph the overrides exist to correct.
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

    // The restore keeps warnings from being errors, except in a project that declares TreatWarningsAsErrors
    // in TreatAsLocalProperty. There an audit finding is an error, and the restore wrote every graph all the same.
    [Test]
    public async Task DetectAsync_WithAnAuditFindingAsAnError_AnswersAllTheSame()
    {
        using var home = NewHome(new AssetsFile().Resolves("Alpha", "1.0.0").Reports("NU1902", "Alpha", "Error"));

        var orphans = await DetectAsync(Inventory(home, ["Alpha"])).ConfigureAwait(false);

        await Assert.That(orphans.Select(static declaration => declaration.Id)).IsEquivalentTo(["Alpha"]);
    }

    // NU1900 says a source could not be read in full, which stops the override lifecycle, and NU1905 that an
    // audit source has no data. What a project references does not depend on vulnerability data, so neither
    // stops this, even in a project that makes them errors.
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
