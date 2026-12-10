// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Specifies what to do about one vulnerable package of one project.
/// </summary>
internal enum OverrideOutcome
{
    /// <summary>The project gets a reference to the package, at a new version outside every advisory.</summary>
    Override,

    /// <summary>
    /// The project gets a reference to the package, at the version stated by its <c>PackageVersion</c> item.
    /// </summary>
    Promote,

    /// <summary>
    /// Nothing is written, because the package sources list no version that ends the vulnerability within the
    /// update policy.
    /// </summary>
    NoFix,

    /// <summary>
    /// Nothing is written, because a reference or a <c>PackageVersion</c> item of the repository rules out an
    /// override.
    /// </summary>
    Blocked,
}
