// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;

namespace Buildvana.Tool.Services.Dependencies;

/// <summary>
/// Represents the directives read from the file-based apps of a repository.
/// </summary>
/// <param name="Declarations">The version declarations stated in the directives.</param>
/// <param name="References">The package ids of the <c>#:package</c> directives without a version, each listed
/// once.</param>
internal sealed record DirectiveDeclarations(
    IReadOnlyList<VersionDeclaration> Declarations,
    IReadOnlyList<string> References)
{
    /// <summary>Gets an instance with no version declarations and no package ids.</summary>
    public static DirectiveDeclarations None { get; } = new([], []);
}
