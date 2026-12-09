// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using NuGet.Versioning;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// The running bv's own version, parsed once from the assembly's informational version.
/// </summary>
internal static class OwnVersion
{
    /// <summary>
    /// Gets the version of the running bv. The value keeps the build metadata of the informational version, such
    /// as <c>+0123456789</c>, which no comparison reads. The versions that bv writes to a file or prints in a
    /// message come from <see cref="NuGetVersion.ToNormalizedString"/>, which leaves the metadata out.
    /// </summary>
    public static NuGetVersion Value { get; } = NuGetVersion.Parse(ThisAssembly.AssemblyInformationalVersion);
}
