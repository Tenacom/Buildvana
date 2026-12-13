// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;

namespace Buildvana.Runtime;

/// <summary>
/// The exception that is thrown when <c>Buildvana.Runtime</c> cannot read the args file of a hook,
/// or an environment variable named in the configuration. This class cannot be inherited.
/// </summary>
public sealed class BuildvanaRuntimeException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BuildvanaRuntimeException"/> class.
    /// </summary>
    public BuildvanaRuntimeException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuildvanaRuntimeException"/> class with an error message.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    public BuildvanaRuntimeException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuildvanaRuntimeException"/> class with an error message
    /// and the exception that caused the error.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that caused the error, or <see langword="null"/> when there is
    /// none.</param>
    public BuildvanaRuntimeException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
