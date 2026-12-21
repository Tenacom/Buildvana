// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

partial class BuildFailedExceptionTests
{
    // A value for a hole of an interpolated string, which counts how many times a message read it.
    private sealed class CountingHole(string value)
    {
        public int Reads { get; private set; }

        public string Read()
        {
            Reads++;
            return value;
        }
    }
}
