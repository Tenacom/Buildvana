// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.HomeDirectory;
using Buildvana.Tool.Utilities;
using Louis.Diagnostics;
using Louis.Processes;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Moves .NET local tools to their target versions through <c>dotnet tool update</c>.
/// </summary>
internal sealed class ToolPinUpdater(IProcessRunner processRunner, IHomeDirectoryProvider home, IReporter reporter)
{
    /// <summary>
    /// Asynchronously updates each .NET local tool that moves, one at a time.
    /// </summary>
    /// <param name="resolutions">The resolutions of the version declarations of the .NET local tools.</param>
    /// <param name="cancellationToken">A token that, when signalled, ends the running <c>dotnet tool update</c>.</param>
    /// <returns>A task representing the ongoing operation.</returns>
    /// <exception cref="BuildFailedException">
    /// <para><c>dotnet tool update</c> failed for a tool.</para>
    /// <para>- or -</para>
    /// <para>A tool manifest could not be read.</para>
    /// <para>- or -</para>
    /// <para>A tool manifest could not be written.</para>
    /// </exception>
    /// <remarks>
    /// <para>Each update writes the tool manifest that has an entry for the tool.</para>
    /// <para>The tool manifest keeps its line endings, and its final newline or the lack of one. It keeps them
    /// also when the update of the tool fails.</para>
    /// <para>Each update also installs the tool.</para>
    /// <para>A target version may be below the current version. The method allows that downgrade.</para>
    /// <para>After a failure, the method updates no other tool.</para>
    /// </remarks>
    public async Task UpdateAsync(IReadOnlyList<VersionResolution> resolutions, CancellationToken cancellationToken = default)
    {
        Param.NotNull(resolutions);
        foreach (var move in DeclarationWriting.Moving(resolutions))
        {
            var version = move.Target.ToNormalizedString();
            reporter.Info($"Updating tool {move.Pin.Id} to {version}...");
            var options = new ProcessRunOptions { WorkingDirectory = home.HomeDirectory };

            // The .NET CLI writes the whole tool manifest again, with the line endings of the platform and no
            // final newline.
            var manifestPath = home.GetFullPath(move.Pin.DeclaringFile);
            var manifestFormat = ToolManifestFormat.Read(manifestPath);
            try
            {
                _ = await processRunner
                    .RunOrFailBuildAsync(DotNetMuxer.Path, ArgumentsFor(move.Pin, version, IsDowngrade(move)), options, cancellationToken)
                    .ConfigureAwait(false);
            }
            finally
            {
                manifestFormat.Apply(manifestPath);
            }
        }
    }

    private static bool IsDowngrade(PinMove move)
        => move.Pin.Version is { } current && VersionComparer.VersionRelease.Compare(move.Target, current) < 0;

    private static string[] ArgumentsFor(VersionDeclaration pin, string version, bool isDowngrade)
        => isDowngrade
            ? ["tool", "update", pin.Id, "--local", "--version", version, "--allow-downgrade", "--tool-manifest", pin.DeclaringFile]
            : ["tool", "update", pin.Id, "--local", "--version", version, "--tool-manifest", pin.DeclaringFile];
}
