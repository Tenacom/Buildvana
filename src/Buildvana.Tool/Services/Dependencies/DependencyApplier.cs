// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Applies the resolution of a <c>bv dependencies</c> run to the files of the repository, scope by scope.
/// </summary>
/// <remarks>
/// <para>A failed step stops the run. The pins moved by earlier steps keep their target versions. A later run
/// finds them up to date, and moves the rest.</para>
/// </remarks>
internal sealed class DependencyApplier(
    PackageDeclarationWriter packages,
    ToolPinUpdater tools,
    SdkPinWriter sdks,
    NetSdkPinWriter netSdk)
{
    /// <summary>
    /// Asynchronously writes the target versions of every selected scope except <c>netsdk</c>.
    /// </summary>
    /// <param name="resolution">The resolution of the run.</param>
    /// <param name="scopes">The selected scopes.</param>
    /// <param name="cancellationToken">A token to cancel the update of the .NET local tools. The other scopes
    /// do not observe it.</param>
    /// <returns>A task representing the ongoing operation.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>A file could not be read or written.</para>
    /// <para>- or -</para>
    /// <para>A file no longer states any of the pins that move in it.</para>
    /// <para>- or -</para>
    /// <para><c>dotnet tool update</c> failed.</para>
    /// </exception>
    public async Task ApplyPinsAsync(
        DependencyResolution resolution,
        IReadOnlySet<DependencyScope> scopes,
        CancellationToken cancellationToken = default)
    {
        Guard.IsNotNull(resolution);
        Guard.IsNotNull(scopes);
        if (scopes.Contains(DependencyScope.Packages))
        {
            packages.Write(resolution.Packages);
        }

        if (scopes.Contains(DependencyScope.Tools))
        {
            await tools.UpdateAsync(resolution.Tools, cancellationToken).ConfigureAwait(false);
        }

        if (scopes.Contains(DependencyScope.Sdks))
        {
            sdks.Write(resolution.Sdks);
        }
    }

    /// <summary>
    /// Writes the .NET SDK version and <c>sdk.allowPrerelease</c> in <c>global.json</c>, if the <c>netsdk</c>
    /// scope is selected.
    /// </summary>
    /// <param name="resolution">The resolution of the run.</param>
    /// <param name="scopes">The selected scopes.</param>
    /// <exception cref="BuildFailedException">
    /// <para><c>global.json</c> could not be read or written.</para>
    /// <para>- or -</para>
    /// <para><c>sdk.allowPrerelease</c> in <c>global.json</c> is neither <c>true</c> nor <c>false</c>.</para>
    /// <para>- or -</para>
    /// <para><c>global.json</c> has changed since the run read it.</para>
    /// </exception>
    /// <remarks>
    /// <para>Call this method after every step that runs <c>dotnet</c>. The new .NET SDK version may not be
    /// installed. A <c>dotnet</c> command fails when no installed .NET SDK satisfies <c>global.json</c>.</para>
    /// </remarks>
    public void ApplyNetSdk(DependencyResolution resolution, IReadOnlySet<DependencyScope> scopes)
    {
        Guard.IsNotNull(resolution);
        Guard.IsNotNull(scopes);
        if (scopes.Contains(DependencyScope.NetSdk) && resolution.NetSdk is { } baseline)
        {
            netSdk.Write(baseline);
        }
    }
}
