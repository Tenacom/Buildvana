// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Tool.Build;
using Buildvana.Tool.Infrastructure.Execution;

namespace Buildvana.Tool.Commands;

[ImplementsCommand("test", forwardsArguments: true, settingsType: typeof(TestSettings), usesSdk: true)]
[Description("Clean, restore, build all projects, and run tests.")]
internal sealed class TestCommand(BuildPipeline pipeline, TestSettings settings) : IBvCommand
{
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
    {
        await pipeline.RunThroughAsync(
            BuildStep.Test,
            targetFrameworks: settings.Frameworks,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        return ExitCodes.Success;
    }
}
