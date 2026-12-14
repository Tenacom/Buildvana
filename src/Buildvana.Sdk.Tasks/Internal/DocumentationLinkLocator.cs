// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.IO;

namespace Buildvana.Sdk.Internal;

// Finds the value of an href in the documentation comments of source files, because an XML documentation file holds no
// source position. The value must stand between quotes, on a line that starts with "///".
// A file that cannot be read holds no value.
internal sealed class DocumentationLinkLocator(IReadOnlyList<string> sourceFiles)
{
    private readonly Dictionary<string, string[]> _lines = new(StringComparer.Ordinal);

    // Line and Column start at 1. Column is the position of the value, after the opening quote.
    public IReadOnlyList<(string File, int Line, int Column)> Locate(string href)
    {
        string[] quotedValues = [$"\"{href}\"", $"'{href}'"];
        var locations = new List<(string File, int Line, int Column)>();
        foreach (var file in sourceFiles)
        {
            var lines = GetLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (!line.TrimStart().StartsWith("///", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (var quotedValue in quotedValues)
                {
                    var index = line.IndexOf(quotedValue, StringComparison.Ordinal);
                    while (index >= 0)
                    {
                        locations.Add((file, i + 1, index + 2));
                        index = line.IndexOf(quotedValue, index + 1, StringComparison.Ordinal);
                    }
                }
            }
        }

        return locations;
    }

    private string[] GetLines(string file)
    {
        if (!_lines.TryGetValue(file, out var lines))
        {
            try
            {
                lines = File.ReadAllLines(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                lines = [];
            }

            _lines.Add(file, lines);
        }

        return lines;
    }
}
