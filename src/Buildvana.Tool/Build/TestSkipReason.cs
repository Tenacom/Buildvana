// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Build;

/// <summary>
/// Specifies why <c>bv test</c> does not run the tests of a <see cref="TestApplication"/>.
/// </summary>
internal enum TestSkipReason
{
    /// <summary>The test application needs an operating system other than the operating system of the host.</summary>
    /// <remarks>
    /// <para>A test application needs Windows when its target framework is a .NET Framework one, such as <c>net48</c>.
    /// It also needs Windows when its target framework is a .NET one for the Windows platform, such as <c>net10.0-windows</c>.</para>
    /// <para>A test application needs macOS when its target framework is a .NET one for macOS, Mac Catalyst, iOS, or tvOS,
    /// such as <c>net10.0-ios</c>.</para>
    /// <para>A test application for another platform, such as Android, never gets this reason.</para>
    /// </remarks>
    UnsupportedHost,

    /// <summary>The target framework of the test application is not one of the requested target frameworks.</summary>
    NotRequested,
}
