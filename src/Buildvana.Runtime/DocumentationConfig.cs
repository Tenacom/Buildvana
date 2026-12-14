// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the settings of the documentation site. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record DocumentationConfig
{
    /// <summary>
    /// Gets the path of the preview part of the documentation site, relative to the site.
    /// </summary>
    /// <value>
    /// <para>The path, such as <c>preview/</c>. A path that is not empty ends with <c>/</c>, so append the path of a page
    /// to it without a separator.</para>
    /// <para>The empty string means that the site has no preview part.</para>
    /// <para>When the configuration states no path, the value is <c>preview/</c>.</para>
    /// </value>
    public string PreviewPath { get; init; } = "preview/";
}
