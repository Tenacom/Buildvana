// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Runtime;
using Buildvana.Tool.Build;
using TUnit.Assertions.Enums;

internal sealed class TestSelectionTests
{
    private static readonly string LibraryPath = Path.Combine(Path.GetTempPath(), "src", "Lib", "Lib.csproj");
    private static readonly string TestsPath = Path.Combine(Path.GetTempPath(), "tests", "Lib.Tests", "Lib.Tests.csproj");
    private static readonly string OtherTestsPath = Path.Combine(Path.GetTempPath(), "tests", "Other.Tests", "Other.Tests.csproj");

    // The production code passes OperatingSystem.IsOSPlatform, which compares without regard to case.
    private static readonly Func<string, bool> WindowsHost = static os => os.Equals("Windows", StringComparison.OrdinalIgnoreCase);
    private static readonly Func<string, bool> MacOSHost = static os => os.Equals("macOS", StringComparison.OrdinalIgnoreCase);
    private static readonly Func<string, bool> LinuxHost = static os => os.Equals("Linux", StringComparison.OrdinalIgnoreCase);

    [Test]
    public async Task Create_ListsTheTestApplicationsInProjectAndTargetFrameworkOrder()
    {
        var solution = Solution(
            Project(LibraryPath, Library("net10.0")),
            Project(TestsPath, Modern("net10.0"), Modern("net8.0")),
            Project(OtherTestsPath, Modern("net9.0")));

        var selection = TestSelection.Create(solution, WindowsHost, requestedFrameworks: []);

        await Assert.That(selection.Applications).IsEquivalentTo(
            [
                new TestApplication(TestsPath, "net10.0", RequiredOperatingSystem: null, SkipReason: null),
                new TestApplication(TestsPath, "net8.0", RequiredOperatingSystem: null, SkipReason: null),
                new TestApplication(OtherTestsPath, "net9.0", RequiredOperatingSystem: null, SkipReason: null),
            ],
            CollectionOrdering.Matching);
    }

    // A project that Buildvana SDK does not reach states no target framework.
    [Test]
    public async Task Create_ListsNothingForAProjectThatWasNotEvaluated()
    {
        var solution = Solution(Project(TestsPath));

        var selection = TestSelection.Create(solution, WindowsHost, requestedFrameworks: []);

        await Assert.That(selection.Applications).IsEmpty();
        await Assert.That(selection.HasTestsToRun).IsFalse();
    }

    [Test]
    public async Task Create_OnAHostOtherThanWindows_SkipsTheTestApplicationsThatNeedWindows()
    {
        var solution = Solution(Project(TestsPath, Framework("net48"), Modern("net10.0-windows", "Windows"), Modern("net10.0")));

        var selection = TestSelection.Create(solution, LinuxHost, requestedFrameworks: []);

        await Assert.That(selection.Applications).IsEquivalentTo(
            [
                new TestApplication(TestsPath, "net48", "Windows", TestSkipReason.UnsupportedHost),
                new TestApplication(TestsPath, "net10.0-windows", "Windows", TestSkipReason.UnsupportedHost),
                new TestApplication(TestsPath, "net10.0", RequiredOperatingSystem: null, SkipReason: null),
            ],
            CollectionOrdering.Matching);
    }

    [Test]
    public async Task Create_OnWindows_RunsTheTestApplicationsThatNeedWindows()
    {
        var solution = Solution(Project(TestsPath, Framework("net48"), Modern("net10.0-windows", "Windows")));

        var selection = TestSelection.Create(solution, WindowsHost, requestedFrameworks: []);

        await Assert.That(selection.Applications.All(static application => application.SkipReason is null)).IsTrue();
        await Assert.That(selection.TargetFrameworkFilter).IsNull();
    }

    // A workload of an Apple platform builds on Windows, and its test application cannot run there.
    [Test]
    [Arguments("macos")]
    [Arguments("MacCatalyst")]
    [Arguments("iOS")]
    [Arguments("tvOS")]
    public async Task Create_WithAnApplePlatform_RunsTheTestApplicationOnMacOSAlone(string platform)
    {
        var solution = Solution(Project(TestsPath, Modern($"net10.0-{platform}", platform)));

        var onMacOS = TestSelection.Create(solution, MacOSHost, requestedFrameworks: []).Applications.Single();
        var onWindows = TestSelection.Create(solution, WindowsHost, requestedFrameworks: []).Applications.Single();
        var onLinux = TestSelection.Create(solution, LinuxHost, requestedFrameworks: []).Applications.Single();

        await Assert.That(onMacOS.RequiredOperatingSystem).IsEqualTo("macOS");
        await Assert.That(onMacOS.SkipReason).IsNull();
        await Assert.That(onWindows.SkipReason).IsEqualTo(TestSkipReason.UnsupportedHost);
        await Assert.That(onLinux.SkipReason).IsEqualTo(TestSkipReason.UnsupportedHost);
    }

    // `dotnet test` runs the test application through the run command of the platform's workload.
    [Test]
    [Arguments("android")]
    [Arguments("browser")]
    public async Task Create_WithAnotherPlatform_LeavesTheTestApplicationToDotNetTest(string platform)
    {
        var solution = Solution(Project(TestsPath, Modern($"net10.0-{platform}", platform)));

        var hosts = new[] { WindowsHost, MacOSHost, LinuxHost };
        var applications = hosts.Select(host => TestSelection.Create(solution, host, requestedFrameworks: []).Applications.Single());

        await Assert.That(applications.All(static application => application is { RequiredOperatingSystem: null, SkipReason: null }))
            .IsTrue();
    }

