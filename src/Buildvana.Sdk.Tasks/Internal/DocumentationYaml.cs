// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.IO;
using Meziantou.Framework.Yaml;
using Meziantou.Framework.Yaml.Model;

namespace Buildvana.Sdk.Internal;

// Reads YAML with the options of YamlDocumentLoader in Meziantou.DocumentationGenerator, so that a document the generator
// rejects throws here too:
// https://github.com/meziantou/Meziantou.DocumentationGenerator/blob/main/src/Meziantou.DocumentationGenerator/Content/YamlDocumentLoader.cs
internal static class DocumentationYaml
{
    private static readonly YamlSerializerOptions Options = new()
    {
        MaxDepth = 32,
        AllowAnchors = false,
        AllowAliases = false,
    };

    // Throws YamlException when the text is not valid YAML.
    public static YamlMapping? LoadMapping(string text)
    {
        var stream = YamlStream.Load(new StringReader(text), Options);
        return stream.Count > 0 ? stream[0].Contents as YamlMapping : null;
    }

    public static string? GetString(YamlMapping mapping, string key)
        => mapping.TryGetValue(key, out var value) && value is YamlValue scalar ? scalar.Value : null;
}
