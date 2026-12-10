// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Buildvana.Tool.Utilities;

partial class AppDirectiveEditor
{
    // VersionStart is -1 for a directive without a version text.
    private readonly record struct DirectiveMatch(AppDirective Directive, int VersionStart);
}
