// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Tool.Services.Dependencies;

internal sealed class PinNotesTests
{
    [Test]
    public async Task Unmanaged_RejectsAnUnknownManagement()
    {
        await Assert.That(() => PinNotes.Unmanaged((PinManagement)42)).Throws<ArgumentOutOfRangeException>();
    }
}
