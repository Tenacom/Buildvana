// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Diagnostics.CodeAnalysis;

namespace Buildvana.Sdk.Internal;

// Stops RewriteDocumentationLinks with a diagnostic that concerns the whole documentation site, or a file of it.
[SuppressMessage(
    "Design",
    "CA1064:Exceptions should be public",
    Justification = "RewriteDocumentationLinks catches it, so it never leaves the assembly.")]
[SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "A standard constructor would create an exception without its diagnostic.")]
internal sealed class DocumentationDiagnosticException(
    DocumentationDiagnostic diagnostic,
    Exception? innerException = null)
    : Exception(diagnostic.Message, innerException)
{
    public DocumentationDiagnostic Diagnostic { get; } = diagnostic;
}
