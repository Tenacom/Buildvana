// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

// A `dotnet build` invocation that a fake process runner recorded, with the text of the driver project it builds,
// or null when it builds a solution.
internal sealed record BuildInvocation(IReadOnlyList<string> Args, string? Project);
