// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.Diagnostics;
using Buildvana.Core.HomeDirectory;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Writes the transitive override files.
/// </summary>
internal sealed class SidecarWriter(IHomeDirectoryProvider home, IReporter reporter)
{
    /// <summary>
    /// Writes the transitive override files described by a plan.
    /// </summary>
    /// <param name="plan">The content of the transitive override files. A file without entries is
    /// removed.</param>
    /// <returns><see langword="true"/> if a file was written or removed; otherwise, <see langword="false"/>.
    /// A file with the same content on disk is not written again.</returns>
    /// <exception cref="BuildFailedException">A file could not be read, written, or removed.</exception>
    public bool Write(TransitiveOverridePlan plan)
    {
        Guard.IsNotNull(plan);
        var central = plan.Central.Count == 0 ? null : Compose(plan.Central, CentralItem);
        var changed = WriteOrRemove(home.GetFullPath(TransitiveOverrides.CentralFileName), central);
        foreach (var project in plan.Projects)
        {
            var content = project.Promotions.Count == 0 ? null : Compose(project.Promotions, ProjectItem);
            changed |= WriteOrRemove(TransitiveOverrides.ProjectFilePath(project.ProjectFullPath), content);
        }

        return changed;
    }

    // With the entries sorted by id and LF line endings, two runs with the same overrides write the same bytes on any platform.
    // A file that changes is one more file to review.
    private static string Compose(IReadOnlyList<PackageOverride> entries, Func<PackageOverride, string> item)
    {
        var items = string.Join(
            "\n",
            entries.OrderBy(static entry => entry.PackageId, StringComparer.OrdinalIgnoreCase).Select(item));

        return ComposeLines(items).ReplaceLineEndings("\n");
    }

    private static string ComposeLines(string items)
        => $"""
                <Project>

                  <!--
                    This file is generated and managed by `bv dependencies`.
                    DO NOT EDIT. Do not ignore in source control.

                    For more information see https://tenacom.github.io/Buildvana/bv/commands/dependency-management.html#transitive-overrides
                  -->

                  <ItemGroup>
                {items}
                  </ItemGroup>

                </Project>

                """;

    private static string CentralItem(PackageOverride entry)
    {
        Debug.Assert(entry.Version is not null, "OverrideLifecycle states a version for every central override.");
        return $"""    <PackageVersion Include="{Escape(entry.PackageId)}" Version="{Escape(entry.Version.ToNormalizedString())}" />""";
    }

    private static string ProjectItem(PackageOverride entry)
    {
        var version = entry.Version is null ? string.Empty : $" Version=\"{Escape(entry.Version.ToNormalizedString())}\"";
        return $"""    <PackageReference Include="{Escape(entry.PackageId)}"{version} PrivateAssets="all" />""";
    }

    private static string Escape(string value) => SecurityElement.Escape(value);

    private bool WriteOrRemove(string path, string? content)
    {
        try
        {
            return content is null ? RemoveFile(path) : WriteFile(path, content);
        }
        catch (Exception exception) when (exception.IsIORelatedException)
        {
            throw new BuildFailedException($"Could not write '{Name(path)}': {exception.Message}", exception);
        }
    }

    private bool RemoveFile(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        File.Delete(path);
        reporter.Detail($"Removed {Name(path)}, which has nothing left to state.");
        return true;
    }

    // A rewritten file invalidates the next restore, even with the same content.
    private bool WriteFile(string path, string content)
    {
        if (File.Exists(path) && string.Equals(File.ReadAllText(path), content, StringComparison.Ordinal))
        {
            return false;
        }

        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        reporter.Detail($"Wrote {Name(path)}.");
        return true;
    }

    private string Name(string path) => home.TryGetRelativePath(path, out var relative) ? relative : path;
}
