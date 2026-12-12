// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Tool.Build;
using Buildvana.Tool.Infrastructure.Execution;

namespace Buildvana.Tool.Commands;

[ImplementsCommand("build", forwardsArguments: true, settingsType: typeof(BuildSettings), usesSdk: true)]
[Description("Clean, restore, and build all projects.")]
internal sealed class BuildCommand(BuildPipeline pipeline, BuildSettings settings) : IBvCommand
{
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
    {
        await pipeline.RunThroughAsync(
            BuildStep.Build,
            targetFrameworks: settings.Frameworks,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return ExitCodes.Success;
    }
}
