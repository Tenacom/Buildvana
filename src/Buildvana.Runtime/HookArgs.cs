// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using JetBrains.Annotations;

namespace Buildvana.Runtime;

/// <summary>
/// Provides the base class for the args of a hook.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public abstract record HookArgs
{
    /// <summary>
    /// Gets the facts about the run of <c>bv</c> that started the hook.
    /// </summary>
    [JsonPropertyOrder(-1)]
    public required RuntimeInfo RuntimeInfo { get; init; }

    /// <summary>
    /// Gets the projects of the solution file in the home directory, as MSBuild evaluates them.
    /// </summary>
    [JsonPropertyOrder(1)]
    public required SolutionInfo Solution { get; init; }

    /// <summary>
    /// Reads the args that <c>bv</c> wrote for a hook.
    /// </summary>
    /// <typeparam name="TArgs">The type of the args to read.</typeparam>
    /// <param name="jsonTypeInfo">The metadata to deserialize the args with.</param>
    /// <param name="homeDirectory">The path of the home directory, or <see langword="null"/> or the empty string
    /// to use the current directory.</param>
    /// <returns>The args of the hook.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jsonTypeInfo"/> is <see langword="null"/>.</exception>
    /// <exception cref="BuildvanaRuntimeException">
    /// <para>The args file does not exist.</para>
    /// <para>- or -</para>
    /// <para>The args file could not be read.</para>
    /// <para>- or -</para>
    /// <para>The args file does not hold a JSON object.</para>
    /// <para>- or -</para>
    /// <para>The JSON object does not match the members of <typeparamref name="TArgs"/>.</para>
    /// </exception>
    protected static TArgs Load<TArgs>(JsonTypeInfo<TArgs> jsonTypeInfo, string? homeDirectory)
        where TArgs : HookArgs, IHookEvent
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        var relativePath = WellKnownPaths.GetHookArgsFile(TArgs.Context, TArgs.Event);
        homeDirectory = string.IsNullOrEmpty(homeDirectory) ? Environment.CurrentDirectory : homeDirectory;
        var path = Path.Combine(homeDirectory, relativePath);
        if (!File.Exists(path))
        {
            throw new BuildvanaRuntimeException($"The hook args file '{path}' does not exist.");
        }

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception e) when (e.IsIORelatedException)
        {
            throw new BuildvanaRuntimeException($"Could not read from {path}: {e.Message}", e);
        }

        try
        {
            return JsonSerializer.Deserialize(json, jsonTypeInfo)
                ?? throw new BuildvanaRuntimeException($"The hook args file '{path}' does not contain a JSON object.");
        }
        catch (JsonException e)
        {
            throw new BuildvanaRuntimeException($"Invalid hook args file {path}: {e.Message}", e);
        }
    }
}
