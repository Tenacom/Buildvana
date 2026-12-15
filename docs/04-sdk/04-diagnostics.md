---
title: Diagnostics
x-instructions:
  - sdk-diagnostics.md
---

Every diagnostic Buildvana SDK raises has a `BVSDK` prefix and a four-digit number from 1000 up.
This page lists them by range, with the severity, the message, and the meaning of each.

## Ranges

Each module owns a range of 100 numbers, as the sections below list them.
The first two ranges belong to Buildvana SDK itself, and the third to its source generators.
A `...` in a message stands for a value the message carries, such as a file name.

A row with _(retired)_ in the Severity column holds a retired id.
Buildvana SDK does not raise a retired id, and gives it to no other diagnostic.

## Buildvana SDK core (1000-1049)

| Code      |  Severity   | Message                                                 | Description                                                                                                                                        |
| --------- | :---------: | ------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------- |
| BVSDK1000 |    Error    | Sdk.props not imported.                                 | `Sdk.targets` was imported, and `Sdk.props` was not.                                                                                               |
| BVSDK1001 |    Error    | Sdk.targets not imported.                               | `Sdk.props` was imported, and `Sdk.targets` was not.                                                                                               |
| BVSDK1002 |    Error    | Sdk.props and Sdk.targets are in different directories. | `Sdk.props` and `Sdk.targets` come from two versions of Buildvana SDK. Look for a stray `Version` attribute on the `<Import>` elements.            |
| BVSDK1003 |    Error    | Home directory not defined.                             | No [home marker](../02-directory-structure.md#location-of-the-home-directory) exists above the project directory, so `HomeDirectory` has no value. |
| BVSDK1004 |    Error    | Buildvana SDK requires at least MSBuild v...            | The MSBuild version is below the [minimum](../index.md#toolchain).                                                                                 |
| BVSDK1005 | _(retired)_ |                                                         |                                                                                                                                                    |
| BVSDK1006 |    Error    | BeforeNETSdk.targets not imported.                      | The project SDK does not layer on `Microsoft.NET.Sdk`, or the project overwrote `BeforeMicrosoftNETSdkTargets` instead of appending to it.         |

## Buildvana SDK tasks (1050-1099)

The diagnostics below can come from any task in `Buildvana.Sdk.Tasks.dll`.
A diagnostic specific to one task is listed under its module.

| Code      | Severity | Message                                  | Description                                                                                                                                                          |
| --------- | :------: | ---------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| BVSDK1050 |  Error   | Parameter '...' is missing or empty.     | A Buildvana SDK module called a task without a required parameter. [Open an issue](https://github.com/Tenacom/Buildvana/issues/new/choose).                          |
| BVSDK1051 |  Error   | The file '...' could not be created. ... | A task could not write a file. Clean the project and rebuild it. When the problem persists, [open an issue](https://github.com/Tenacom/Buildvana/issues/new/choose). |
| BVSDK1052 |  Error   | The file '...' could not be read. ...    | A task could not read a file. Clean the project and rebuild it. When the problem persists, [open an issue](https://github.com/Tenacom/Buildvana/issues/new/choose).  |

## Source generators (1100-1199)

| Code      | Severity | Message                                                                   | Description                                                                                                                                          |
| --------- | :------: | ------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------- |
| BVSDK1100 |  Error   | Buildvana SDK source generators are only supported in C# projects.        | The language of the project is not C#.                                                                                                               |
| BVSDK1101 |  Error   | Buildvana SDK source generators require Roslyn version ... or later (...) | The Roslyn version is below the minimum. [Toolchain](../index.md#toolchain) lists the .NET SDK and Visual Studio versions that ship a supported one. |

## AssemblySigning module (1200-1299)

| Code      | Severity | Message                                               | Description                                                                                                                                     |
| --------- | :------: | ----------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------- |
| BVSDK1200 |  Error   | Certificate file '...' not found.                     | The `.pfx` file that `AssemblyOriginatorKeyFile` names does not exist.                                                                          |
| BVSDK1201 |  Error   | Cannot extract certificate from '...'.                | The `.pfx` file that `AssemblyOriginatorKeyFile` names is invalid, or `AssemblyOriginatorKeyPassword` holds the wrong password, or no password. |
| BVSDK1202 |  Error   | '...' does not contain an exportable RSA private key. | The `.pfx` file that `AssemblyOriginatorKeyFile` names holds no RSA private key that can be exported to a `.snk` file.                          |

## JetBrainsAnnotations module (1300-1399)

| Code      | Severity | Message                                               | Description                                                                                                                                                                                               |
| --------- | :------: | ----------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| BVSDK1300 |  Error   | Could not export JetBrains annotations for '...'. ... | The export of the ReSharper external annotations failed, and the message says why. Clean and rebuild. When the problem persists, [open an issue](https://github.com/Tenacom/Buildvana/issues/new/choose). |

## AdditionalAssemblyInfo module (1400-1499)

| Code      | Severity | Message                                                                  | Description                                                                                                            |
| --------- | :------: | ------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------- |
| BVSDK1400 | Warning  | Additional assembly info generation is not supported for language '...'. | `GenerateAdditionalAssemblyInfo` is `true` in a project whose language is not C#, and Buildvana SDK generates nothing. |

## NuGetPack module (1500-1599)

| Code      | Severity | Message                                                 | Description                                                                                                                                         |
| --------- | :------: | ------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------- |
| BVSDK1500 |  Error   | Specified license file '...' does not exist.            | The file that `PackageLicensePath` names does not exist.                                                                                            |
| BVSDK1501 |  Error   | Specified license file '...' was not found.             | The file that `PackageLicenseFile` names exists neither in the project directory nor in a directory above it.                                       |
| BVSDK1502 |  Error   | No license file found.                                  | No license file was specified, and no default license file exists. Set `LicenseFileInPackage` to `false` to pack no license file.                   |
| BVSDK1503 |  Error   | Specified third-party notice file '...' does not exist. | The file that `PackageThirdPartyNoticePath` names does not exist.                                                                                   |
| BVSDK1504 |  Error   | Specified third-party notice file '...' was not found.  | The file that `PackageThirdPartyNoticeFile` names exists neither in the project directory nor in a directory above it.                              |
| BVSDK1505 |  Error   | No third-party notice file found.                       | No third-party notice file was specified, and no default one exists. Set `ThirdPartyNoticeInPackage` to `false` to pack no third-party notice file. |
| BVSDK1506 |  Error   | Specified package icon file '...' does not exist.       | The file that `PackageIconPath` names does not exist.                                                                                               |
| BVSDK1507 |  Error   | Specified package icon file '...' was not found.        | The file that `PackageIcon` names exists neither in the project directory nor in a directory above it.                                              |
| BVSDK1508 |  Error   | No package icon file found.                             | No package icon file was specified, and no default one exists. Set `IconInPackage` to `false` to pack no icon.                                      |
| BVSDK1509 |  Error   | Specified README file '...' does not exist.             | The file that `PackageReadmePath` names does not exist.                                                                                             |
| BVSDK1510 |  Error   | Specified README file '...' was not found.              | The file that `PackageReadmeFile` names exists neither in the project directory nor in a directory above it.                                        |
| BVSDK1511 |  Error   | No README file found for package.                       | No README file was specified, and no default one exists. Set `ReadmeFileInPackage` to `false` to pack no README file.                               |

## StandardAnalyzers module (1700-1799)

The module raises no diagnostic.

## XmlDocumentation module (1800-1899)

The diagnostics below are about a [link from an XML comment to a page of the documentation site](05-modules/xml-documentation.md#links-to-pages-of-the-documentation-site).
A path in a message has the form of a path in an `href`: relative to the home directory, with `/` as the separator.

| Code      | Severity | Message                                                      | Description                                                                                                                                                                                                                                                                                                                       |
| --------- | :------: | ------------------------------------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| BVSDK1800 |  Error   | '...' does not exist.                                        | A folder or the file in the path of a link does not exist. The value is the path up to the first name that does not exist, such as `docs/05-bx` for `docs/05-bx/commands.md`. A file in place of a folder holds nothing, so the value for `docs/index.md/x.md` is that whole path.                                                |
| BVSDK1801 |  Error   | '...' differs in case from '...'.                            | A folder or the file in the path of a link exists with a name in another case. The first value is the path up to that name, and the second value is the same path with the name as it exists. Buildvana SDK compares names with their case on every platform, Windows included.                                                   |
| BVSDK1802 |  Error   | The documentation site skips '...'.                          | The generator of the documentation site does not read a folder or the file in the path of a link. It skips a hidden file or folder, a system file or folder, and a reparse point, such as a symbolic link. On Linux, a name that starts with a dot makes a file or a folder hidden. The value is the path up to the skipped name. |
| BVSDK1803 |  Error   | '...' is not a Markdown file.                                | The path of a link names a folder, or a file whose extension is not `.md`, such as `docs/images/logo.svg`.                                                                                                                                                                                                                        |
| BVSDK1804 |  Error   | 'content.exclude' excludes '...'.                            | `content.exclude` of `docgen.json` matches the Markdown file in the path of a link, so the documentation site does not hold the page.                                                                                                                                                                                             |
| BVSDK1805 |  Error   | The link '...' has an empty anchor.                          | The `href` of a link ends with `#`. The value is the whole `href`.                                                                                                                                                                                                                                                                |
| BVSDK1806 |  Error   | '...' has no heading '...'.                                  | The anchor of a link is the id of no heading of the page. The first value is the path of the page, and the second value is the anchor.                                                                                                                                                                                            |
| BVSDK1807 |  Error   | The documentation site removes the heading '...' from '...'. | The anchor of a link is the id of a level 1 heading at the top of the page. The generator of the documentation site shows the title of a page itself, and removes that heading from the published page. The first value is the anchor, and the second value is the path of the page.                                              |
| BVSDK1808 |  Error   | 'docgen.json' states no absolute URL in 'site.url'.          | An XML comment links a page by its path, and `site.url` of `docgen.json` holds no absolute URL with the scheme `http` or `https`.                                                                                                                                                                                                 |
| BVSDK1809 |  Error   | The content root '...' does not exist.                       | An XML comment links a page by its path, and the directory stated in `content.root` of `docgen.json` does not exist. The value is that directory, relative to the home directory, such as `docs`.                                                                                                                                 |
| BVSDK1810 |  Error   | Could not read 'docgen.json'. ...                            | An `href` of an XML comment holds no URL, and `docgen.json` cannot be read, is not valid JSON, or holds a value of the wrong type. The value says why.                                                                                                                                                                            |
| BVSDK1811 |  Error   | Could not read the front matter of '...'. ...                | The Markdown file of a linked page cannot be read, or its front matter is not valid YAML. The first value is the path of the file, and the second value says why. A page without a front matter is no error, and neither is a front matter that holds no YAML mapping.                                                            |
| BVSDK1812 |  Error   | Could not read '...'. ...                                    | The `_folder.yml` file of a folder above a linked page cannot be read, or is not valid YAML. The first value is the path of the file, and the second value says why. A missing file is no error, and neither is one that holds no YAML mapping.                                                                                   |

Each diagnostic points at a file, and at a line and a column where it has one.
The build output shows the diagnostic at that place, and so does an IDE.

- BVSDK1800 to BVSDK1807 point at the `href` in a source file.
- BVSDK1808 to BVSDK1810 point at `docgen.json`, and the build reports each of them once, whatever the number of links.
  BVSDK1810 has a line and a column when the JSON is not valid.
- BVSDK1811 points at the Markdown file of the page, and BVSDK1812 at the `_folder.yml` file.
  Each has a line and a column when the YAML is not valid.

For BVSDK1800 to BVSDK1807, Buildvana SDK looks for the `href` in the source files of the project, on the lines that start with `///`.
When several comments hold the same `href`, the build reports the diagnostic at each of them.

An `href` may be on no such line, as when an `<include>` element brings a comment in from another file.
The diagnostic then points at the link in the XML documentation file, in the intermediate output directory.

## AlternatePack module (1900-1999)

| Code      | Severity | Message                                                          | Description                                                                              |
| --------- | :------: | ---------------------------------------------------------------- | ---------------------------------------------------------------------------------------- |
| BVSDK1900 |  Error   | InnoSetup item '...' does not specify a script.                  | An `InnoSetup` item has no `Script` metadata.                                            |
| BVSDK1901 |  Error   | InnoSetup script '...' referenced by '...' does not exist.       | The `Script` metadata of an `InnoSetup` item names a file that does not exist.           |
| BVSDK1902 |  Error   | InnoSetup item '...' refers to non-existent PublishFolder '...'. | The `SourcePublishFolder` metadata of an `InnoSetup` item names no `PublishFolder` item. |

## Versioning module (2000-2099)

| Code      | Severity | Message                                             | Description                                                                |
| --------- | :------: | --------------------------------------------------- | -------------------------------------------------------------------------- |
| BVSDK2000 |  Error   | Version file (VERSION) not found in home directory. | `UseVersioning` is `true`, and the home directory holds no `VERSION` file. |

## ReleaseAssetList module (2100-2199)

The module raises no diagnostic.

## Wine module (2200-2299)

| Code      | Severity | Message                                                                                                 | Description                                                                                                                                                                   |
| --------- | :------: | ------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| BVSDK2200 |  Error   | One or more tools need Wine to run on this system, but no Wine invocation command has been defined: ... | A `NeedWine` item exists, the build runs on Linux or macOS, and `WineCommand` is empty. [`WineCommand` property](05-modules/wine.md#winecommand-property) says how to set it. |

## ThisAssemblyClass module (2300-2399)

| Code      | Severity | Message                                                                          | Description                                                                                                                                                                         |
| --------- | :------: | -------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| BVSDK2300 | Warning  | ThisAssembly class generation is only supported in C# projects (Language='...'). | `GenerateThisAssemblyClass` is `true` in a project whose language is not C#, and Buildvana SDK generates no class.                                                                  |
| BVSDK2301 |  Error   | Constant '...' has invalid value '...'                                           | The `Value` metadata of a `ThisAssemblyConstant` item does not follow the [constants syntax](02-constants-syntax.md): the type is unknown, or the value does not parse as the type. |
