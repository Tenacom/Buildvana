// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.HomeDirectory;
using Buildvana.Core.Process;
using Buildvana.Core.Testing;
using Buildvana.Runtime;
using Buildvana.Tool.CommandLine;
using Buildvana.Tool.Commands;
using Buildvana.Tool.Infrastructure.DependencyInjection;
using Buildvana.Tool.Services;
using Buildvana.Tool.Services.Dependencies;
using Buildvana.Tool.Services.Solution;
using Microsoft.Extensions.DependencyInjection;
using Spectre.Console;
using Spectre.Console.Testing;

/// <summary>
/// Runs a subcommand of <c>bv dependencies</c> over a temporary home directory, with fakes for the processes
/// and the version sources.
/// </summary>
/// <remarks>
/// <para>Every run leaves out the <c>packages</c> scope, so no run spawns MSBuild. A run that reads the solution
/// fails, and <see cref="SolutionWasAsked"/> tells whether a run tried.</para>
/// <para>The harness changes no process-wide state, so a test with the harness needs no
/// <c>[NotInParallel]</c>.</para>
/// </remarks>
internal sealed class DependenciesCommandHarness : IDisposable
{
    /// <summary>The id of the MSBuild project SDK in <c>global.json</c>.</summary>
    public const string SdkId = "Contoso.Sdk";

    /// <summary>The id of the .NET local tool in the tool manifest.</summary>
    public const string ToolId = "ngbv";

    /// <summary>The .NET SDK version stated in <c>global.json</c> before a run.</summary>
    public const string OldNetSdkVersion = "10.0.100";

    /// <summary>The .NET SDK version above <see cref="OldNetSdkVersion"/> in the release source.</summary>
    public const string NewNetSdkVersion = "10.0.201";

    private const string GlobalJsonName = "global.json";
    private const string ToolManifestName = "dotnet-tools.json";

    private const string GlobalJson = """
                                      {
                                        "sdk": {
                                          "version": "10.0.100",
                                          "allowPrerelease": false
                                        },
                                        "msbuild-sdks": {
                                          "Contoso.Sdk": "1.0.0"
                                        }
                                      }
                                      """;

    private const string ToolManifest = """
                                        {
                                          "version": 1,
                                          "isRoot": true,
                                          "tools": {
                                            "ngbv": {
                                              "version": "0.5.1",
                                              "commands": [ "ngbv" ]
                                            }
                                          }
                                        }
                                        """;

    private readonly TempHome _home = new();
    private readonly TestConsole _console = new();
    private readonly List<DependencyUpdateStep> _steps = [];
    private readonly ThrowingSolutionContextFactory _solutions = new();
    private readonly ServiceProvider _services;

    private IReadOnlyList<string> _options = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="DependenciesCommandHarness"/> class.
    /// </summary>
    /// <param name="hookExitCode">The exit code of the hook.</param>
    /// <param name="upToDate"><see langword="true"/> to give the sources no version above the versions of the
    /// repository; otherwise, <see langword="false"/>.</param>
    public DependenciesCommandHarness(int hookExitCode = 0, bool upToDate = false)
    {
        ProcessRunner = new FakeProcessRunner { OnRun = RunDotNet };
        AppRunner = new FakeFileBasedAppRunner { ExitCode = hookExitCode, OnRun = (_, _, _) => Record("hook") };
        NetSdkReleases = upToDate
            ? new FakeNetSdkReleaseSource().Knows(isLts: true, OldNetSdkVersion)
            : new FakeNetSdkReleaseSource().Knows(isLts: true, OldNetSdkVersion, NewNetSdkVersion);

        PackageVersions = upToDate
            ? new FakePackageVersionSource().Knows(SdkId, ["1.0.0"]).Knows(ToolId, ["0.5.1"])
            : new FakePackageVersionSource().Knows(SdkId, ["1.0.0", "1.1.0"]).Knows(ToolId, ["0.5.1", "0.6.0"]);

        _home.WriteFile(GlobalJsonName, GlobalJson);
        _home.WriteFile(ToolManifestName, ToolManifest);
        _home.WriteFile(
            WellKnownPaths.GetHookFile(PostUpdateHookArgs.Context, PostUpdateHookArgs.Event),
            "// never executed: the app runner is faked\n");

        _services = BuildServiceProvider();
    }

