// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Threading.Tasks;
using NuGet.Common;

namespace Buildvana.Tool.Services.Dependencies;

internal static partial class ProjectAssetsReader
{
    // Keeps the messages logged by LockFileFormat.Read for a file it cannot parse.
    // The reader states the reason only in these messages.
    private sealed class MessageCollector : LoggerBase
    {
        private readonly List<string> _messages = [];

        // The messages, with a leading space, to append to a message of bv. Empty when NuGet logged nothing.
        public string Summary => _messages.Count == 0 ? string.Empty : " " + string.Join(" ", _messages);

        public override void Log(ILogMessage message) => _messages.Add(message.Message);

        public override Task LogAsync(ILogMessage message)
        {
            Log(message);
            return Task.CompletedTask;
        }
    }
}
