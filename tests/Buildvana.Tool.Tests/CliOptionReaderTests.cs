// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core;
using Buildvana.Tool.CommandLine;

internal sealed class CliOptionReaderTests
{
    [Test]
    public async Task ReadFlag_ReturnsTrueAndConsumes_WhenLongNamePresent()
    {
        var reader = new CliOptionReader(["--nologo", "build"]);
        var found = reader.ReadFlag("--nologo");
        await Assert.That(found).IsTrue();
        await Assert.That(Join(reader.Remaining)).IsEqualTo("build");
    }

    [Test]
    public async Task ReadFlag_ReturnsTrue_WhenShortNamePresent()
    {
        var reader = new CliOptionReader(["-x"]);
        var found = reader.ReadFlag("--example", "-x");
        await Assert.That(found).IsTrue();
        await Assert.That(reader.Remaining.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ReadFlag_ReturnsFalse_WhenAbsent()
    {
        var reader = new CliOptionReader(["build"]);
        var found = reader.ReadFlag("--nologo");
        await Assert.That(found).IsFalse();
        await Assert.That(Join(reader.Remaining)).IsEqualTo("build");
    }

    [Test]
    public async Task ReadFlag_IsCaseInsensitive()
    {
        var reader = new CliOptionReader(["--NoLogo"]);
        var found = reader.ReadFlag("--nologo");
        await Assert.That(found).IsTrue();
    }

    [Test]
    public async Task ReadValue_ReadsSpaceSeparatedForm()
    {
        var reader = new CliOptionReader(["--verbosity", "detailed", "build"]);
        var value = reader.ReadValue("--verbosity", "-v");
        await Assert.That(value).IsEqualTo("detailed");
        await Assert.That(Join(reader.Remaining)).IsEqualTo("build");
    }

    [Test]
    public async Task ReadValue_ReadsInlineForm()
    {
        var reader = new CliOptionReader(["--verbosity=detailed", "build"]);
        var value = reader.ReadValue("--verbosity", "-v");
        await Assert.That(value).IsEqualTo("detailed");
        await Assert.That(Join(reader.Remaining)).IsEqualTo("build");
    }

    [Test]
    public async Task ReadValue_ReadsShortInlineForm()
    {
        var reader = new CliOptionReader(["-v=detailed"]);
        var value = reader.ReadValue("--verbosity", "-v");
        await Assert.That(value).IsEqualTo("detailed");
        await Assert.That(reader.Remaining.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ReadValue_IsCaseInsensitive()
    {
        var reader = new CliOptionReader(["--Verbosity", "detailed"]);
        var value = reader.ReadValue("--verbosity", "-v");
        await Assert.That(value).IsEqualTo("detailed");
    }

    [Test]
    public async Task ReadValue_LastOccurrenceWins()
    {
        var reader = new CliOptionReader(["-v", "quiet", "--verbosity", "detailed"]);
        var value = reader.ReadValue("--verbosity", "-v");
        await Assert.That(value).IsEqualTo("detailed");
        await Assert.That(reader.Remaining.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ReadValue_ReturnsNull_WhenAbsent()
    {
        var reader = new CliOptionReader(["build"]);
        var value = reader.ReadValue("--verbosity", "-v");
        await Assert.That(value).IsNull();
        await Assert.That(Join(reader.Remaining)).IsEqualTo("build");
    }

    [Test]
    public async Task ReadValue_Throws_WhenSpaceFormHasNoValue()
    {
        await Assert.That(() => _ = new CliOptionReader(["build", "--verbosity"]).ReadValue("--verbosity", "-v"))
            .Throws<BuildFailedException>();
    }

    [Test]
    public async Task ReadValues_ReadsEveryOccurrenceInCommandLineOrder()
    {
        var reader = new CliOptionReader(["--framework", "net48", "--nologo", "-f=net10.0", "--FRAMEWORK=net8.0"]);
        var values = reader.ReadValues("--framework", "-f");
        await Assert.That(Join(values)).IsEqualTo("net48|net10.0|net8.0");
        await Assert.That(Join(reader.Remaining)).IsEqualTo("--nologo");
    }

    [Test]
    public async Task ReadValues_ReturnsEmptyList_WhenAbsent()
    {
        var reader = new CliOptionReader(["--nologo"]);
        var values = reader.ReadValues("--framework", "-f");
        await Assert.That(values).IsEmpty();
        await Assert.That(Join(reader.Remaining)).IsEqualTo("--nologo");
    }

    [Test]
    public async Task ReadValues_ReturnsBlankValuesAsGiven()
    {
        var reader = new CliOptionReader(["-f=", "--framework", "   "]);
        var values = reader.ReadValues("--framework", "-f");
        await Assert.That(Join(values)).IsEqualTo("|   ");
        await Assert.That(reader.Remaining).IsEmpty();
    }

    [Test]
    public async Task ReadValues_Throws_WhenAnOccurrenceHasNoValue()
    {
        await Assert.That(() => _ = new CliOptionReader(["-f", "net48", "-f"]).ReadValues("--framework", "-f"))
            .Throws<BuildFailedException>()
            .WithMessage("Option '-f' requires a value.", StringComparison.Ordinal);
    }

    [Test]
    public async Task ReadBoolValue_ReadsSpaceSeparatedForm()
    {
        var reader = new CliOptionReader(["--dogfood", "true", "build"]);
        var value = reader.ReadBoolValue("--dogfood");
        await Assert.That(value).IsTrue();
        await Assert.That(Join(reader.Remaining)).IsEqualTo("build");
    }

    [Test]
    public async Task ReadBoolValue_ReadsInlineForm()
    {
        var reader = new CliOptionReader(["--dogfood=false"]);
        var value = reader.ReadBoolValue("--dogfood");
        await Assert.That(value).IsFalse();
        await Assert.That(reader.Remaining.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ReadBoolValue_IsCaseInsensitiveOnValue()
    {
        var reader = new CliOptionReader(["--dogfood", "TRUE"]);
        var value = reader.ReadBoolValue("--dogfood");
        await Assert.That(value).IsTrue();
    }

    [Test]
    public async Task ReadBoolValue_ReturnsNull_WhenAbsent()
    {
        var reader = new CliOptionReader(["build"]);
        var value = reader.ReadBoolValue("--dogfood");
        await Assert.That(value).IsNull();
        await Assert.That(Join(reader.Remaining)).IsEqualTo("build");
    }

    [Test]
    public async Task ReadBoolValue_Throws_WhenValueIsNotBoolean()
    {
        await Assert.That(() => _ = new CliOptionReader(["--dogfood", "yes"]).ReadBoolValue("--dogfood"))
            .Throws<BuildFailedException>();
    }

    [Test]
    public async Task ReadBoolValue_Throws_WhenValueIsBlank()
    {
        await Assert.That(() => _ = new CliOptionReader(["--dogfood="]).ReadBoolValue("--dogfood"))
            .Throws<BuildFailedException>()
            .WithMessage("Invalid value '' for --dogfood. Expected 'true' or 'false'.", StringComparison.Ordinal);
    }

    [Test]
    public async Task Remaining_PreservesOrderOfUnconsumedTokens()
    {
        var reader = new CliOptionReader(["-c", "Debug", "--nologo", "--bump", "minor"]);
        _ = reader.ReadFlag("--nologo");
        await Assert.That(Join(reader.Remaining)).IsEqualTo("-c|Debug|--bump|minor");
    }

    [Test]
    public async Task RemainingIndices_TellOneOccurrenceOfATokenFromAnother()
    {
        var reader = new CliOptionReader(["--verbosity", "detailed", "--nologo", "detailed"]);
        _ = reader.ReadValue("--verbosity", "-v");
        _ = reader.ReadFlag("--nologo");
        await Assert.That(Join(reader.Remaining)).IsEqualTo("detailed");
        await Assert.That(string.Join('|', reader.RemainingIndices)).IsEqualTo("3");
    }

    private static string Join(IReadOnlyList<string> tokens) => string.Join('|', tokens);
}
