---
title: XmlDocumentation
---

This module generates the XML documentation file of a library project.
In a project that generates none, it turns the documentation warnings of the compiler and StyleCop off.
In a repository with a documentation site, it also replaces the path of a page with its URL in the links of that file.

## Configuration

### `GenerateDocumentationFile` property

[`GenerateDocumentationFile`](https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props#generatedocumentationfile) is the .NET SDK property that turns the XML documentation file on.
The module defaults it to `true` for a [library project](../03-internal-use-properties.md#project-type), and leaves every other project to the .NET SDK, which defaults it to `false`.
Set it in a project file or in `Common.props`, as in any .NET project.
A project that sets `DocumentationFile` and not `GenerateDocumentationFile` generates the file, as the .NET SDK provides.

### `documentation.previewPath` setting

The path of the preview part of a documentation site, in `buildvana.jsonc`.
[The preview part of the site](#the-preview-part-of-the-site) says what the preview part is, and which links hold the path.

The value is a path relative to the URL of the site, such as `preview` or `docs/preview/`.
It holds segments separated by `/`, and a `/` at the end is optional.
A segment holds ASCII letters, digits, and the characters `.`, `_`, `~`, and `-`.
A segment does not start with a dot.
`bv` reports a string of any other form as [BV1107](../../05-bv/04-diagnostics.md#configuration-1100-1199).

The default is `preview/`.
An empty string states that the site has no preview part.

```jsonc
{
  "documentation": {
    "previewPath": "next"
  }
}
```

A hook reads the setting as `Documentation.PreviewPath` of [its configuration](../../05-bv/03-hooks.md#the-repository-configuration).
The value there ends with `/`, unless it is an empty string.

## Usage

### Documentation file

When `GenerateDocumentationFile` is `true`, the compiler writes `$(AssemblyName).xml` to the intermediate output directory, and the .NET SDK copies it next to the assembly.
`dotnet pack` puts the file in the package next to the assembly, and `dotnet publish` copies it to the publish directory.
`DocumentationFile` sets the path of the file.

The compiler reports CS1591 for every public type and member without a documentation comment, and [StyleCop](standard-analyzers.md#usestylecopanalyzers-property) reports SA1600 with it.

### Suppressed warnings

When `GenerateDocumentationFile` is not `true`, the module adds the documentation warnings to `NoWarn`, after the ones the project lists.
They are CS1573, CS1591, and CS1712 of the compiler, and SA0001 and SA1600 to SA1629 of StyleCop.

### Links to pages of the documentation site

A repository has a documentation site when its home directory holds `docgen.json`.
`docgen.json` is the configuration file of [Meziantou.DocumentationGenerator](https://github.com/meziantou/Meziantou.DocumentationGenerator) ("the generator").

When a repository has a documentation site, an XML comment can link a page of the site by the path of its Markdown file.
Buildvana SDK replaces the path with the URL of the page in the XML documentation file.

The replacement happens at every build, after the compiler writes the XML documentation file.
Therefore, both the build output and the published output hold the resulting URLs.

Write the path in the `href` attribute of a `<see>` or `<seealso>` element.
The path is relative to the home directory, with `/` as the separator.
An anchor may follow the path:

```csharp
/// <summary>
/// Represents a widget.
/// </summary>
/// <seealso href="docs/02-usage/01-policies.md#where-a-policy-comes-from">Where a policy comes from</seealso>
public sealed class Widget
{
}
```

The XML documentation file of the project then holds the URL of the page:

```xml
<seealso href="https://example.com/Lib/usage/update-policies.html#where-a-policy-comes-from">Where a policy comes from</seealso>
```

Buildvana SDK computes the URLs at every build, also when the code did not change.
A change to a page therefore reaches the XML documentation file at the next build.

The pages of a site are the Markdown files of one directory, the content root.
`content.root` of `docgen.json` states the content root, which is `docs` in the example.
A path starts with the content root, followed by `/`.
When the content root is the home directory itself, every `href` that holds no URL is a path.

A path must name the Markdown file of a page.
Buildvana SDK compares the names of the folders and of the file with their case, on every platform.
A path in another case therefore names no page, also on Windows.
A path with `.` or `..` in place of a name names no page either, as in `docs/02-usage/../index.md`.
Neither does a path with two `/` in a row, as in `docs/02-usage//01-policies.md`.
A file matched by `content.exclude` of `docgen.json` is no page of the site.

When a path names no page, the build fails with one of the diagnostics BVSDK1800 to BVSDK1805.
Each of them states one cause, such as a file that does not exist.

An anchor must name a heading of the page.
The anchor of a heading is its id in the published page.
The generator computes the id by the rules of GitHub, so "Where a policy comes from" becomes `where-a-policy-comes-from`.
Buildvana SDK copies the anchor to the URL unchanged.
When an anchor is empty, the build fails with BVSDK1806.
When an anchor names no heading, the build fails with BVSDK1807.

An anchor cannot name a level 1 heading at the top of a page.
The generator shows the title of a page itself, and removes that heading from the published page.
With such an anchor, the build fails with BVSDK1808.

Each diagnostic from BVSDK1800 to BVSDK1808 points at the `href` in the source file, with its line and its column.
[XmlDocumentation module (1800-1899)](../04-diagnostics.md#xmldocumentation-module-1800-1899) lists every diagnostic of the module, with its message.

Buildvana SDK leaves every other `href` as it is.
An `href` that holds a URL is a link already.
An `href` that holds neither a URL nor a path stays too.
The generator reports such an `href` as error DG4008, when it builds the API reference of the package.

### The URL of a page

The URL that replaces a path is the URL of the page in the site.
The generator takes that URL from the titles of the page and of its folders, and not from the names of the files.

In the example above, `docgen.json` holds these values:

```json
{
  "site": { "url": "https://example.com", "basePath": "/Lib/" },
  "content": { "root": "docs" }
}
```

The folder `docs/02-usage` has the title "Usage" in its `_folder.yml` file.
The page has the title "Update policies" in its front matter.
The URL of the page is therefore `https://example.com/Lib/usage/update-policies.html`.

The URL has these parts, in this order:

- the scheme, the host, and the port of `site.url`;
- `site.basePath`, or `/` when `docgen.json` states none;
- the path of the preview part, in a prerelease build, as [The preview part of the site](#the-preview-part-of-the-site) says;
- the segment of each folder between the content root and the page, followed by `/`;
- the segment of the page, followed by `.html`.

`site.url` must hold an absolute URL, with the scheme `http` or `https`.
Otherwise, the build fails with BVSDK1809.

Buildvana SDK takes no path from `site.url`.
With `"url": "https://example.com/Lib"` and no `site.basePath`, the URL of the page is `https://example.com/usage/update-policies.html`.
State the path of the site in `site.basePath`, as in `"basePath": "/Lib/"`.
The generator reports a `site.url` that holds a path as error DG1006.

The segment of a folder is the `slug` of its `_folder.yml` file.
Without a `slug`, the segment comes from the `title` of that file, as `usage` comes from "Usage".
Without a `title`, it comes from the name of the folder, without a number prefix such as `02-`.

The segment of a page is the `slug` of its front matter.
Without a `slug`, the segment comes from the title of the page, as `update-policies` comes from "Update policies".
The title of a page is the first of these that the page has:

- the `title` of its front matter;
- a level 1 heading at the top of the page;
- the name of the file, without a number prefix and without its extension, as `policies` for `01-policies.md`.

`index.md` in the content root is the home page of the site.
Its URL has no segment of its own, as in `https://example.com/Lib/`.

Buildvana SDK computes each URL by the rules of the generator, and does not run the generator.
A later version of the generator may change the rules.
A link then points at no page, and no diagnostic reports it.
Check the links of a package after you update the generator.

### The preview part of the site

A documentation site may have two parts, and each part describes one release.
The stable part describes the latest stable release.
The preview part describes the latest release, stable or prerelease, and sits in a folder of the stable part.
The workflow that publishes the site decides how it builds the two parts.

A prerelease build links the preview part.
A build is a prerelease build when the [`VERSION` file](versioning.md#version-file) marks a prerelease line.
In such a build, each URL holds the path of the preview part after `site.basePath`:

```xml
<seealso href="https://example.com/Lib/preview/usage/update-policies.html#where-a-policy-comes-from">Where a policy comes from</seealso>
```

Every other build links the stable part, as the examples above show.

[`documentation.previewPath`](#documentationpreviewpath-setting) states the path of the preview part, and its default is `preview/`.
For a site with no preview part, set it to an empty string.
A prerelease build then links the stable part.
Without the empty string, a prerelease build links pages under `preview/`, and such a site has none.

## Diagnostics

The module raises the diagnostics of the [XmlDocumentation module (1800-1899)](../04-diagnostics.md#xmldocumentation-module-1800-1899) range.

## Migrating from `XmlDocs`

Buildvana SDK read `XmlDocs` in place of `GenerateDocumentationFile`, with the same defaults, and overwrote a `GenerateDocumentationFile` set by the project.
Replace every `XmlDocs` with `GenerateDocumentationFile`, in project files and in `Common.props`.
A project that set neither needs no change.
