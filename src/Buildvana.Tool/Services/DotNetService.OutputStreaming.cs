// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core.ConsoleOutput;

namespace Buildvana.Tool.Services;

partial class DotNetService
{
    /// <summary>
    /// Represents the output streaming configuration for a <c>dotnet</c> invocation.
    /// </summary>
    private readonly struct OutputStreaming
    {
        /// <summary>
        /// The minimum verbosity level at which <c>dotnet</c> output will be streamed.
        /// If this field is <see langword="null"/>, <c>dotnet</c> output will be streamed regardless of the current verbosity level.
        /// </summary>
        public readonly Verbosity? Verbosity;

        private OutputStreaming(Verbosity? verbosity)
        {
            Verbosity = verbosity;
        }

        /// <summary>
        /// Gets an <see cref="OutputStreaming"/> instance representing output streaming unrestrained by verbosity.
        /// </summary>
        public static OutputStreaming Unconditional => new(null);

        /// <summary>
        /// Gets an <see cref="OutputStreaming"/> instance representing output streaming at the specified verbosity level.
        /// </summary>
        public static OutputStreaming AtVerbosity(Verbosity verbosity) => new(verbosity);
    }
}
