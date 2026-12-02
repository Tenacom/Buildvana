// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Buildvana.Core.ConsoleOutput;
using Buildvana.Core.HomeDirectory;
using Buildvana.Core.IO;
using Buildvana.Tool.Utilities;
using CommunityToolkit.Diagnostics;
using Louis.Collections;

namespace Buildvana.Tool.Services.DeclaredApiFiles;

/// <summary>
/// Manages the declared API files throughout the repository: pairs of <c>PublicAPI.Shipped.txt</c> and
/// <c>PublicAPI.Unshipped.txt</c> files, and pairs of <c>InternalAPI.Shipped.txt</c> and <c>InternalAPI.Unshipped.txt</c> files.
/// </summary>
internal sealed class DeclaredApiFilesService
{
    private const string RemovedPrefix = "*REMOVED*";
    private const string PublicApiPrefix = "PublicAPI";
    private const string InternalApiPrefix = "InternalAPI";

    private readonly IHomeDirectoryProvider _home;
    private readonly IReporter _reporter;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeclaredApiFilesService"/> class.
    /// </summary>
    public DeclaredApiFilesService(IHomeDirectoryProvider home, IReporter reporter)
    {
        Guard.IsNotNull(home);
        Guard.IsNotNull(reporter);
        _home = home;
        _reporter = reporter;
    }

    /// <summary>
    /// Gets the kind of change public APIs underwent, according to the presence of new public APIs
    /// and/or the removal of existing public APIs in all <c>PublicAPI.Unshipped.txt</c> files of the repository.
    /// </summary>
    /// <returns>
    /// <para>If at least one public API was removed, <see cref="ApiChangeKind.Breaking"/>.</para>
    /// <para>If no public API was removed, but at least one was added, <see cref="ApiChangeKind.Additive"/>.</para>
    /// <para>If no public API was removed nor added, <see cref="ApiChangeKind.None"/>.</para>
    /// </returns>
    public ApiChangeKind GetApiChangeKind()
    {
        _reporter.Info("Computing API change kind according to unshipped public API files...");
        var result = ApiChangeKind.None;
        foreach (var unshippedPath in GetAllApiFilePairs(PublicApiPrefix).Select(pair => pair.UnshippedPath))
        {
            var fileResult = GetApiChangeKind(unshippedPath);
            _reporter.Detail($"{unshippedPath} -> {fileResult}");
            if (fileResult == ApiChangeKind.Breaking)
            {
                return ApiChangeKind.Breaking;
            }

            if (fileResult > result)
            {
                result = fileResult;
            }
        }

        return result;
    }

    /// <summary>
    /// Transfers unshipped public API definitions from <c>PublicAPI.Unshipped.txt</c> to <c>PublicAPI.Shipped.txt</c>
    /// in all directories of the repository where both files exist.
    /// </summary>
    /// <returns>An enumeration of the modified files.</returns>
    public IEnumerable<string> TransferAllPublicApisToShipped() => TransferAllApisToShipped(PublicApiPrefix, "public");

    /// <summary>
    /// Transfers unshipped internal API definitions from <c>InternalAPI.Unshipped.txt</c> to <c>InternalAPI.Shipped.txt</c>
    /// in all directories of the repository where both files exist.
    /// </summary>
    /// <returns>An enumeration of the modified files.</returns>
    public IEnumerable<string> TransferAllInternalApisToShipped() => TransferAllApisToShipped(InternalApiPrefix, "internal");

    private static ApiChangeKind GetApiChangeKind(string unshippedPath)
    {
        var unshippedLines = UserFile.ReadAllLines(unshippedPath, Encoding.UTF8);
        var unshippedPublicApiLines = unshippedLines.SkipWhile(IsEmptyOrStartsWithHash);
        var newApiPresent = false;
        foreach (var line in unshippedPublicApiLines)
        {
            if (line.StartsWith(RemovedPrefix, StringComparison.Ordinal))
            {
                return ApiChangeKind.Breaking;
            }

            newApiPresent = true;
        }

        return newApiPresent ? ApiChangeKind.Additive : ApiChangeKind.None;

        static bool IsEmptyOrStartsWithHash(string s) => s.Length == 0 || s[0] == '#';
    }

    private static bool TransferApisToShipped(string unshippedPath, string shippedPath)
    {
        var utf8 = new UTF8Encoding(false);
        var unshippedLines = UserFile.ReadAllLines(unshippedPath, utf8);
        var unshippedHeaderLines = unshippedLines.TakeWhile(IsEmptyOrStartsWithHash).ToArray();
        if (unshippedHeaderLines.Length == unshippedLines.Length)
        {
            return false;
        }

        var shippedLines = UserFile.ReadAllLines(shippedPath, utf8);
        var shippedHeaderLines = shippedLines.TakeWhile(IsEmptyOrStartsWithHash).ToArray();

        var removedLines = unshippedLines
            .Skip(unshippedHeaderLines.Length)
            .Where(StartsWithRemovedPrefix)
            .Select(static l => l[RemovedPrefix.Length..])
            .OrderBy(static l => l, StringComparer.Ordinal) // For BinarySearch
            .ToArray();

        var newShippedLines = shippedLines
            .Skip(shippedHeaderLines.Length)
            .Where(x => IsNotPresent(removedLines, x))
            .Concat(unshippedLines
                .Skip(unshippedHeaderLines.Length)
                .Where(DoesNotStartWithRemovedPrefix))
            .OrderBy(static l => l, StringComparer.Ordinal);

        UserFile.WriteAllLines(shippedPath, shippedHeaderLines.Concat(newShippedLines), utf8);
        UserFile.WriteAllLines(unshippedPath, unshippedHeaderLines, utf8);
        return true;

        static bool IsEmptyOrStartsWithHash(string s) => s.Length == 0 || s[0] == '#';
        static bool StartsWithRemovedPrefix(string s) => s.StartsWith(RemovedPrefix, StringComparison.Ordinal);
        static bool DoesNotStartWithRemovedPrefix(string s) => !StartsWithRemovedPrefix(s);
        static bool IsNotPresent(string[] lines, string s) => Array.BinarySearch(lines, s, StringComparer.Ordinal) < 0;
    }

    private IEnumerable<string> TransferAllApisToShipped(string prefix, string kind)
    {
        _reporter.Info($"Updating {kind} API files...");
        foreach (var (unshippedPath, shippedPath) in GetAllApiFilePairs(prefix))
        {
            _reporter.Detail($"Updating {shippedPath}...");
            if (!TransferApisToShipped(unshippedPath, shippedPath))
            {
                continue;
            }

            yield return shippedPath;
            yield return unshippedPath;
        }
    }

    private IEnumerable<(string UnshippedPath, string ShippedPath)> GetAllApiFilePairs(string prefix)
    {
        var shippedFileName = $"{prefix}.Shipped.txt";
        var unshippedFileName = $"{prefix}.Unshipped.txt";
        return RepositoryFiles.CreateFinder(_home)
            .GetFiles()
            .Where(relativePath => string.Equals(Path.GetFileName(relativePath), shippedFileName, StringComparison.Ordinal))
            .Select(_home.GetFullPath)
            .Select(GetPair)
            .WhereNotNull();

        (string UnshippedPath, string ShippedPath)? GetPair(string shippedPath)
        {
            var directory = Path.GetDirectoryName(shippedPath);
            Debug.Assert(directory is not null, "GetDirectoryName returns null only for a root, and a file path is not one.");
            var unshippedPath = Path.Combine(directory, unshippedFileName);
            return UserFile.Exists(unshippedPath) ? (unshippedPath, shippedPath) : null;
        }
    }
}
