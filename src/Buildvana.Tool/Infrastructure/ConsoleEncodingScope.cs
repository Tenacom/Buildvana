// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Security;
using System.Text;
using Louis.Text;

namespace Buildvana.Tool.Infrastructure;

/// <summary>
/// Sets the input and output encodings of the console to UTF-8 without a byte order mark, from the creation of an
/// instance to its disposal. This class cannot be inherited.
/// </summary>
internal sealed class ConsoleEncodingScope : IDisposable
{
    // The .NET CLI reads the same variable, so one variable serves the whole toolchain.
    private const string UseDefaultEncodingVariable = "DOTNET_CLI_CONSOLE_USE_DEFAULT_ENCODING";

    private readonly Encoding? _originalOutputEncoding;
    private readonly Encoding? _originalInputEncoding;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleEncodingScope"/> class.
    /// </summary>
    /// <remarks>
    /// <para>The caller must create the instance before any code reads <see cref="Console.Out"/> or
    /// <see cref="Console.Error"/>. Otherwise, a writer read earlier keeps the previous encoding.</para>
    /// <para>When the environment variable <c>DOTNET_CLI_CONSOLE_USE_DEFAULT_ENCODING</c> is <c>1</c>, the constructor
    /// changes no encoding.</para>
    /// <para>On Windows older than Windows 10 version 1909, the constructor changes no encoding.</para>
    /// <para>When the console cannot change an encoding, that encoding stays as it was. The constructor throws no
    /// exception in this case.</para>
    /// </remarks>
    [ExcludeFromCodeCoverage(
        Justification = "Replaces the process console's encoding, which the test host owns; the opt-out it consults is tested separately.")]
    public ConsoleEncodingScope()
    {
        // The .NET CLI changes the encodings for a UI culture other than English alone, to render its localized output.
        // bv changes them for every UI culture. Its output is English, and still holds characters that a legacy code
        // page lacks.
        var optOutRequested = IsDefaultEncodingRequested(Environment.GetEnvironmentVariable(UseDefaultEncodingVariable));
        if (optOutRequested || !IsConsoleHostSafeForUtf8())
        {
            return;
        }

        // Each encoding is replaced by itself. Where the console has no input, reading the input encoding throws,
        // and the output encoding can still change.
        // The setter of Console.OutputEncoding changes the code page, then flushes the writers of Console.Out and
        // Console.Error when they exist. A flush that throws would leave the code page changed and the field null,
        // so Dispose would restore nothing. Neither writer exists before the first read of its property.
        _originalOutputEncoding = ReplaceWithUtf8(
            static () => Console.OutputEncoding,
            static encoding => Console.OutputEncoding = encoding);
        _originalInputEncoding = ReplaceWithUtf8(
            static () => Console.InputEncoding,
            static encoding => Console.InputEncoding = encoding);
    }

    /// <summary>
    /// Restores the encodings of the console replaced by this instance.
    /// </summary>
    /// <remarks>
    /// <para>After the call, the caller must read <see cref="Console.Out"/> and <see cref="Console.Error"/> again.
    /// A writer read before the call keeps UTF-8.</para>
    /// <para>When the console cannot change an encoding back, that encoding stays UTF-8. The method throws no
    /// exception in this case.</para>
    /// </remarks>
    [ExcludeFromCodeCoverage(Justification = "Restores the process console's encoding, which the test host owns.")]
    public void Dispose()
    {
        Restore(_originalOutputEncoding, static encoding => Console.OutputEncoding = encoding);
        Restore(_originalInputEncoding, static encoding => Console.InputEncoding = encoding);
    }

    /// <summary>
    /// Determines whether a value of the environment variable <c>DOTNET_CLI_CONSOLE_USE_DEFAULT_ENCODING</c> asks to
    /// leave the encodings of the console unchanged.
    /// </summary>
    /// <param name="variableValue">The value of the environment variable, or <see langword="null"/> when the variable
    /// is not set.</param>
    /// <returns><see langword="true"/> if <paramref name="variableValue"/> is <c>1</c>; otherwise, <see langword="false"/>.</returns>
    internal static bool IsDefaultEncodingRequested(string? variableValue)
        => string.Equals(variableValue, "1", StringComparison.Ordinal);

    // The exceptions thrown when the console cannot read or replace an encoding. Any other exception means a bug.
    // - UnauthorizedAccessException and OperationCanceledException are not in the documentation of the setters.
    //   On Windows, the console maps ERROR_ACCESS_DENIED and ERROR_OPERATION_ABORTED to them. No cancellation
    //   token is involved.
    // - NotSupportedException covers PlatformNotSupportedException, for a platform without console encodings.
    // Exception.IsIORelatedException also accepts ArgumentException, which is a bug here, because no call takes a path.
    internal static bool IsConsoleEncodingFailure(Exception exception)
        => exception is IOException
            or UnauthorizedAccessException
            or SecurityException
            or OperationCanceledException
            or NotSupportedException;

    // Build 18363 is Windows 10 version 1909, the minimum of the .NET CLI for code page 65001, in
    // UILanguageOverride.OperatingSystemSupportsUtf8. On an older console host the setter succeeds and the host
    // then misbehaves, so no catch clause can replace this check.
    [ExcludeFromCodeCoverage(Justification = "The result is a property of the operating system the tests happen to run on.")]
    private static bool IsConsoleHostSafeForUtf8()
        => !OperatingSystem.IsWindows() || OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18363);

    [ExcludeFromCodeCoverage(Justification = "Reads and replaces the process console's encoding, which the test host owns and redirects.")]
    private static Encoding? ReplaceWithUtf8(Func<Encoding> get, Action<Encoding> set)
    {
        try
        {
            var original = get();

            // Not Encoding.UTF8, which has a byte order mark. Console.OutputEncoding returns a clone of the encoding
            // set here, and code that creates a writer from that property would write the mark.
            // The .NET CLI sets Encoding.UTF8, and MSBuild sets an encoding without a byte order mark.
            set(Utf8Utility.Utf8NoBomEncoding);
            return original;
        }
        catch (Exception e) when (IsConsoleEncodingFailure(e))
        {
            // The encoding stays as it was. The null result keeps Dispose from restoring it.
            return null;
        }
    }

    [ExcludeFromCodeCoverage(Justification = "Writes the process console's encoding, which the test host owns and redirects.")]
    private static void Restore(Encoding? original, Action<Encoding> set)
    {
        if (original is null)
        {
            return;
        }

        try
        {
            set(original);
        }
        catch (Exception e) when (IsConsoleEncodingFailure(e))
        {
            // The console is gone, or it can no longer be changed. Nothing can restore the encoding now.
        }
    }
}