    // MSBuild gives netstandard2.0 the platform Windows, which does not tie the application to Windows.
    [Test]
    [Arguments(".NETStandard", "Windows")]
    [Arguments(null, null)]
    public async Task Create_WithoutAKnownTargetFrameworkIdentifier_RunsTheTestApplicationOnEveryHost(
        string? identifier,
        string? platform)
    {
        var solution = Solution(Project(TestsPath, Application("netstandard2.0", identifier, platform)));

        var hosts = new[] { WindowsHost, MacOSHost, LinuxHost };
        var applications = hosts.Select(host => TestSelection.Create(solution, host, requestedFrameworks: []).Applications.Single());

        await Assert.That(applications.All(static application => application is { RequiredOperatingSystem: null, SkipReason: null }))
            .IsTrue();
    }

    [Test]
    public async Task Create_WithRequestedFrameworks_SkipsTheOthersWhateverTheCase()
    {
        var solution = Solution(Project(TestsPath, Modern("net10.0"), Modern("net8.0")));

        var selection = TestSelection.Create(solution, WindowsHost, requestedFrameworks: ["NET8.0"]);

        await Assert.That(selection.Applications).IsEquivalentTo(
            [
                new TestApplication(TestsPath, "net10.0", RequiredOperatingSystem: null, TestSkipReason.NotRequested),
                new TestApplication(TestsPath, "net8.0", RequiredOperatingSystem: null, SkipReason: null),
            ],
            CollectionOrdering.Matching);
    }

    // The host decides first, because a requested framework still cannot run on a host that lacks it.
    [Test]
    public async Task Create_WithARequestedFrameworkTheHostCannotRun_StatesTheHostAsTheReason()
    {
        var solution = Solution(Project(TestsPath, Framework("net48"), Modern("net10.0")));

        var selection = TestSelection.Create(solution, LinuxHost, requestedFrameworks: ["net48"]);

        await Assert.That(selection.Applications[0].SkipReason).IsEqualTo(TestSkipReason.UnsupportedHost);
        await Assert.That(selection.HasTestsToRun).IsFalse();
    }

    // A requested framework that the host cannot run is still targeted, so it is not unmatched.
    [Test]
    public async Task UnmatchedFrameworks_ListsEachRequestedFrameworkNoTestApplicationTargets()
    {
        var solution = Solution(
            Project(LibraryPath, Library("netstandard2.0")),
            Project(TestsPath, Framework("net48"), Modern("net10.0")));

        var selection = TestSelection.Create(
            solution,
            LinuxHost,
            requestedFrameworks: ["net9.0", "NET48", "netstandard2.0", "Net9.0", "net10.0"]);

        await Assert.That(selection.UnmatchedFrameworks).IsEquivalentTo(["net9.0", "netstandard2.0"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task UnmatchedFrameworks_WithoutRequestedFrameworks_IsEmpty()
    {
        var solution = Solution(Project(TestsPath, Modern("net10.0")));

        var selection = TestSelection.Create(solution, WindowsHost, requestedFrameworks: []);

        await Assert.That(selection.UnmatchedFrameworks).IsEmpty();
    }

    [Test]
    public async Task TargetFrameworkFilter_WhenNothingIsSkipped_IsNull()
    {
        var solution = Solution(Project(TestsPath, Modern("net10.0"), Modern("net8.0")));

        var selection = TestSelection.Create(solution, WindowsHost, requestedFrameworks: []);

        await Assert.That(selection.HasTestsToRun).IsTrue();
        await Assert.That(selection.TargetFrameworkFilter).IsNull();
    }

    // The filter names a target framework once, whatever the number of projects that target it.
    [Test]
    public async Task TargetFrameworkFilter_WhenSomethingIsSkipped_ListsEachTargetFrameworkThatRuns()
    {
        var solution = Solution(
            Project(TestsPath, Framework("net48"), Modern("net10.0"), Modern("net8.0")),
            Project(OtherTestsPath, Modern("NET10.0")));

        var selection = TestSelection.Create(solution, LinuxHost, requestedFrameworks: []);

        await Assert.That(selection.TargetFrameworkFilter).IsEquivalentTo(["net10.0", "net8.0"], CollectionOrdering.Matching);
    }

    private static SolutionInfo Solution(params ProjectInfo[] projects)
        => new() { SolutionFile = "Test.slnx", Configuration = "Release", Projects = projects };

    private static ProjectInfo Project(string path, params TargetFrameworkInfo[] targetFrameworks)
        => new() {
            ProjectFile = path,
            IsMultiTargeting = targetFrameworks.Length > 1,
            IsPackable = false,
            PackAsTool = false,
            PackageId = null,
            TargetFrameworks = targetFrameworks,
        };

    private static TargetFrameworkInfo Library(string targetFramework)
        => TargetFramework(targetFramework, ".NETCoreApp", platform: null, isTestingPlatformApplication: false);

    private static TargetFrameworkInfo Framework(string targetFramework)
        => Application(targetFramework, ".NETFramework", "Windows");

    private static TargetFrameworkInfo Modern(string targetFramework, string? platform = null)
        => Application(targetFramework, ".NETCoreApp", platform);

    private static TargetFrameworkInfo Application(string targetFramework, string? identifier, string? platform)
        => TargetFramework(targetFramework, identifier, platform, isTestingPlatformApplication: true);

    private static TargetFrameworkInfo TargetFramework(
        string targetFramework,
        string? identifier,
        string? platform,
        bool isTestingPlatformApplication)
        => new() {
            TargetFramework = targetFramework,
            TargetFrameworkIdentifier = identifier,
            TargetPlatformIdentifier = platform,
            TargetPath = $"{targetFramework}.dll",
            DocumentationFile = null,
            OutputType = isTestingPlatformApplication ? "Exe" : "Library",
            IsTestProject = isTestingPlatformApplication,
            IsTestingPlatformApplication = isTestingPlatformApplication,
        };
}
