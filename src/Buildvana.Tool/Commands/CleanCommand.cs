// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Tool.Build;
using Buildvana.Tool.Infrastructure.Execution;

namespace Buildvana.Tool.Commands;

[ImplementsCommand("clean", settingsType: typeof(CleanSettings))]
[Description("Wipe the named areas: build output, artifacts, test results, scratch files, and caches.")]
internal sealed class CleanCommand(CleanSettings settings, BuildPipeline pipeline) : IBvCommand
{
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
    {
        await pipeline.CleanAsync(settings.Areas, cancellationToken).ConfigureAwait(false);
        return ExitCodes.Success;
    }
}
