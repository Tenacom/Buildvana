// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using Buildvana.Sdk.Internal;

#pragma warning disable CA2201 // Do not raise reserved exception types — the classifier under test is defined over these very types; they are instantiated as specimens, never thrown
internal sealed class ExceptionExtensionsTests
{
    [Test]
    public async Task IsFatalException_IsTrueForFatalExceptions()
    {
        Exception[] exceptions = [
            new StackOverflowException(),
            new OutOfMemoryException(),
            new ThreadInterruptedException(),
            new AccessViolationException(),
        ];

        await Assert.That(Misclassified(exceptions, static e => e.IsFatalException, expected: true)).IsEmpty();
    }

    [Test]
    public async Task IsFatalException_IsFalseForNonFatalExceptions()
    {
        Exception[] exceptions = [new Exception(), new IOException(), new NullReferenceException()];

        await Assert.That(Misclassified(exceptions, static e => e.IsFatalException, expected: false)).IsEmpty();
    }

    [Test]
    public async Task IsFatalException_ChecksInnerExceptionsRecursively()
    {
        var exception = new Exception("outer", new InvalidOperationException("mid", new OutOfMemoryException()));

        await Assert.That(exception.IsFatalException).IsTrue();
    }

    [Test]
    public async Task IsFatalException_ChecksAggregateInnerExceptions()
    {
        var aggregate = new AggregateException(new InvalidOperationException(), new OutOfMemoryException());

        await Assert.That(aggregate.IsFatalException).IsTrue();
    }

    [Test]
    public async Task IsFatalException_IsFalseForAggregateOfNonFatalExceptions()
    {
        var aggregate = new AggregateException(new InvalidOperationException(), new IOException());

        await Assert.That(aggregate.IsFatalException).IsFalse();
    }

    // The type names of the exceptions the classifier got wrong, so a failed test names the culprits.
    private static string[] Misclassified(Exception[] exceptions, Func<Exception, bool> classifier, bool expected)
        => [.. exceptions.Where(e => classifier(e) != expected).Select(static e => e.GetType().Name)];
}
