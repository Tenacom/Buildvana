// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Services.Dependencies;

// Diagnostic codes reported while managing dependencies. Documented in docs/05-bv/04-diagnostics.md
// (dependency management, BV1200-BV1299).
internal static class DiagnosticCodes
{
    public const string UnknownPackage = "BV1200";
    public const string UnknownVersion = "BV1201";
    public const string UnknownNetSdkVersion = "BV1202";
    public const string NoSuchPin = "BV1203";
    public const string CannotManageBuildvanaVersion = "BV1204";
}
