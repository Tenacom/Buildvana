// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Buildvana.Core.Testing;
using Louis.Processes;

// Does to a tool manifest what the .NET CLI does: writes the whole file again, with the line endings of the
// platform and no final newline. The caller picks the line endings, so that a test covers every platform on each.
internal sealed partial class DotNetToolSimulator(TempHome home, string platformNewLine)
{
    // The package id whose command fails, or null.
    public string? FailingId { get; init; }

    // Whether the failing command writes the tool manifest before it fails.
    public bool WritesBeforeFailing { get; init; }

    [GeneratedRegex("\"version\": \"[^\"]*\"", RegexOptions.CultureInvariant)]
    private static partial Regex VersionRegex { get; }

    public ProcessResult Run(string executable, IReadOnlyList<string> args)
    {
        if (args is ["new", "tool-manifest"])
        {
            WriteManifest("dotnet-tools.json", "{\n  \"version\": 1,\n  \"isRoot\": true,\n  \"tools\": {}\n}");
            return Result(0);
        }

        if (args is not ["tool", "update" or "install", var id, ..])
        {
            return Result(0);
        }

        var fails = id == FailingId;
        if (fails && !WritesBeforeFailing)
        {
            return Result(1);
        }

        var manifest = ArgumentAfter("--tool-manifest");
        var entry = $"\"version\": \"{ArgumentAfter("--version")}\"";
        var text = args[1] == "install"
            ? $"{{\n  \"version\": 1,\n  \"isRoot\": true,\n  \"tools\": {{\n    \"{id}\": {{\n      {entry}\n    }}\n  }}\n}}"
            : VersionRegex.Replace(home.ReadFile(manifest), entry);
        WriteManifest(manifest, text);

        return Result(fails ? 1 : 0);

        string ArgumentAfter(string option) => args.SkipWhile(arg => arg != option).ElementAt(1);

        ProcessResult Result(int exitCode)
            => new(CommandLineFormatter.Format(executable, args), exitCode, string.Empty, string.Empty, TimeSpan.Zero);
    }

    private void WriteManifest(string name, string text)
        => home.WriteFile(name, text.ReplaceLineEndings(platformNewLine).TrimEnd('\r', '\n'));
}
