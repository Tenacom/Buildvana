// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Buildvana.Core;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.HomeDirectory;
using Buildvana.Core.Json;
using Buildvana.Tool.Utilities;
using CommunityToolkit.Diagnostics;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Writes the .NET SDK version and <c>sdk.allowPrerelease</c> in <c>global.json</c>.
/// </summary>
internal sealed class NetSdkPinWriter(IHomeDirectoryProvider home, IJsonHelper jsonHelper, IReporter reporter)
{
    private const string SdkSectionName = "sdk";
    private const string VersionMemberName = "version";
    private const string AllowPrereleaseMemberName = "allowPrerelease";

    /// <summary>
    /// Writes the target version of the .NET SDK baseline, and sets <c>sdk.allowPrerelease</c> to match its
    /// update policy.
    /// </summary>
    /// <param name="resolution">The resolution of the .NET SDK baseline.
    /// <see cref="NetSdkResolution.WritesAllowPrerelease"/> decides whether the method writes
    /// <c>sdk.allowPrerelease</c>.</param>
    /// <exception cref="BuildFailedException">
    /// <para><c>global.json</c> could not be read or written.</para>
    /// <para>- or -</para>
    /// <para><c>sdk.allowPrerelease</c> in <c>global.json</c> is neither <c>true</c> nor <c>false</c>.</para>
    /// <para>- or -</para>
    /// <para><c>global.json</c> has changed since the run read it.</para>
    /// </exception>
    public void Write(NetSdkResolution resolution)
    {
        Guard.IsNotNull(resolution);
        var path = home.GetFullPath(GlobalJsonDeclarationReader.RelativePath);
        if (resolution.Target is { } target)
        {
            var stated = jsonHelper.RewriteStringValues(
                path,
                (propertyPath, currentValue) => propertyPath is [SdkSectionName, VersionMemberName]
                    ? VersionTextWriter.Restate(currentValue, target)
                    : null);

            BuildFailedException.ThrowIfNot(stated, $"{path} no longer states a .NET SDK version this run can move.");
            reporter.Detail($"Stated .NET SDK {target.ToNormalizedString()} in {GlobalJsonDeclarationReader.RelativePath}.");
        }

        if (!resolution.WritesAllowPrerelease)
        {
            return;
        }

        var allowPrerelease = resolution.Policy.AllowPrerelease;
        if (resolution.Baseline.AllowPrerelease is null)
        {
            // A value that is neither true nor false gives the baseline no allowPrerelease.
            // The insertion then finds the property in place, and fails.
            var inserted = jsonHelper.InsertProperty(
                path,
                [SdkSectionName],
                AllowPrereleaseMemberName,
                JsonValue.Create(allowPrerelease));

            BuildFailedException.ThrowIfNot(inserted, $"{path} states {AllowPrereleaseMemberName} as neither true nor false.");
        }
        else
        {
            var rewritten = jsonHelper.RewriteBooleanValues(
                path,
                (propertyPath, _) => propertyPath is [SdkSectionName, AllowPrereleaseMemberName] ? allowPrerelease : null);

            BuildFailedException.ThrowIfNot(rewritten, $"{path} no longer states {AllowPrereleaseMemberName} as a boolean.");
        }

        reporter.Detail($"Stated {AllowPrereleaseMemberName} as {allowPrerelease} in {GlobalJsonDeclarationReader.RelativePath}.");
    }
}
