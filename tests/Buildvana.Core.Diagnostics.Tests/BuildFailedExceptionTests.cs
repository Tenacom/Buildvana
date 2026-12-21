// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Core;

internal sealed partial class BuildFailedExceptionTests
{
    private const string Message = "The check failed.";

    [Test]
    public async Task ThrowIf_WithStringMessage_WhenConditionIsTrue_Throws()
    {
        static void Act() => BuildFailedException.ThrowIf(true, Message);

        var exception = Assert.Throws<BuildFailedException>(Act);

        await Assert.That(exception.Message).IsEqualTo(Message);
        await Assert.That(exception.ExitCode).IsEqualTo(ExitCodes.Failure);
    }

    [Test]
    public async Task ThrowIf_WithStringMessage_WhenConditionIsFalse_DoesNotThrow()
        => await Assert.That(static () => BuildFailedException.ThrowIf(false, Message)).ThrowsNothing();

    [Test]
    public async Task ThrowIf_WithInterpolatedMessage_WhenConditionIsTrue_ThrowsWithTheFormattedMessage()
    {
        var hole = new CountingHole("42");
        void Act() => BuildFailedException.ThrowIf(true, $"Value {hole.Read()} is wrong.");

        var exception = Assert.Throws<BuildFailedException>(Act);

        await Assert.That(exception.Message).IsEqualTo("Value 42 is wrong.");
        await Assert.That(exception.ExitCode).IsEqualTo(ExitCodes.Failure);
        await Assert.That(hole.Reads).IsEqualTo(1);
    }

    [Test]
    public async Task ThrowIf_WithInterpolatedMessage_WhenConditionIsFalse_DoesNotFormatTheMessage()
    {
        var hole = new CountingHole("42");

        BuildFailedException.ThrowIf(false, $"Value {hole.Read()} is wrong.");

        await Assert.That(hole.Reads).IsEqualTo(0);
    }

    [Test]
    public async Task ThrowIfNot_WithStringMessage_WhenConditionIsFalse_Throws()
    {
        static void Act() => BuildFailedException.ThrowIfNot(false, Message);

        var exception = Assert.Throws<BuildFailedException>(Act);

        await Assert.That(exception.Message).IsEqualTo(Message);
        await Assert.That(exception.ExitCode).IsEqualTo(ExitCodes.Failure);
    }

    [Test]
    public async Task ThrowIfNot_WithStringMessage_WhenConditionIsTrue_DoesNotThrow()
        => await Assert.That(static () => BuildFailedException.ThrowIfNot(true, Message)).ThrowsNothing();

    [Test]
    public async Task ThrowIfNot_WithInterpolatedMessage_WhenConditionIsFalse_ThrowsWithTheFormattedMessage()
    {
        var hole = new CountingHole("42");
        void Act() => BuildFailedException.ThrowIfNot(false, $"Value {hole.Read()} is wrong.");

        var exception = Assert.Throws<BuildFailedException>(Act);

        await Assert.That(exception.Message).IsEqualTo("Value 42 is wrong.");
        await Assert.That(exception.ExitCode).IsEqualTo(ExitCodes.Failure);
        await Assert.That(hole.Reads).IsEqualTo(1);
    }

    [Test]
    public async Task ThrowIfNot_WithInterpolatedMessage_WhenConditionIsTrue_DoesNotFormatTheMessage()
    {
        var hole = new CountingHole("42");

        BuildFailedException.ThrowIfNot(true, $"Value {hole.Read()} is wrong.");

        await Assert.That(hole.Reads).IsEqualTo(0);
    }
}
