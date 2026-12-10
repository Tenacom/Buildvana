// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

/// <summary>
/// Represents a step of a <c>bv dependencies</c> run, with the content of <c>global.json</c> at that step.
/// </summary>
/// <param name="Name">The name of the step: <c>tool</c> for <c>dotnet tool update</c>, or <c>hook</c> for the
/// hook.</param>
/// <param name="GlobalJson">The content of <c>global.json</c> at the time of the step.</param>
internal sealed record DependencyUpdateStep(string Name, string GlobalJson);
