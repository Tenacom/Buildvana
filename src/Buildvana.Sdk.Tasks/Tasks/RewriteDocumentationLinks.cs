// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Buildvana.Core;
using Buildvana.Core.Configuration;
using Buildvana.Core.HomeDirectory;
using Buildvana.Sdk.Internal;
using Buildvana.Sdk.Resources;
using Microsoft.Build.Framework;

namespace Buildvana.Sdk.Tasks;

/// <summary>
/// Replaces the path of a page of the documentation site with the absolute URL of the page, in an XML documentation file.
/// This class cannot be inherited.
/// </summary>
/// <remarks>
/// <para>The task fails when a link names no page of the documentation site, or no heading of its page.</para>
/// <para>The task also fails when it cannot read <c>docgen.json</c>, or when <c>docgen.json</c> states no absolute URL in
/// <c>site.url</c>.</para>
/// <para>The task also fails when it cannot read the front matter of a linked page, or a <c>_folder.yml</c> file above
/// the page.</para>
/// </remarks>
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

    protected override Undefined Run()
    {
        ThrowIfMissing(HomeDirectory, nameof(HomeDirectory));
        ThrowIfMissing(DocumentationFile, nameof(DocumentationFile));
        ThrowIfMissing(OutputFile, nameof(OutputFile));

        var source = ReadDocumentationFile();
        var document = ParseDocumentationFile(source);
        var (rewrittenCount, errors) = new DocumentationLinkRewriter(HomeDirectory, GetPreviewPath).Rewrite(document);
        foreach (var error in errors)
        {
            Log.LogError("{0}", error);
        }

        if (errors.Count == 0)
        {
            WriteOutputFile(rewrittenCount > 0 ? Serialize(document) : source);
        }

        return Undefined.Value;
    }

    private static void ThrowIfMissing(string value, string name)
        => BuildFailedException.ThrowIf(
            string.IsNullOrEmpty(value),
            string.Format(CultureInfo.InvariantCulture, Strings.MissingParameterFmt, name));

    private static byte[] Serialize(XDocument document)
    {
        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), NewLineHandling = NewLineHandling.None };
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
            return XDocument.Load(stream, LoadOptions.PreserveWhitespace);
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
            throw new BuildFailedException(
                string.Format(CultureInfo.InvariantCulture, Strings.CouldNotWriteFileFmt, OutputFile, e.Message),
                e);
        }
    }
}
