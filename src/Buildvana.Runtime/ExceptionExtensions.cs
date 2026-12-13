// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.IO;
using System.Security;

namespace Buildvana.Runtime;

internal static class ExceptionExtensions
{
    extension(Exception @this)
    {
        // Keep in sync with ExceptionExtensions.IsIORelatedException in Buildvana.Core.Abstractions.
        // Buildvana.Runtime cannot reference that project, because its dependency closure is BCL-only.
        public bool IsIORelatedException
            => @this is UnauthorizedAccessException
                or NotSupportedException
                or (ArgumentException and not ArgumentNullException)
                or SecurityException
                or IOException;
    }
}
