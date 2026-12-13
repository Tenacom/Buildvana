// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the settings of the repository that <c>bv release</c> publishes to. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record RepositoryConfig
{
    /// <summary>
    /// Gets the URL of the repository, or <see langword="null"/> when none is configured.
    /// </summary>
    /// <remarks>
    /// <para>When the value is <see langword="null"/>, <c>bv release</c> fails.</para>
    /// <para>The value may have the scp-like syntax of Git, such as <c>git@host:owner/repo</c>, which
    /// <see cref="System.Uri"/> cannot parse.</para>
    /// </remarks>
    [SuppressMessage(
        "Design",
        "CA1056:URI-like properties should not be strings",
        Justification = "Git accepts the scp-like syntax, such as git@host:owner/repo, which System.Uri cannot hold.")]
    public string? Url { get; init; }

    /// <summary>
    /// Gets the kind of Git host of the repository.
    /// </summary>
    /// <remarks>
    /// <para>The value is <see cref="HostKind.Auto"/> unless the configuration states a kind. It never holds the kind
    /// that <c>bv</c> detects.</para>
    /// </remarks>
    public HostKind Host { get; init; } = HostKind.Auto;
}
