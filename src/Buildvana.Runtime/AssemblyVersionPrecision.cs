// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Buildvana.Runtime;

/// <summary>
/// Specifies how many components of the version the assembly version carries.
/// </summary>
public enum AssemblyVersionPrecision
{
    /// <summary>The assembly version carries the major component alone, as in <c>2.0.0.0</c>.</summary>
    [JsonStringEnumMemberName("major")]
    Major,

    /// <summary>The assembly version carries the major and minor components, as in <c>2.1.0.0</c>.</summary>
    [JsonStringEnumMemberName("minor")]
    Minor,

    /// <summary>The assembly version carries the major, minor, and patch components, as in <c>2.1.5.0</c>.</summary>
    [JsonStringEnumMemberName("build")]
    Build,
}
