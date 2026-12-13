// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Collections.ObjectModel;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the arguments and environment variables of a <c>dotnet</c> command that <c>bv</c> runs.
/// This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record DotNetInvocationConfig
{
    /// <summary>
    /// Gets the arguments that <c>bv</c> adds to the command line of <c>dotnet</c>.
    /// </summary>
    public IReadOnlyList<string> Args { get; init; } = [];

    /// <summary>
    /// Gets the environment variables that <c>bv</c> sets for <c>dotnet</c>, keyed by name.
    /// </summary>
    /// <remarks>
    /// <para>A <see langword="null"/> value removes the variable from the environment of <c>dotnet</c>.</para>
    /// </remarks>
    public IReadOnlyDictionary<string, string?> Env { get; init; } = ReadOnlyDictionary<string, string?>.Empty;
}
