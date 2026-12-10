// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Utilities;

/// <summary>
/// Represents the replacement of a range of characters of a text.
/// </summary>
/// <param name="Start">The index of the first replaced character.</param>
/// <param name="Length">The number of replaced characters.</param>
/// <param name="Text">The replacement text.</param>
internal readonly record struct TextEdit(int Start, int Length, string Text);
