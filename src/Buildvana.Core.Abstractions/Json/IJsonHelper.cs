// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace Buildvana.Core.Json;

/// <summary>
/// Provides methods that parse, load, save, and edit JSON objects and files.
/// </summary>
public interface IJsonHelper
{
    /// <summary>
    /// Parses a JSON object from a string.
    /// </summary>
    /// <param name="str">The string to parse. Comments and trailing commas are allowed.</param>
    /// <param name="description">A description of <paramref name="str"/>, as a capitalized noun phrase that starts
    /// the exception message.</param>
    /// <returns>The parsed object.</returns>
    /// <exception cref="BuildFailedException">
    /// <para><paramref name="str"/> is not valid JSON.</para>
    /// <para>- or -</para>
    /// <para><paramref name="str"/> holds a JSON value other than an object.</para>
    /// </exception>
    JsonObject ParseObject(string str, string description = "The provided string");

    /// <summary>
    /// Loads a JSON object from a file.
    /// </summary>
    /// <param name="path">The path of the file to load. Comments and trailing commas are allowed in the file.</param>
    /// <returns>The loaded object.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The file cannot be read.</para>
    /// <para>- or -</para>
    /// <para>The file does not hold valid JSON.</para>
    /// <para>- or -</para>
    /// <para>The file holds a JSON value other than an object.</para>
    /// </exception>
    JsonObject LoadObject(string path);

    /// <summary>
    /// Saves a JSON node to a file, with indentation.
    /// </summary>
    /// <param name="json">The JSON node to save.</param>
    /// <param name="path">The path of the file to write.</param>
    /// <exception cref="BuildFailedException">The file cannot be written.</exception>
    // SaveObject is half of the load/save contract, so it stays, even if it has no current usage.
    // ReSharper disable once UnusedMemberInSuper.Global
    void SaveObject(JsonNode json, string path);

    /// <summary>
    /// Replaces the values of string properties in a JSON file, and leaves every other byte of the file unchanged.
    /// </summary>
    /// <param name="path">The path of the file to edit.</param>
    /// <param name="rewriter">A callback that returns the new value of a property, or <see langword="null"/> to
    /// leave the value unchanged.</param>
    /// <returns><see langword="true"/> if the method changed at least one value and wrote the file; otherwise,
    /// <see langword="false"/>.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The file cannot be read.</para>
    /// <para>- or -</para>
    /// <para>The file does not hold valid JSON.</para>
    /// <para>- or -</para>
    /// <para>The file cannot be written.</para>
    /// </exception>
    /// <remarks>
    /// <para>The method calls <paramref name="rewriter"/> once for each property with a string value, in the order
    /// of the file. A string element of an array is not a property, so the method does not pass it to
    /// <paramref name="rewriter"/>.</para>
    /// </remarks>
    bool RewriteStringValues(string path, JsonStringValueRewriter rewriter);

    /// <summary>
    /// Replaces the values of Boolean properties in a JSON file, and leaves every other byte of the file unchanged.
    /// </summary>
    /// <param name="path">The path of the file to edit.</param>
    /// <param name="rewriter">A callback that returns the new value of a property, or <see langword="null"/> to
    /// leave the value unchanged.</param>
    /// <returns><see langword="true"/> if the method changed at least one value and wrote the file; otherwise,
    /// <see langword="false"/>.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The file cannot be read.</para>
    /// <para>- or -</para>
    /// <para>The file does not hold valid JSON.</para>
    /// <para>- or -</para>
    /// <para>The file cannot be written.</para>
    /// </exception>
    /// <remarks>
    /// <para>The method calls <paramref name="rewriter"/> once for each property with a Boolean value, in the order
    /// of the file. A Boolean element of an array is not a property, so the method does not pass it to
    /// <paramref name="rewriter"/>.</para>
    /// </remarks>
    bool RewriteBooleanValues(string path, JsonBooleanValueRewriter rewriter);

    /// <summary>
    /// Inserts a property in an object of a JSON file, before the other properties of the object.
    /// </summary>
    /// <param name="path">The path of the file to edit.</param>
    /// <param name="parentPath">The property names that lead from the root object to the object to insert into,
    /// or an empty list for the root object.</param>
    /// <param name="propertyName">The name of the property to insert.</param>
    /// <param name="value">The value of the property to insert.</param>
    /// <returns><see langword="true"/> if the method inserted the property; <see langword="false"/> if the object
    /// already has a property named <paramref name="propertyName"/>.</returns>
    /// <exception cref="BuildFailedException">
    /// <para>The file cannot be read.</para>
    /// <para>- or -</para>
    /// <para>The file does not hold valid JSON.</para>
    /// <para>- or -</para>
    /// <para>The file holds no object at <paramref name="parentPath"/>.</para>
    /// <para>- or -</para>
    /// <para>The file cannot be written.</para>
    /// </exception>
    /// <remarks>
    /// <para><paramref name="parentPath"/> has no entry for an array element. A path can thus lead to an object
    /// inside an array: <c>["a", "b"]</c> matches the <c>b</c> property of an object element of the <c>a</c>
    /// array. Pass a path that crosses no array.</para>
    /// <para>The new property takes the indentation of the first property of the object, and the line endings of
    /// the file. A multi-line value adds two spaces for each level of nesting. In an empty object, the new
    /// property takes two spaces more than the line of the opening brace.</para>
    /// </remarks>
    bool InsertProperty(string path, IReadOnlyList<string> parentPath, string propertyName, JsonNode value);

    /// <summary>
    /// Gets the value of a property of a JSON object, converted to <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The type of the value to get.</typeparam>
    /// <param name="json">The object that holds the property.</param>
    /// <param name="propertyName">The name of the property.</param>
    /// <param name="objectDescription">A description of <paramref name="json"/>, as a noun phrase for the
    /// exception message.</param>
    /// <returns>The value of the property.</returns>
    /// <exception cref="BuildFailedException">
    /// <para><paramref name="json"/> has no property named <paramref name="propertyName"/>.</para>
    /// <para>- or -</para>
    /// <para>The value of the property is <see langword="null"/>.</para>
    /// <para>- or -</para>
    /// <para>The value of the property is an object or an array.</para>
    /// <para>- or -</para>
    /// <para>The value of the property cannot be converted to <typeparamref name="T"/>.</para>
    /// </exception>
    T GetPropertyValue<T>(JsonObject json, string propertyName, string objectDescription = "JSON object");
}
