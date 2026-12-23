// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.Testing;
using Buildvana.Tool.Services;

internal sealed class ToolManifestFormatTests
{
    private const string FileName = "dotnet-tools.json";

    [Test]
    [Arguments("{\n}\n", "{\r\n  \"a\": 1\r\n}", "{\n  \"a\": 1\n}\n")]
    [Arguments("{\n}\n", "{\n  \"a\": 1\n}", "{\n  \"a\": 1\n}\n")]
    [Arguments("{\n}", "{\r\n  \"a\": 1\r\n}", "{\n  \"a\": 1\n}")]
    [Arguments("{\r\n}\r\n", "{\n  \"a\": 1\n}", "{\r\n  \"a\": 1\r\n}\r\n")]
    [Arguments("{\r\n}\r\n", "{\r\n  \"a\": 1\r\n}", "{\r\n  \"a\": 1\r\n}\r\n")]
    [Arguments("{\r\n}", "{\n  \"a\": 1\n}", "{\r\n  \"a\": 1\r\n}")]
    public async Task Apply_GivesTheFormatOfTheOriginalFile(string original, string rewritten, string expected)
        => await Assert.That(ReadThenApply(original, rewritten)).IsEqualTo(expected);

    // The first line ending counts for the whole file.
    [Test]
    [Arguments("{\n\r\n}\r\n", "{\n  \"a\": 1\n}\n")]
    [Arguments("{\r\n\n}\n", "{\r\n  \"a\": 1\r\n}\r\n")]
    public async Task Apply_AfterMixedLineEndings_UsesTheFirst(string original, string expected)
        => await Assert.That(ReadThenApply(original, "{\r\n  \"a\": 1\r\n}")).IsEqualTo(expected);

    [Test]
    public async Task Apply_AfterAFileOfOneLine_UsesLfWithoutFinalNewline()
        => await Assert.That(ReadThenApply("{}", "{\r\n  \"a\": 1\r\n}")).IsEqualTo("{\n  \"a\": 1\n}");

    [Test]
    public async Task Apply_AfterAMissingFile_UsesLfWithFinalNewline()
        => await Assert.That(ReadThenApply(null, "{\r\n  \"a\": 1\r\n}")).IsEqualTo("{\n  \"a\": 1\n}\n");

    // The .NET CLI writes no file when the version does not change.
    [Test]
    public async Task Apply_ToAFileNobodyChanged_LeavesItAlone()
    {
        const string mixed = "{\n\r\n}\n\n";
        await Assert.That(ReadThenApply(mixed, mixed)).IsEqualTo(mixed);
    }

    [Test]
    public async Task Apply_ToAMissingFile_CreatesNone()
    {
        using var home = new TempHome();
        var path = home.GetFullPath(FileName);
        ToolManifestFormat.Read(path).Apply(path);
        await Assert.That(File.Exists(path)).IsFalse();
    }

    private static string ReadThenApply(string? original, string rewritten)
    {
        using var home = new TempHome();
        if (original is not null)
        {
            home.WriteFile(FileName, original);
        }

        var path = home.GetFullPath(FileName);
        var format = ToolManifestFormat.Read(path);
        home.WriteFile(FileName, rewritten);
        format.Apply(path);
        return home.ReadFile(FileName);
    }
}
