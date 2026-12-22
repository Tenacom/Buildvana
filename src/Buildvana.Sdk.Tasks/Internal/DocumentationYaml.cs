// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.IO;
using Meziantou.Framework.Yaml;
using Meziantou.Framework.Yaml.Nodes;

namespace Buildvana.Sdk.Internal;

// Reads YAML with the options of YamlDocumentLoader in Meziantou.DocumentationGenerator, so that a document the generator
// rejects throws here too:
// https://github.com/meziantou/Meziantou.DocumentationGenerator/blob/main/src/Meziantou.DocumentationGenerator/Content/YamlDocumentLoader.cs
internal static class DocumentationYaml
{
    private static readonly YamlSerializerOptions Options = new() { MaxDepth = 32, AllowAnchors = false, AllowAliases = false };

    // When the text is not valid YAML, throws DocumentationDiagnosticException with the diagnostic that createDiagnostic returns
    // for the reason, at the line and column of the error. firstLine is the line of the file where the text starts.
    public static YamlMapping? LoadMapping(
        string text,
        int firstLine,
        Func<string, DocumentationDiagnostic> createDiagnostic)
    {
        try
        {
            var stream = YamlStream.Load(new StringReader(text), Options);
            return stream.Count > 0 ? stream[0].Contents as YamlMapping : null;
        }
        catch (YamlException e)
        {
            // Mark counts lines and columns from 0.
            var diagnostic = createDiagnostic(GetReason(e)) with { Line = firstLine + e.Start.Line, Column = e.Start.Column + 1 };
            throw new DocumentationDiagnosticException(diagnostic, e);
        }
    }

    public static string? GetString(YamlMapping mapping, string key)
        => mapping.TryGetValue(key, out var value) && value is YamlValue scalar ? scalar.Value : null;

    // The message of YamlException starts with the position of the error, as in "(Lin: 1, Col: 4, Chr: 9) - (Lin: 1, Col: 4, Chr: 9): ".
    // The diagnostic states the position apart.
    private static string GetReason(YamlException exception)
    {
        const string separator = "): ";
        var message = exception.Message;
        var index = message.StartsWith("(Lin: ", StringComparison.Ordinal) ? message.IndexOf(separator, StringComparison.Ordinal) : -1;
        return index < 0 ? message : message[(index + separator.Length)..];
    }
}
