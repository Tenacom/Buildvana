// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Security;
using Buildvana.Core.Diagnostics;

#pragma warning disable CA2201 // Do not raise reserved exception types — the classifier under test is defined over these very types; they are instantiated as specimens, never thrown
internal sealed class ExceptionExtensionsTests
{
    [Test]
    public async Task IsIORelatedException_IsTrueForEnvironmentDrivenIOFailures()
    {
        Exception[] exceptions = [
            new IOException(),
            new FileNotFoundException(),
            new DirectoryNotFoundException(),
            new UnauthorizedAccessException(),
            new SecurityException(),
            new NotSupportedException(),
            new ArgumentException(),
            new ArgumentOutOfRangeException(),
        ];

        await Assert.That(Misclassified(exceptions, static e => e.IsIORelatedException, expected: true)).IsEmpty();
    }

    [Test]
    public async Task IsIORelatedException_IsFalseForProgrammerErrorsAndUnrelatedFailures()
    {
        Exception[] exceptions = [new ArgumentNullException(), new InvalidOperationException(), new Exception()];

        await Assert.That(Misclassified(exceptions, static e => e.IsIORelatedException, expected: false)).IsEmpty();
    }

    // The type names of the exceptions the classifier got wrong, so a failed test names the culprits.
    private static string[] Misclassified(Exception[] exceptions, Func<Exception, bool> classifier, bool expected)
        => [.. exceptions.Where(e => classifier(e) != expected).Select(static e => e.GetType().Name)];
}
