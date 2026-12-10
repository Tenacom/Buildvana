// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core;
using Buildvana.Core.Configuration;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Json;
using Buildvana.Core.Testing;
using Buildvana.Tool.Services.Dependencies;
using NuGet.Versioning;

internal sealed class SdkPinWriterTests
{
    private const string GlobalJson = """
                                      {
                                        "sdk": {
                                          "version": "10.0.100"
                                        },
                                        "msbuild-sdks": {
                                          "Contoso.Sdk": "1.0.0",
                                          "Microsoft.Build.NoTargets": "3.7.134"
                                        }
                                      }
                                      """;

    [Test]
    public async Task Write_MovesAnMsBuildSdksEntry()
    {
        using var home = new TempHome();
        home.WriteFile("global.json", GlobalJson);
        Write(home, Moving("Contoso.Sdk", "1.0.0", "1.1.0", "global.json"));
        var written = home.ReadFile("global.json");
        await Assert.That(written).Contains("\"Contoso.Sdk\": \"1.1.0\"");
        await Assert.That(written).Contains("\"Microsoft.Build.NoTargets\": \"3.7.134\"");
        await Assert.That(written).Contains("\"version\": \"10.0.100\"");
    }

    [Test]
    public async Task Write_MovesTheVersionOfAnSdkDirective()
    {
        const string app = """
                           #:sdk Contoso.Sdk@1.0.0
                           #:package Serilog@3.0.0

                           Console.WriteLine("hello");
                           """;

        using var home = new TempHome();
        home.WriteFile("tools/build.cs", app);
        Write(home, Moving("Contoso.Sdk", "1.0.0", "1.1.0", "tools/build.cs"));
        var written = home.ReadFile("tools/build.cs");
        await Assert.That(written).Contains("#:sdk Contoso.Sdk@1.1.0");
        await Assert.That(written).Contains("#:package Serilog@3.0.0");
    }

    [Test]
    public async Task Write_LeavesAPinThatDoesNotMoveAlone()
    {
        using var home = new TempHome();
        home.WriteFile("global.json", GlobalJson);
        var pin = VersionDeclaration.Create(DependencyScope.Sdks, "Contoso.Sdk", "1.0.0", "global.json");
        Write(home, new VersionResolution { Declaration = pin, Policy = Policy(), State = VersionResolutionState.UpToDate });
        await Assert.That(home.ReadFile("global.json")).IsEqualTo(GlobalJson);
    }

    // The run read every pin from this file, so a file that states none of them changed after the read.
    // A report of the write would say that a pin moved, and the pin would stay.
    [Test]
    public async Task Write_WhenTheFileStatesNoPinThatMoves_Fails()
    {
        using var home = new TempHome();
        home.WriteFile("global.json", GlobalJson);

        // ReSharper disable once AccessToDisposedClosure // the assertion invokes the delegate before returning
        await Assert.That(() => Write(home, Moving("Fabrikam.Sdk", "1.0.0", "1.1.0", "global.json"))).Throws<BuildFailedException>();
        await Assert.That(home.ReadFile("global.json")).IsEqualTo(GlobalJson);
    }

    private static PackageUpdatePolicy Policy()
    {
        _ = PackageUpdatePolicy.TryParse("minor", out var policy);
        return policy;
    }

    private static VersionResolution Moving(string id, string from, string to, string file)
        => new() {
            Declaration = VersionDeclaration.Create(DependencyScope.Sdks, id, from, file),
            Policy = Policy(),
            State = VersionResolutionState.Updated,
            Target = NuGetVersion.Parse(to),
        };

    private static void Write(TempHome home, params VersionResolution[] pins)
        => new SdkPinWriter(home.Provider, new JsonHelper(), NullReporter.Instance).Write(pins);
}
