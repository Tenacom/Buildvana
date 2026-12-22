// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Testing;
using Buildvana.Runtime;
using Buildvana.Tool.Infrastructure;
using Buildvana.Tool.Services;
using Buildvana.Tool.Services.Platforms;
using Buildvana.Tool.Services.Versioning;
using Buildvana.Tool.Utilities;
using Louis.Processes;
using TUnit.Core.Enums;

// On Windows, an app built by the current "dotnet run" can start with another code page than an app built before.
// Each test of the encoding therefore runs the app twice.
[NotInParallel]
[Timeout(120_000)]
internal sealed class DotNetServiceFileBasedAppTests
{
    private const string AccentedLetters = "àèìòù";

    // This test can fail only where the OEM code page of the system is not 65001.
    [Test]
    public async Task RunFileBasedAppAsync_OnUtf8Console_CapturesCharactersOutsideAscii(CancellationToken cancellationToken)
    {
        using var encodingScope = new ConsoleEncodingScope();

        var (builtNow, builtBefore) = await RunTwiceAsync(useDefaultEncoding: false, cancellationToken).ConfigureAwait(false);

        await Assert.That(builtNow).IsEqualTo(AccentedLetters);
        await Assert.That(builtBefore).IsEqualTo(AccentedLetters);
    }

    [Test]
    [RunOn(OS.Windows)]
    public async Task RunFileBasedAppAsync_OnConsoleWithDefaultEncoding_CapturesCharactersOutsideAscii(CancellationToken cancellationToken)
    {
        // Code page 437 has all the accented letters, and encodes them differently from UTF-8.
        var codePage437 = await Assert.That(CodePagesEncodingProvider.Instance.GetEncoding(437)).IsNotNull();
        var originalEncoding = Console.OutputEncoding;
        Console.OutputEncoding = codePage437;
        try
        {
            var (builtNow, builtBefore) = await RunTwiceAsync(useDefaultEncoding: true, cancellationToken).ConfigureAwait(false);

            await Assert.That(builtNow).IsEqualTo(AccentedLetters);
            await Assert.That(builtBefore).IsEqualTo(AccentedLetters);
        }
        finally
        {
            Console.OutputEncoding = originalEncoding;
        }
    }

    [Test]
    public async Task RunFileBasedAppAsync_WithProjectFileInWorkingDirectory_RunsApp(CancellationToken cancellationToken)
    {
        using var home = new TempHome();
        home.WriteFile("project.csproj", "<Project />");
        home.WriteFile("apps/app.cs", """Console.WriteLine("app");""");
        var appPath = home.GetFullPath("apps/app.cs");
        var artifactsDirectory = await Assert.That(FileBasedAppHelper.GetArtifactsDirectory(appPath)).IsNotNull();
        try
        {
            var result = await CreateService()
                .RunFileBasedAppAsync(appPath, workingDirectory: home.RootPath, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            await Assert.That(result.StandardOutput.TrimEnd()).IsEqualTo("app");
        }
        finally
        {
            TestDirectory.Delete(artifactsDirectory);
        }
    }

    // Returns the text captured from the run that builds the app, and from a run of the app built before.
    private static async Task<(string BuiltNow, string BuiltBefore)> RunTwiceAsync(
        bool useDefaultEncoding,
        CancellationToken cancellationToken)
    {
        using var home = new TempHome();
        home.WriteFile("app.cs", $"""Console.WriteLine("{AccentedLetters}");""");
        var appPath = home.GetFullPath("app.cs");
        var artifactsDirectory = await Assert.That(FileBasedAppHelper.GetArtifactsDirectory(appPath)).IsNotNull();

        // For a UI language other than English, "dotnet run" can set the console to UTF-8 on every run.
        var environment = new Dictionary<string, string?> {
            ["DOTNET_CLI_UI_LANGUAGE"] = "en-US",
            ["DOTNET_CLI_CONSOLE_USE_DEFAULT_ENCODING"] = useDefaultEncoding ? "1" : null,
        };
        var service = CreateService();
        try
        {
            var builtNow = await service.RunFileBasedAppAsync(appPath, environment, home.RootPath, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            var builtBefore = await service.RunFileBasedAppAsync(appPath, environment, home.RootPath, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return (builtNow.StandardOutput.TrimEnd(), builtBefore.StandardOutput.TrimEnd());
        }
        finally
        {
            TestDirectory.Delete(artifactsDirectory);
        }
    }

    private static DotNetService CreateService()
        => new(
            NullReporter.Instance,
            new ProcessRunner(),
            new LocalPlatform(),
            new Lazy<VersionService>(static () => throw new InvalidOperationException("Running an app reads no version.")),
            new BuildvanaConfig());
}
