// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Testing;
using Buildvana.Runtime;
using Buildvana.Tool.Services;
using Buildvana.Tool.Services.Platforms;
using Buildvana.Tool.Services.Solution;
using Buildvana.Tool.Services.Versioning;

internal sealed class DotNetServiceTestSolutionTests
{
    private const string FilterPrefix = "--property:BV_TestTargetFrameworks=";

    [Test]
    public async Task TestSolutionAsync_WithoutTargetFrameworks_PassesNoFilter()
    {
        var args = await TestSolutionAsync(targetFrameworks: null).ConfigureAwait(false);

        await Assert.That(args.Any(static arg => arg.StartsWith(FilterPrefix, StringComparison.Ordinal))).IsFalse();
    }

    // MSBuild splits a property argument at a semicolon, and takes the second part for another property.
    [Test]
    public async Task TestSolutionAsync_WithTargetFrameworks_PassesThemEscaped()
    {
        var args = await TestSolutionAsync(targetFrameworks: ["net9.0", "net8.0"]).ConfigureAwait(false);

        await Assert.That(args).Contains($"{FilterPrefix}net9.0%3Bnet8.0");
    }

    // MSBuild takes the last value a command line gives a property.
    [Test]
    public async Task TestSolutionAsync_WithTargetFrameworks_OverridesConfiguredArguments()
    {
        const string configured = $"{FilterPrefix}net48";

        var args = await TestSolutionAsync(targetFrameworks: ["net10.0"], configured).ConfigureAwait(false);

        await Assert.That(args.IndexOf($"{FilterPrefix}net10.0")).IsGreaterThan(args.IndexOf(configured));
    }

    [Test]
    public async Task TestSolutionAsync_DecodesTheOutputWithTheEncodingOfTheConsole()
    {
        var runner = new FakeProcessRunner();

        await TestSolutionAsync(runner, targetFrameworks: null).ConfigureAwait(false);

        await Assert.That(runner.Runs.Single().OutputEncoding).IsNull();
    }

    private static async Task<List<string>> TestSolutionAsync(
        IReadOnlyList<string>? targetFrameworks,
        params string[] configuredArgs)
    {
        var runner = new FakeProcessRunner();
        await TestSolutionAsync(runner, targetFrameworks, configuredArgs).ConfigureAwait(false);
        return [.. runner.Runs.Single().Args];
    }

    private static async Task TestSolutionAsync(
        FakeProcessRunner runner,
        IReadOnlyList<string>? targetFrameworks,
        params string[] configuredArgs)
    {
        using var home = new TempHome();
        home.WriteFile("Test.slnx", "<Solution />\n");
        var solution = new HomeDirectorySolutionContextFactory(home.Provider).Create();
        var config = new BuildvanaConfig { DotNet = new() { Test = new() { Args = configuredArgs } } };
        var service = new DotNetService(
            NullReporter.Instance,
            runner,
            new LocalPlatform(),
            new Lazy<VersionService>(static () => throw new InvalidOperationException("A test run reads no version.")),
            config);

        await service.TestSolutionAsync(solution, "Release", restore: false, build: false, targetFrameworks).ConfigureAwait(false);
    }
}
