// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Converts the scope options of a command line to scopes.
/// </summary>
internal static class DependencyScopeFlags
{
    /// <summary>
    /// Returns the scopes whose options are set.
    /// </summary>
    /// <param name="netSdk"><see langword="true"/> to include the <c>netsdk</c> scope; otherwise, <see langword="false"/>.</param>
    /// <param name="sdks"><see langword="true"/> to include the <c>sdks</c> scope; otherwise, <see langword="false"/>.</param>
    /// <param name="tools"><see langword="true"/> to include the <c>tools</c> scope; otherwise, <see langword="false"/>.</param>
    /// <param name="packages"><see langword="true"/> to include the <c>packages</c> scope; otherwise, <see langword="false"/>.</param>
    /// <returns>The scopes, in the order of <see cref="DependencyScope"/>.</returns>
    public static IReadOnlyList<DependencyScope> Of(bool netSdk, bool sdks, bool tools, bool packages)
    {
        var scopes = new List<DependencyScope>();
        if (netSdk)
        {
            scopes.Add(DependencyScope.NetSdk);
        }

        if (sdks)
        {
            scopes.Add(DependencyScope.Sdks);
        }

        if (tools)
        {
            scopes.Add(DependencyScope.Tools);
        }

        if (packages)
        {
            scopes.Add(DependencyScope.Packages);
        }

        return scopes;
    }
}
