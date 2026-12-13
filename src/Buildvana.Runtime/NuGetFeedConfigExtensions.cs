// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Runtime;

/// <summary>
/// Provides extension members for <see cref="NuGetFeedConfig"/>.
/// </summary>
#pragma warning disable CA1034 // Nested types should not be visible — false positive on C# 14 extension blocks; fixed in .NET 11, backport to .NET 10 requested in https://github.com/dotnet/sdk/issues/53984
#pragma warning disable CA1708 // Identifiers should differ by more than case — false positive on classes with C# 14 extension blocks; fixed in .NET 11, https://github.com/dotnet/sdk/issues/51716
public static class NuGetFeedConfigExtensions
{
    /// <param name="this">The feed.</param>
    extension(NuGetFeedConfig @this)
    {
        /// <summary>
        /// Gets the API key of the feed from the environment variable that <see cref="NuGetFeedConfig.ApiKeyEnv"/> names.
        /// </summary>
        /// <returns>The value of the environment variable.</returns>
        /// <exception cref="BuildvanaRuntimeException">
        /// <para>The environment variable is not set.</para>
        /// <para>- or -</para>
        /// <para>The value of the environment variable is the empty string.</para>
        /// </exception>
        // Not a property of NuGetFeedConfig: the record is serialized into the hook args files,
        // and a property would write the API key to disk.
        public string GetApiKey() => EnvironmentVariables.GetRequired(@this.ApiKeyEnv);
    }
}
