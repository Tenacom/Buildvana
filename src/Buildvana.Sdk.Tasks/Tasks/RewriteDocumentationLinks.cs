// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Buildvana.Core;
using Buildvana.Core.Configuration;
using Buildvana.Core.HomeDirectory;
using Buildvana.Sdk.Internal;
using Buildvana.Sdk.Resources;
using Louis.Text;
using Microsoft.Build.Framework;

namespace Buildvana.Sdk.Tasks;

/// <summary>
/// Replaces the path of a page of the documentation site with the absolute URL of the page, in an XML documentation file.
/// This class cannot be inherited.
/// </summary>
public sealed class RewriteDocumentationLinks : BuildvanaSdkTask
{
    /// <summary>
    /// Gets or sets the path of the home directory.
    /// </summary>
    /// <value>
    /// The path of a directory that holds <c>docgen.json</c>, the configuration of the documentation site.
    /// </value>
    [Required]
    public string HomeDirectory { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the path of the XML documentation file to read.
    /// </summary>
    /// <value>
    /// <para>The path of an XML documentation file. The task replaces the <c>href</c> attribute of each <c>see</c> and
    /// <c>seealso</c> element that holds the path of a page.</para>
    /// <para>The path of a page names its Markdown file, relative to the home directory, with <c>/</c> as separator. It
    /// starts with <c>content.root</c> of <c>docgen.json</c>, followed by <c>/</c>. An anchor may follow, as in
    /// <c>docs/setup.md#requirements</c>. Every other <c>href</c> stays as it is.</para>
    /// </value>
    [Required]
    public string DocumentationFile { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the path of the XML documentation file to write.
    /// </summary>
    /// <value>
    /// <para>The path of a file. After the task succeeds, the file exists, also when the task replaced no link.</para>
    /// <para>The task writes the file only when its content changes. A file with the same content keeps its time stamp.</para>
    /// <para>When the task fails, it does not write the file.</para>
    /// </value>
    [Required]
    public string OutputFile { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether the build is a prerelease build.
    /// </summary>
    /// <value>
    /// When the value is <see langword="true"/>, each URL points to the preview part of the documentation site, at the
    /// path stated in <c>documentation.previewPath</c> of <c>buildvana.jsonc</c>. Otherwise, each URL points to the stable part.
    /// </value>
    public bool IsPrerelease { get; set; }

    /// <summary>
    /// Gets or sets the source files to search for each link that fails.
    /// </summary>
    /// <value>
    /// <para>The source files to search.</para>
    /// </value>
#pragma warning disable CA1819 // Properties should not return arrays - ITaskItem[] properties of MSBuild tasks are a known exception
    public ITaskItem[] SourceFiles { get; set; } = [];
#pragma warning restore CA1819

    protected override Undefined Run()
    {
        ThrowIfMissing(HomeDirectory, nameof(HomeDirectory));
        ThrowIfMissing(DocumentationFile, nameof(DocumentationFile));
        ThrowIfMissing(OutputFile, nameof(OutputFile));

        var source = ReadDocumentationFile();
        var document = ParseDocumentationFile(source);
        int rewrittenCount;
        IReadOnlyList<(XAttribute Link, DocumentationDiagnostic Diagnostic)> failures;
        try
        {
            (rewrittenCount, failures) = new DocumentationLinkRewriter(HomeDirectory, GetPreviewPath).Rewrite(document);
        }
        catch (DocumentationDiagnosticException e)
        {
            LogDiagnostic(e.Diagnostic);
            return Undefined.Value;
        }

        if (failures.Count > 0)
        {
            LogFailures(failures);
            return Undefined.Value;
        }

        WriteOutputFile(rewrittenCount > 0 ? Serialize(document) : source);
        return Undefined.Value;
    }

    private static void ThrowIfMissing(string value, string name)
        => BuildFailedException.ThrowIf(
            string.IsNullOrEmpty(value),
            string.Format(CultureInfo.InvariantCulture, Strings.MissingParameterFmt, name));

    private static byte[] Serialize(XDocument document)
    {
        var settings = new XmlWriterSettings { Encoding = Utf8Utility.Utf8NoBomEncoding, NewLineHandling = NewLineHandling.None };
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, settings))
        {
            document.Save(writer);
        }

        return stream.ToArray();
    }

    private byte[] ReadDocumentationFile()
    {
        try
        {
            return File.ReadAllBytes(DocumentationFile);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new BuildFailedException(
                string.Format(CultureInfo.InvariantCulture, Strings.CouldNotReadFileFmt, DocumentationFile, e.Message),
                e);
        }
    }

    private XDocument ParseDocumentationFile(byte[] source)
    {
        try
        {
            using var stream = new MemoryStream(source);
            return XDocument.Load(stream, LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);
        }
        catch (XmlException e)
        {
            throw new BuildFailedException(
                string.Format(CultureInfo.InvariantCulture, Strings.CouldNotReadFileFmt, DocumentationFile, e.Message),
                e);
        }
    }

    // The preview path comes from buildvana.jsonc, which a stable build does not read.
    private string GetPreviewPath()
    {
        if (!IsPrerelease)
        {
            return string.Empty;
        }

        var provider = new BuildvanaJsonConfigProvider(new FixedHomeDirectoryProvider(HomeDirectory));
        return BuildvanaConfigFactory.Create(provider.Config, null).Documentation.PreviewPath;
    }

    // Links with the same href fail for the same reason, so the diagnostic goes to each place of the href in the source files.
    // Without such a place, it goes to each failing link in the XML documentation file.
    private void LogFailures(IReadOnlyList<(XAttribute Link, DocumentationDiagnostic Diagnostic)> failures)
    {
        var locator = new DocumentationLinkLocator([.. SourceFiles.Select(item => item.GetMetadata("FullPath"))]);
        foreach (var group in failures.GroupBy(failure => failure.Link.Value, StringComparer.Ordinal))
        {
            var diagnostic = group.First().Diagnostic;
            var locations = locator.Locate(group.Key);
            if (locations.Count > 0)
            {
                foreach (var (file, line, column) in locations)
                {
                    LogDiagnostic(diagnostic with { File = file, Line = line, Column = column });
                }

                continue;
            }

            foreach (var (link, _) in group)
            {
                IXmlLineInfo lineInfo = link;
                LogDiagnostic(diagnostic with { File = DocumentationFile, Line = lineInfo.LineNumber, Column = lineInfo.LinePosition });
            }
        }
    }

    private void LogDiagnostic(DocumentationDiagnostic diagnostic)
        => Log.LogError(
            subcategory: null,
            errorCode: diagnostic.Code,
            helpKeyword: null,
            file: diagnostic.File,
            lineNumber: diagnostic.Line,
            columnNumber: diagnostic.Column,
            endLineNumber: 0,
            endColumnNumber: 0,
            message: "{0}",
            messageArgs: diagnostic.Message);

    // The output file keeps its time stamp when its content does not change, so that the copy to the output directory
    // is skipped.
    private void WriteOutputFile(byte[] content)
    {
        try
        {
            var isUnchanged = File.Exists(OutputFile) && File.ReadAllBytes(OutputFile).AsSpan().SequenceEqual(content);
            if (isUnchanged)
            {
                return;
            }

            if (Path.GetDirectoryName(OutputFile) is { Length: > 0 } directory)
            {
                _ = Directory.CreateDirectory(directory);
            }

            File.WriteAllBytes(OutputFile, content);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            BuildFailedException.ThrowNew(
                string.Format(CultureInfo.InvariantCulture, Strings.CouldNotWriteFileFmt, OutputFile, e.Message),
                e);
        }
    }
}
