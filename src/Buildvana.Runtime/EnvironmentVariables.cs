// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;

namespace Buildvana.Runtime;

internal static class EnvironmentVariables
{
    public static string GetRequired(string name)
        => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
            ? value
            : throw new BuildvanaRuntimeException($"Required environment variable {name} is missing or empty.");
}
