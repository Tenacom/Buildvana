// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using NuGet.Protocol;
using NuGet.Versioning;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents one security advisory about a package.
/// </summary>
/// <param name="Url">The URL of the advisory.</param>
/// <param name="Severity">The severity of the advisory.</param>
/// <param name="AffectedVersions">The range of the affected versions.</param>
internal sealed record PackageAdvisory(Uri Url, PackageVulnerabilitySeverity Severity, VersionRange AffectedVersions);
