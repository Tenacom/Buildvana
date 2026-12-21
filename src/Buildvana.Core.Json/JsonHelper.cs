// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Buildvana.Core.Diagnostics;
using Buildvana.Core.IO;
using Louis.Diagnostics;

namespace Buildvana.Core.Json;

/// <summary>
/// Default <see cref="IJsonHelper"/> implementation backed by <see cref="System.Text.Json"/> and the
/// host file system.
/// </summary>
public sealed partial class JsonHelper : IJsonHelper
{
    private static readonly byte[] TrueBytes = "true"u8.ToArray();
    private static readonly byte[] FalseBytes = "false"u8.ToArray();

    /// <inheritdoc cref="IJsonHelper.ParseObject"/>
    public JsonObject ParseObject(string str, string description = "The provided string")
    {
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(
                str,
                new JsonNodeOptions { PropertyNameCaseInsensitive = false },
                new JsonDocumentOptions {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip,
                });
        }
        catch (JsonException)
        {
            throw new BuildFailedException($"{description} is not valid JSON.");
        }

        return node switch {
            null => BuildFailedException.ThrowNew<JsonObject>($"{description} was parsed as JSON null."),
            JsonObject obj => obj,
            object other => BuildFailedException.ThrowNew<JsonObject>(
                $"{description} was parsed as a {other.GetType().Name}, not a {nameof(JsonObject)}."),
        };
    }

    /// <inheritdoc cref="IJsonHelper.LoadObject"/>
    public JsonObject LoadObject(string path)
    {
        Param.NotNullOrEmpty(path);

        JsonNode? node;
        try
        {
            using var stream = File.OpenRead(path);
            node = JsonNode.Parse(
                stream,
                new JsonNodeOptions { PropertyNameCaseInsensitive = false },
                new JsonDocumentOptions {
                    AllowTrailingCommas = true,
                    CommentHandling = JsonCommentHandling.Skip,
                });
        }
        catch (Exception e) when (e.IsIORelatedException)
        {
            throw new BuildFailedException($"Could not read from {path}: {e.Message}", e);
        }
        catch (JsonException e)
        {
            throw new BuildFailedException($"{path} does not contain valid JSON.", e);
        }

        return node switch {
            null => BuildFailedException.ThrowNew<JsonObject>($"{path} was parsed as JSON null."),
            JsonObject obj => obj,
            object other => BuildFailedException.ThrowNew<JsonObject>(
                $"{path} was parsed as a {other.GetType().Name}, not a {nameof(JsonObject)}."),
        };
    }

    /// <inheritdoc cref="IJsonHelper.SaveObject"/>
    public void SaveObject(JsonNode json, string path)
    {
        Param.NotNull(json);
        Param.NotNullOrEmpty(path);

        var writerOptions = new JsonWriterOptions {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Indented = true,
        };

        // Serialize to memory first, so that only the file write sits in the guarded region:
        // a serialization failure is a payload error and must not be reported as a failure to write to path.
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, writerOptions))
        {
            json.WriteTo(writer);
        }

        UserFile.WriteAllBytes(path, buffer.ToArray());
    }

    /// <inheritdoc cref="IJsonHelper.RewriteStringValues"/>
    public bool RewriteStringValues(string path, JsonStringValueRewriter rewriter)
    {
        Param.NotNullOrEmpty(path);
        Param.NotNull(rewriter);
        return Rewrite(path, (jsonSpan, offset) => CollectValueEdits(jsonSpan, offset, rewriter, booleanRewriter: null));
    }

    /// <inheritdoc cref="IJsonHelper.RewriteBooleanValues"/>
    public bool RewriteBooleanValues(string path, JsonBooleanValueRewriter rewriter)
    {
        Param.NotNullOrEmpty(path);
        Param.NotNull(rewriter);
        return Rewrite(path, (jsonSpan, offset) => CollectValueEdits(jsonSpan, offset, stringRewriter: null, rewriter));
    }

    /// <inheritdoc cref="IJsonHelper.GetPropertyValue{T}"/>
    public T GetPropertyValue<T>(JsonObject json, string propertyName, string objectDescription = "JSON object")
    {
        Param.NotNull(json);

        BuildFailedException.ThrowIfNot(json.TryGetPropertyValue(propertyName, out var property), $"Json property {propertyName} not found in {objectDescription}.");
        switch (property)
        {
            case null:
                throw new BuildFailedException($"Json property {propertyName} in {objectDescription} is null.");
            case JsonValue value:
                BuildFailedException.ThrowIfNot(value.TryGetValue<T>(out var result), $"Json property {propertyName} in {objectDescription} cannot be converted to a {typeof(T).Name}.");
                return result;
            default:
                throw new BuildFailedException($"Json property {propertyName} in {objectDescription} is a {property.GetType().Name}, not a {nameof(JsonValue)}.");
        }
    }

    private static bool HasUtf8Bom(ReadOnlySpan<byte> bytes)
        => bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;

    // The splice itself is the same whatever kind of value a walker collected edits for.
    private static bool Rewrite(string path, EditCollector collect)
    {
        var originalBytes = UserFile.ReadAllBytes(path);

        // Utf8JsonReader rejects a leading UTF-8 BOM; skip it for parsing but preserve it on rewrite.
        var bomLength = HasUtf8Bom(originalBytes) ? 3 : 0;

        List<JsonValueEdit> edits;
        try
        {
            edits = collect(originalBytes.AsSpan(bomLength), bomLength);
        }
        catch (JsonException e)
        {
            throw new BuildFailedException($"{path} does not contain valid JSON.", e);
        }

        if (edits.Count == 0)
        {
            return false;
        }

        // Walker emits edits in source order, so a single forward pass over the original bytes suffices.
        using var output = new MemoryStream(originalBytes.Length + 64);
        var cursor = 0;
        foreach (var edit in edits)
        {
            if (edit.Start > cursor)
            {
                output.Write(originalBytes, cursor, edit.Start - cursor);
            }

            output.Write(edit.Replacement, 0, edit.Replacement.Length);
            cursor = edit.Start + edit.Length;
        }

        if (cursor < originalBytes.Length)
        {
            output.Write(originalBytes, cursor, originalBytes.Length - cursor);
        }

        UserFile.WriteAllBytes(path, output.ToArray());
        return true;
    }

    // One walk serves both kinds of value: the bookkeeping that keeps the property path honest is all of the
    // work, and none of it depends on what a value holds.
    private static List<JsonValueEdit> CollectValueEdits(
        ReadOnlySpan<byte> jsonSpan,
        int offsetInFile,
        JsonStringValueRewriter? stringRewriter,
        JsonBooleanValueRewriter? booleanRewriter)
    {
        var reader = new Utf8JsonReader(
            jsonSpan,
            new JsonReaderOptions {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });

        var edits = new List<JsonValueEdit>();
        var pathSegments = new List<string>();

        // Parallel stack: one entry per open container, true iff that container's start consumed
        // a property name (i.e. pushed onto pathSegments). Without this, EndObject/EndArray would
        // pop a segment for *every* close — including containers that are array elements, which
        // never push — corrupting the path for siblings that follow.
        var containerPushedSegment = new Stack<bool>();
        string? pendingProperty = null;
        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.PropertyName:
                    pendingProperty = reader.GetString();
                    break;

                case JsonTokenType.StartObject:
                case JsonTokenType.StartArray:
                    if (pendingProperty is not null)
                    {
                        pathSegments.Add(pendingProperty);
                        containerPushedSegment.Push(true);
                        pendingProperty = null;
                    }
                    else
                    {
                        containerPushedSegment.Push(false);
                    }

                    break;

                case JsonTokenType.EndObject:
                case JsonTokenType.EndArray:
                    if (containerPushedSegment.Pop())
                    {
                        pathSegments.RemoveAt(pathSegments.Count - 1);
                    }

                    break;

                case JsonTokenType.String:
                    // Only invoke the rewriter for string values that are direct properties of an object;
                    // string elements of arrays have no pending property name and are skipped on purpose.
                    if (pendingProperty is not null && stringRewriter is not null)
                    {
                        TryRecordStringEdit(ref reader, offsetInFile, stringRewriter, pathSegments, pendingProperty, edits);
                    }

                    pendingProperty = null;
                    break;

                case JsonTokenType.True:
                case JsonTokenType.False:
                    if (pendingProperty is not null && booleanRewriter is not null)
                    {
                        TryRecordBooleanEdit(ref reader, offsetInFile, booleanRewriter, pathSegments, pendingProperty, edits);
                    }

                    pendingProperty = null;
                    break;

                default:
                    // Any other primitive value (Number / Null) consumes the pending name.
                    pendingProperty = null;
                    break;
            }
        }

        return edits;
    }

    private static void TryRecordStringEdit(
        ref Utf8JsonReader reader,
        int offsetInFile,
        JsonStringValueRewriter rewriter,
        List<string> pathSegments,
        string propertyName,
        List<JsonValueEdit> edits)
    {
        var currentValue = reader.GetString();
        Debug.Assert(currentValue is not null, "GetString returns null only for a null token, and the reader is on a string.");
        pathSegments.Add(propertyName);
        var newValue = rewriter(pathSegments, currentValue);
        pathSegments.RemoveAt(pathSegments.Count - 1);

        if (newValue is null || string.Equals(newValue, currentValue, StringComparison.Ordinal))
        {
            return;
        }

        // TokenStartIndex points to the opening quote; ValueSpan covers the bytes
        // between the quotes (escape sequences included). The closing quote and any
        // surrounding whitespace are deliberately untouched.
        var innerStart = (int)reader.TokenStartIndex + 1 + offsetInFile;
        var innerLength = reader.ValueSpan.Length;
        var encoded = JsonEncodedText.Encode(newValue.AsSpan(), JavaScriptEncoder.UnsafeRelaxedJsonEscaping).EncodedUtf8Bytes.ToArray();
        edits.Add(new JsonValueEdit(innerStart, innerLength, encoded));
    }

    private static void TryRecordBooleanEdit(
        ref Utf8JsonReader reader,
        int offsetInFile,
        JsonBooleanValueRewriter rewriter,
        List<string> pathSegments,
        string propertyName,
        List<JsonValueEdit> edits)
    {
        var currentValue = reader.GetBoolean();
        pathSegments.Add(propertyName);
        var newValue = rewriter(pathSegments, currentValue);
        pathSegments.RemoveAt(pathSegments.Count - 1);

        if (newValue is not { } value || value == currentValue)
        {
            return;
        }

        // A boolean is its own literal: TokenStartIndex points at its first byte, and ValueSpan covers it
        // whole. Whatever surrounds it is deliberately untouched.
        var start = (int)reader.TokenStartIndex + offsetInFile;
        edits.Add(new JsonValueEdit(start, reader.ValueSpan.Length, value ? TrueBytes : FalseBytes));
    }
}
