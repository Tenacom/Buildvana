// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.ComponentModel;
using Buildvana.Core.Json.Schema;
using JetBrains.Annotations;

namespace Buildvana.Core.Configuration;

/// <summary>
/// Models the <c>documentation</c> section of a Buildvana configuration file.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record DocumentationJsonConfig
{
    // Segments separated by slashes, with an optional final slash, or nothing at all.
    // A segment does not start with a dot, so neither "." nor ".." can leave the site.
    private const string PreviewPathPattern = "^(?:[A-Za-z0-9_~-][A-Za-z0-9._~-]*(?:/|$))*$";

    /// <summary>
    /// Gets the path of the preview part of the documentation site, or <see langword="null"/> when the file does not state it.
    /// </summary>
    /// <value>
    /// <para>The path, relative to the site, such as <c>preview</c> or <c>preview/</c>. The schema accepts segments
    /// separated by <c>/</c>, with an optional final <c>/</c>.</para>
    /// <para>A segment holds ASCII letters, digits, and the characters <c>.</c>, <c>_</c>, <c>~</c>, and <c>-</c>. It
    /// does not start with a dot.</para>
    /// <para>The empty string means that the site has no preview part.</para>
    /// </value>
    [JsonSchemaExample("\"preview\"")]
    [JsonSchemaPattern(PreviewPathPattern)]
    [Description("Path of the preview part of the documentation site, relative to the site. A final slash is optional. Empty for a site with no preview part.")]
    public string? PreviewPath { get; init; }
}