    /// <summary>Gets the reporter of the run.</summary>
    public CaptureReporter Reporter { get; } = new();

    /// <summary>Gets the fake for every <c>dotnet</c> child process.</summary>
    public FakeProcessRunner ProcessRunner { get; }

    /// <summary>Gets the fake for the run of the hook.</summary>
    public FakeFileBasedAppRunner AppRunner { get; }

    /// <summary>Gets the source of the .NET SDK releases.</summary>
    public FakeNetSdkReleaseSource NetSdkReleases { get; }

    /// <summary>Gets the source of the package versions.</summary>
    public FakePackageVersionSource PackageVersions { get; }

    /// <summary>Gets the steps of the run, in order.</summary>
    public IReadOnlyList<DependencyUpdateStep> Steps => _steps;

    /// <summary>Gets a value indicating whether a run asked for the solution.</summary>
    public bool SolutionWasAsked => _solutions.WasAsked;

    /// <summary>Gets the current content of <c>global.json</c>.</summary>
    public string GlobalJsonNow => _home.ReadFile(GlobalJsonName);

    /// <summary>
    /// Asynchronously runs <c>bv dependencies update</c>, with the <c>packages</c> scope left out.
    /// </summary>
    /// <param name="options">The option tokens of the command line.</param>
    /// <returns>A task whose result is the exit code of the command.</returns>
    public Task<int> RunAsync(params string[] options)
    {
        _options = ["--no-packages", .. options];
        return _services.GetRequiredService<DependenciesUpdateCommand>().ExecuteAsync(CancellationToken.None);
    }

    /// <summary>
    /// Asynchronously runs <c>bv dependencies prune</c>, with the <c>packages</c> scope left out.
    /// </summary>
    /// <param name="options">The option tokens of the command line.</param>
    /// <returns>A task whose result is the exit code of the command.</returns>
    public Task<int> RunPruneAsync(params string[] options)
    {
        _options = ["--no-packages", .. options];
        return _services.GetRequiredService<DependenciesPruneCommand>().ExecuteAsync(CancellationToken.None);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _services.Dispose();
        _console.Dispose();
        _home.Dispose();
    }

    private ServiceProvider BuildServiceProvider()
        => new ServiceCollection()
            .AddSingleton<IAnsiConsole>(_console)
            .AddSingleton<IReporter>(Reporter)
            .AddSingleton(new GlobalSettings(null, false, false, true, true, true, false))
            .AddSingleton(_ => new CommandParameters(_options, [], []))
            .AddSingleton<IHomeDirectoryProvider>(_home.Provider)
            .AddBvServices()

            // Registered after AddBvServices, so that the fakes replace its registrations.
            .AddSingleton<IProcessRunner>(ProcessRunner)
            .AddSingleton<IFileBasedAppRunner>(AppRunner)
            .AddSingleton<IDependencyRestorer>(new FakeDependencyRestorer())
            .AddSingleton<IPackageVersionSource>(PackageVersions)
            .AddSingleton<INetSdkReleaseSource>(NetSdkReleases)
            .AddSingleton<ISolutionContextFactory>(_solutions)
            .BuildServiceProvider();

    // The one child process of these runs is `dotnet tool update`.
    // The fake neither writes the tool manifest nor installs the tool, because the tests read only the place of the step.
    private ProcessResult RunDotNet(string executable, IReadOnlyList<string> args)
    {
        Record("tool");
        return new ProcessResult($"{executable} {string.Join(' ', args)}", 0, string.Empty, string.Empty, TimeSpan.Zero);
    }

    private void Record(string name) => _steps.Add(new(name, _home.ReadFile(GlobalJsonName)));
}
