// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Runtime;

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Represents an additional package group, with the set of files selected by its pattern.
/// </summary>
/// <param name="Group">The additional package group.</param>
/// <param name="Files">The set of files selected by the <see cref="AdditionalPackagesConfig.Files"/> pattern of
/// <paramref name="Group"/>.</param>
internal sealed record AdditionalGroupMatch(AdditionalPackagesConfig Group, PathPatternSet Files);
