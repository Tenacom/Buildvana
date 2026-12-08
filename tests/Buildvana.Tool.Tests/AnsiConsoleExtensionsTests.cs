// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Tool.Infrastructure;
using Buildvana.Tool.Infrastructure.Execution;
using Spectre.Console;

internal sealed class AnsiConsoleExtensionsTests
{
    [Test]
    public async Task RemoveWidthLimitWhenRedirected_OnRedirectedOutput_RemovesTheLimit()
    {
        var writer = new StringWriter();
        var console = CreateConsole(new AnsiConsoleOutput(writer));

        console.RemoveWidthLimitWhenRedirected();

        await Assert.That(console.Profile.Width).IsEqualTo(int.MaxValue);
    }

    [Test]
    public async Task RemoveWidthLimitWhenRedirected_OnRedirectedOutput_WritesALongLineWhole()
    {
        var writer = new StringWriter();
        var console = CreateConsole(new AnsiConsoleOutput(writer));
        var line = string.Join(' ', Enumerable.Repeat("word", 50));

        console.RemoveWidthLimitWhenRedirected();
        console.WriteLine(line);

        await Assert.That(Lines(writer)).IsEquivalentTo([line]);
    }

    [Test]
    public async Task RemoveWidthLimitWhenRedirected_OnTerminal_KeepsTheWidthOfTheTerminal()
    {
        var console = CreateConsole(new FakeTerminalOutput(TextWriter.Null, 120));

        console.RemoveWidthLimitWhenRedirected();

        await Assert.That(console.Profile.Width).IsEqualTo(120);
    }

    [Test]
    public async Task RemoveWidthLimitWhenRedirected_OnRedirectedOutput_WritesEachRowOfTheHelpOnOneLine()
    {
        var writer = new StringWriter();
        var console = CreateConsole(new AnsiConsoleOutput(writer));

        console.RemoveWidthLimitWhenRedirected();
        new BvHelpRenderer(console).WriteRootHelp();

        // Every global option has a long name. A row broken across lines leaves a line of description alone.
        var rows = Lines(writer).SkipWhile(static l => l != "GLOBAL OPTIONS:").Skip(1).TakeWhile(static l => l.Length > 0).ToList();
        await Assert.That(rows).IsNotEmpty();
        foreach (var row in rows)
        {
            await Assert.That(row).Contains("--");
        }
    }

    private static IAnsiConsole CreateConsole(IAnsiConsoleOutput output)
        => AnsiConsole.Create(new AnsiConsoleSettings {
            Ansi = AnsiSupport.No,
            ColorSystem = ColorSystemSupport.NoColors,
            Out = output,
        });

    private static string[] Lines(StringWriter writer)
        => writer.ToString().ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
}
