// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Tool.Utilities;
using Louis.Processes;
using TUnit.Assertions.Enums;

internal sealed class ProcessFailureMessageTests
{
    [Test]
    public async Task Format_StatesTheExitCodeAndTheCommandLine()
    {
        var result = new ProcessResult("tool --flag", 9, string.Empty, string.Empty, TimeSpan.Zero);

        var lines = Lines(ProcessFailureMessage.Format("tool", result));

        await Assert.That(lines).IsEquivalentTo(
            ["Command 'tool' exited with code 9.", "=== full command line ===", "tool --flag"],
            CollectionOrdering.Matching);
    }

    [Test]
    public async Task Format_ShowsAShortStreamWhole()
    {
        var result = new ProcessResult("tool", 1, Text(1, 3), Text(4, 5), TimeSpan.Zero);

        var lines = Lines(ProcessFailureMessage.Format("tool", result));

        await Assert.That(lines[3..]).IsEquivalentTo(
            ["=== stdout ===", "line 1", "line 2", "line 3", "=== stderr ===", "line 4", "line 5"],
            CollectionOrdering.Matching);
    }

    [Test]
    public async Task Format_ClipsALongStream()
    {
        var result = new ProcessResult("tool", 1, Text(1, 50), string.Empty, TimeSpan.Zero);

        var lines = Lines(ProcessFailureMessage.Format("tool", result));

        string[] expected = [
            "=== stdout (50 total lines, displaying first 20 and last 20) ===",
            .. NumberedLines(1, 20),
            "=== ... 10 lines truncated ... ===",
            .. NumberedLines(31, 50),
        ];
        await Assert.That(lines[3..]).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    // A placeholder line in place of one omitted line would save nothing.
    [Test]
    public async Task Format_ShowsWholeAStreamOfOneLineAboveTheLimit()
    {
        var result = new ProcessResult("tool", 1, string.Empty, Text(1, 41), TimeSpan.Zero);

        var lines = Lines(ProcessFailureMessage.Format("tool", result));

        await Assert.That(lines[3..]).IsEquivalentTo(["=== stderr ===", .. NumberedLines(1, 41)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Format_OfATextWithoutAFinalLineTerminator_EndsItsLastLine()
    {
        var result = new ProcessResult("tool", 1, "a\nb", "c", TimeSpan.Zero);

        var lines = Lines(ProcessFailureMessage.Format("tool", result));

        await Assert.That(lines[3..]).IsEquivalentTo(["=== stdout ===", "a", "b", "=== stderr ===", "c"], CollectionOrdering.Matching);
    }

    private static string[] Lines(string message)
        => message.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private static string Text(int first, int last)
        => string.Concat(NumberedLines(first, last).Select(static line => line + Environment.NewLine));

    private static IEnumerable<string> NumberedLines(int first, int last)
        => Enumerable.Range(first, last - first + 1).Select(static number => $"line {number}");
}
