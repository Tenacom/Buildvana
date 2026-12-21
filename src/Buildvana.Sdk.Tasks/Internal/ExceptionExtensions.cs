// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Threading;
using Louis.Diagnostics;

namespace Buildvana.Sdk.Internal;

internal static class ExceptionExtensions
{
    extension(Exception @this)
    {
        // MSBuild tests these types in ExceptionHandling.IsCriticalException:
        // such an exception is no ordinary failure of a task.
        public bool IsFatalException
            => @this.AnyCausingException(static e => e
                is StackOverflowException
                or OutOfMemoryException
                or ThreadAbortException
                or ThreadInterruptedException
                or AccessViolationException);
    }
}
