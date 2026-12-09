// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

// ReSharper disable once NotAccessedPositionalProperty.Global // ToString shows Text when an assertion on Errors fails
internal sealed record SdkEvaluationError(string Code, string Text);
