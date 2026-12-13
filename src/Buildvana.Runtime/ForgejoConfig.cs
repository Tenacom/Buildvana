// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Represents the settings of Forgejo as a Git host. This class cannot be inherited.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record ForgejoConfig
{
    /// <summary>
    /// Gets the name of the environment variable that holds the access token for Forgejo.
    /// </summary>
    /// <seealso cref="ForgejoConfigExtensions.GetToken"/>
    public string TokenEnv { get; init; } = "FORGEJO_TOKEN";
}
