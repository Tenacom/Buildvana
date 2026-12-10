// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Tool.Infrastructure.Execution;
using Buildvana.Tool.Services.SelfUpdate;
using Spectre.Console;

namespace Buildvana.Tool.Subcommands;

[ImplementsCommand("self-update", settingsType: typeof(SelfUpdateSettings))]
[Description("Update the repository's Buildvana versions (tool manifest, global.json, MSBuild files, file-based apps, "
    + "files of additional package groups, schema reference of buildvana.jsonc) to a single version: "
    + "the latest version on the package sources, or the one --preview, --repair, or --to picks. "
    + "Unlike a canonical self-update, it changes the repository, never this binary.")]
internal sealed class SelfUpdateCommand(SelfVersionService selfVersion, SelfUpdateSettings settings, IAnsiConsole console) : IBvCommand
{
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
    {
        var request = new SelfUpdateRequest {
            To = settings.ResolveTo(),
            Preview = settings.Preview,
            Repair = settings.Repair,
            Force = settings.Force,
        };
        var (exitCode, summary) = await selfVersion.UpdateRepositoryAsync(request, cancellationToken).ConfigureAwait(false);
        if (summary is null)
        {
            // Handed off: the target version printed the summary, and its exit code is the outcome.
            return exitCode;
        }

        // The summary is the command's deliverable, not narration: it goes to the console unconditionally,
        // regardless of verbosity, like the report of `bv version show`.
        console.WriteLine(summary.ToolManifestLine);
        console.WriteLine(summary.GlobalJsonLine);
        foreach (var line in summary.OtherFileLines)
        {
            console.WriteLine(line);
        }

        if (summary.ConfigFileLine is not null)
        {
            console.WriteLine(summary.ConfigFileLine);
        }

        return exitCode;
    }
}
