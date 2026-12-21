// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Louis.Diagnostics;
using Louis.Text;

namespace Buildvana.Core;

/// <summary>
/// <para>The exception that Buildvana libraries throw to fail the build.</para>
/// <para>Hosts catch this exception at their top-level entry point and translate it
/// to whatever failure mechanism their runtime expects (e.g., <c>TaskLoggingHelper.LogError</c>,
/// a non-zero process exit code, etc.).</para>
/// </summary>
public sealed partial class BuildFailedException : Exception
{
    private const string DefaultMessage = "The build failed.";

    /// <summary>
    /// Initializes a new instance of the <see cref="BuildFailedException"/> class
    /// with <see cref="ExitCodes.Failure"/> and a generic message.
    /// </summary>
    [ThrowNew]
    public BuildFailedException()
        : this(ExitCodes.Failure, DefaultMessage)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuildFailedException"/> class
    /// with <see cref="ExitCodes.Failure"/> and the specified <paramref name="message"/>.
    /// </summary>
    /// <param name="message">A message explaining the reason for failing the build.</param>
    [ThrowNew]
    public BuildFailedException(string message)
        : this(ExitCodes.Failure, message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuildFailedException"/> class
    /// with <see cref="ExitCodes.Failure"/>, the specified <paramref name="message"/>,
    /// and the specified <paramref name="innerException"/>.
    /// </summary>
    /// <param name="message">A message explaining the reason for failing the build.</param>
    /// <param name="innerException">The exception that caused the build to fail.</param>
    [ThrowNew]
    public BuildFailedException(string message, Exception innerException)
        : this(ExitCodes.Failure, message, innerException)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuildFailedException"/> class
    /// with the specified <paramref name="exitCode"/> and <paramref name="message"/>.
    /// </summary>
    /// <param name="exitCode">The exit code that should be surfaced to the host's runtime, where applicable.</param>
    /// <param name="message">A message explaining the reason for failing the build.</param>
    [ThrowNew]
    public BuildFailedException(int exitCode, string message)
        : base(message)
    {
        ExitCode = exitCode;
        Diagnostics = [];
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuildFailedException"/> class
    /// with the specified <paramref name="exitCode"/>, <paramref name="message"/>,
    /// and <paramref name="innerException"/>.
    /// </summary>
    /// <param name="exitCode">The exit code that should be surfaced to the host's runtime, where applicable.</param>
    /// <param name="message">A message explaining the reason for failing the build.</param>
    /// <param name="innerException">The exception that caused the build to fail.</param>
    [ThrowNew]
    public BuildFailedException(int exitCode, string message, Exception innerException)
        : base(message, innerException)
    {
        ExitCode = exitCode;
        Diagnostics = [];
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuildFailedException"/> class with <see cref="ExitCodes.Failure"/>
    /// and the specified <paramref name="message"/> and <paramref name="diagnostics"/>.
    /// </summary>
    /// <param name="message">A message explaining the reason for failing the build.</param>
    /// <param name="diagnostics">The diagnostics describing why the build failed.</param>
    [ThrowNew]
    public BuildFailedException(string message, IReadOnlyList<BuildDiagnostic> diagnostics)
        : this(ExitCodes.Failure, message, diagnostics)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuildFailedException"/> class with the specified
    /// <paramref name="exitCode"/>, <paramref name="message"/>, and <paramref name="diagnostics"/>.
    /// </summary>
    /// <param name="exitCode">The exit code that should be surfaced to the host's runtime, where applicable.</param>
    /// <param name="message">A message explaining the reason for failing the build.</param>
    /// <param name="diagnostics">The diagnostics describing why the build failed.</param>
    [ThrowNew]
    public BuildFailedException(int exitCode, string message, IReadOnlyList<BuildDiagnostic> diagnostics)
        : base(message)
    {
        ExitCode = exitCode;
        Diagnostics = diagnostics;
    }

    /// <summary>
    /// Gets the exit code that should be surfaced to the host's runtime, where applicable.
    /// </summary>
    public int ExitCode { get; }

    /// <summary>
    /// Gets the structured diagnostics describing the failure, or an empty list when the failure was reported as
    /// a plain message.
    /// </summary>
    public IReadOnlyList<BuildDiagnostic> Diagnostics { get; }

    /// <summary>
    /// Throws a <see cref="BuildFailedException"/> with <see cref="ExitCodes.Failure"/>
    /// and the specified <paramref name="message"/> if <paramref name="condition"/> is <see langword="true"/>.
    /// </summary>
    /// <param name="condition">The condition under which the build should fail.</param>
    /// <param name="message">A message explaining the reason for failing the build.</param>
    public static void ThrowIf([DoesNotReturnIf(true)] bool condition, string message)
    {
        if (condition)
        {
            throw new BuildFailedException(message);
        }
    }

    /// <summary>
    /// Throws a <see cref="BuildFailedException"/>, with an interpolated string as its message,
    /// if <paramref name="condition"/> is <see langword="true"/>.
    /// </summary>
    /// <param name="condition"><see langword="true"/> to throw the exception; otherwise, <see langword="false"/>.</param>
    /// <param name="message">The message of the exception, as an interpolated string.</param>
    /// <exception cref="BuildFailedException"><paramref name="condition"/> is <see langword="true"/>.
    /// The <see cref="ExitCode"/> of the exception is <see cref="ExitCodes.Failure"/>.</exception>
    /// <remarks>
    /// <para>The method formats <paramref name="message"/> only when it throws.
    /// Otherwise, the expressions inside the string are not evaluated.</para>
    /// <para>The compiler calls this overload for an interpolated string, unless the string is a constant.</para>
    /// </remarks>
    public static void ThrowIf(
        [DoesNotReturnIf(true)] bool condition,
        [InterpolatedStringHandlerArgument(nameof(condition))] ref TrueConditionInterpolatedStringHandler message)
    {
        if (condition)
        {
            throw new BuildFailedException(message.ToStringAndClear());
        }
    }

    /// <summary>
    /// Throws a <see cref="BuildFailedException"/> with <see cref="ExitCodes.Failure"/>
    /// and the specified <paramref name="message"/> if <paramref name="condition"/> is <see langword="false"/>.
    /// </summary>
    /// <param name="condition">The condition that, if violated, should cause the build to fail.</param>
    /// <param name="message">A message explaining the reason for failing the build.</param>
    public static void ThrowIfNot([DoesNotReturnIf(false)] bool condition, string message)
    {
        if (!condition)
        {
            throw new BuildFailedException(message);
        }
    }

    /// <summary>
    /// Throws a <see cref="BuildFailedException"/>, with an interpolated string as its message,
    /// if <paramref name="condition"/> is <see langword="false"/>.
    /// </summary>
    /// <param name="condition"><see langword="false"/> to throw the exception; otherwise, <see langword="true"/>.</param>
    /// <param name="message">The message of the exception, as an interpolated string.</param>
    /// <exception cref="BuildFailedException"><paramref name="condition"/> is <see langword="false"/>.
    /// The <see cref="ExitCode"/> of the exception is <see cref="ExitCodes.Failure"/>.</exception>
    /// <remarks>
    /// <para>The method formats <paramref name="message"/> only when it throws.
    /// Otherwise, the expressions inside the string are not evaluated.</para>
    /// <para>The compiler calls this overload for an interpolated string, unless the string is a constant.</para>
    /// </remarks>
    public static void ThrowIfNot(
        [DoesNotReturnIf(false)] bool condition,
        [InterpolatedStringHandlerArgument(nameof(condition))] ref FalseConditionInterpolatedStringHandler message)
    {
        if (!condition)
        {
            throw new BuildFailedException(message.ToStringAndClear());
        }
    }

    /// <summary>
    /// Throws a <see cref="BuildFailedException"/> reporting that an unsupported property was accessed.
    /// </summary>
    /// <typeparam name="T">The expected return type of the property accessor.</typeparam>
    /// <param name="propertyName">The name of the unsupported property. Defaults to the calling member's name.</param>
    /// <param name="sourceFilePath">The source file where the access occurred. Defaults to the caller's file path.</param>
    /// <param name="sourceLineNumber">The source line where the access occurred. Defaults to the caller's line number.</param>
    /// <returns>This method never returns.</returns>
    [DoesNotReturn]
    public static T ThrowOnUnsupportedProperty<T>(
        [CallerMemberName] string propertyName = "",
        [CallerFilePath] string sourceFilePath = "",
        [CallerLineNumber] int sourceLineNumber = 0)
        => throw new BuildFailedException($"Unsupported property {propertyName} in {sourceFilePath} ({sourceLineNumber}).");

    /// <summary>
    /// Throws a <see cref="BuildFailedException"/> reporting that an unsupported method was called.
    /// </summary>
    /// <typeparam name="T">The expected return type of the method.</typeparam>
    /// <param name="methodName">The name of the unsupported method. Defaults to the calling member's name.</param>
    /// <param name="sourceFilePath">The source file where the call occurred. Defaults to the caller's file path.</param>
    /// <param name="sourceLineNumber">The source line where the call occurred. Defaults to the caller's line number.</param>
    /// <returns>This method never returns.</returns>
    [DoesNotReturn]
    public static T ThrowOnUnsupportedMethod<T>(
        [CallerMemberName] string methodName = "",
        [CallerFilePath] string sourceFilePath = "",
        [CallerLineNumber] int sourceLineNumber = 0)
        => throw new BuildFailedException($"Unsupported method {methodName} in {sourceFilePath} ({sourceLineNumber}).");
}
