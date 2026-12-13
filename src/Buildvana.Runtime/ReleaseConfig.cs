// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the settings of the releases of a repository. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record ReleaseConfig
{
    /// <summary>
    /// Gets the regular expressions of the branches that produce public releases.
    /// </summary>
    /// <value>The regular expressions, or an empty list when no branch produces public releases.</value>
    /// <remarks>
    /// <para>A branch matches a regular expression when the expression matches the whole short name of the branch,
    /// as if wrapped in <c>^(?:</c> and <c>)$</c>.</para>
    /// </remarks>
    public IReadOnlyList<string> Branches { get; init; } = [];

    /// <summary>
    /// Gets the build configuration of <c>bv release</c>, such as <c>Release</c>.
    /// </summary>
    public string Configuration { get; init; } = DotNetConfig.DefaultConfiguration;

    /// <summary>
    /// Gets a value indicating whether the public API files take part in the change to <c>VERSION</c> that
    /// <c>bv release</c> and <c>bv version advance</c> compute.
    /// </summary>
    public bool CheckPublicApi { get; init; } = true;

    /// <summary>
    /// Gets a value that specifies which releases update <c>CHANGELOG.md</c>.
    /// </summary>
    public ChangelogUpdates ChangelogUpdates { get; init; } = ChangelogUpdates.Stable;

    /// <summary>
    /// Gets the text of the new changelog section for a release whose "Unreleased changes" section is empty,
    /// or <see langword="null"/> when none is configured.
    /// </summary>
    /// <remarks>
    /// <para>When the value is <see langword="null"/>, a release that updates the changelog fails on an empty
    /// "Unreleased changes" section.</para>
    /// </remarks>
    public string? EmptyChangelog { get; init; }

    /// <summary>
    /// Gets a value indicating whether <c>bv release</c> rewrites the references to the packages it produced,
    /// after the build.
    /// </summary>
    public bool Dogfood { get; init; } = true;

    /// <summary>
    /// Gets a value indicating whether <c>bv release</c> tags and pushes without a release page, on a Git host
    /// that <c>bv</c> does not know.
    /// </summary>
    /// <remarks>
    /// <para>When the value is <see langword="false"/>, <c>bv release</c> fails on such a Git host.</para>
    /// </remarks>
    public bool AllowUnknownHost { get; init; }
}
