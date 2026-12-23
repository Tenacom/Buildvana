---
title: Self-update
description: "Lists what bv self-update updates, how it picks the target version, what it reports, and its options and exit codes."
x-type: reference
x-reader: "A developer who maintains a repository built with Buildvana. The reader moves the repository to a new version of Buildvana, and repairs it when its Buildvana versions disagree. The reader knows NuGet, central package management, `global.json`, and the tool manifest. The reader also knows the basics of Buildvana: the home directory, `Common.props` and `Common.targets`, `buildvana.jsonc`, and the build pipeline of `bv`."
x-questions:
  - "What does `bv self-update` change in my repository?"
  - "What does the command report?"
  - "Why did the command leave one of my versions alone?"
  - "What happens when the new version does not accept my `buildvana.jsonc`?"
  - "Which version does the command move my repository to?"
  - "How do I move to a prerelease, or to a version I choose?"
  - "How do I repair a repository whose Buildvana versions disagree?"
  - "What does \"Handing off to bv\" mean, and which `bv` does the work?"
  - "Why does the command stop, mentioning a downgrade, and how do I make it go ahead?"
  - "Which options and exit codes does the command have?"
x-instructions:
  - self-update.md
---

`bv`, `Buildvana.Sdk`, and `Buildvana.Runtime` work together and interact frequently.
A repository needs to use the same version for all three.

A _Buildvana version_ of the repository is a version of one of the above-listed packages, stated in a repository file.
Several files state a Buildvana version, and `bv self-update` moves all of them to one _target version_.

`bv dependencies` leaves management of Buildvana versions to this command, as [its documentation](dependencies/01-pins-scopes-policies.md#the-buildvana-family) says.

```text
bv self-update [OPTIONS]
```

## Options

<!--
Accepted wording in this section:
- The row of `--repair` says "Sync", and the other rows say "Move". The other options move every Buildvana version, and `--repair` leaves the one of the tool manifest in place.
- The sentence below the table is passive, so that the options stay its subject.
-->

| Option                    | Meaning                                                                            |
| ------------------------- | ---------------------------------------------------------------------------------- |
| [`--force`](#downgrades)  | Allow a downgrade.                                                                 |
| [`--preview`](#--preview) | Move to the latest available version, prereleases included.                        |
| [`--repair`](#--repair)   | Sync all other Buildvana versions to the `bv` version stated in the tool manifest. |
| [`--to <VERSION>`](#--to) | Move to a specific version.                                                        |

Only one of `--preview`, `--repair`, and `--to` can be used at a time.

## Exit codes

`bv self-update` returns the [exit codes of every `bv` command](../04-diagnostics.md#exit-codes).

| Code | When                                                                                                                                                                                    |
| ---: | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
|    0 | The update is complete. A run that warns about [`buildvana.jsonc`](#buildvanajsonc) still exits with 0.                                                                                 |
|    1 | The command refused a [downgrade](#downgrades), could not pick [the target version](#the-target-version), could not use the [tool manifest](#tool-manifest), or could not write a file. |
|    2 | The command line contains an unknown option, conflicting options, or an invalid version value.                                                                                          |
|    3 | The .NET CLI failed: for example, no package source has the version given with [`--to`](#--to).                                                                                         |
|  130 | The user ended the run with Ctrl-C.                                                                                                                                                     |

## What the command updates

The command updates six places: the tool manifest, `global.json`, the MSBuild files, the file-based apps, the files of the additional package groups, and `buildvana.jsonc`.
Each section below says what the command reads in one place, and what it leaves alone there.

At the end of a run, the command reports what it did to each Buildvana version found, one line per version.
[The report](#the-report) explains these lines.

### Tool manifest

The command sets the `bv` entry of the tool manifest to the target version.
It reads the tool manifest of the [home directory](../../02-directory-structure.md#home-directory), [`dotnet-tools.json`](../../02-directory-structure.md#dotnet-toolsjson), and no other.

The command updates the tool manifest through the `dotnet tool` command.
The .NET CLI also downloads `bv` at the target version, so the next `dotnet bv` runs that version.

To change the `bv` entry, the .NET CLI writes the whole tool manifest again.
The command keeps the line endings of the file, LF or CRLF.
The command also keeps the final newline of the file, if present.

The rest of the format comes from the .NET CLI.
The written file has an indentation of two spaces, and no byte order mark.

The tool manifest is the first place that gets the update.
When its update fails, the command stops before it changes any other file.

A tool manifest may not be ready for the update:

- When the tool manifest has no `bv` entry, the command adds the entry.
- When the home directory has no tool manifest, the command creates one.
  The new file has LF line endings and a final newline, on every platform.
- In both cases above, the command fails when you pass [`--repair`](#--repair), which takes the target version from the `bv` entry.
- When the `bv` entry has no version, or an invalid one, the command fails.
  Correct or remove the entry by hand, then run the command again.
- When the tool manifest is under `.config`, the command fails.
  [Migration from `.config\dotnet-tools.json`](../../02-directory-structure.md#migration-from-configdotnet-toolsjson) says how to move the file.

The command leaves alone a `bv` entry in the tool manifest of a subdirectory.
That entry is a [pin](dependencies/01-pins-scopes-policies.md#pins), and `bv dependencies` manages it.

### `global.json`

The command sets the `Buildvana.Sdk` entry under `msbuild-sdks` in [`global.json`](../../02-directory-structure.md#globaljson) to the target version.
It changes nothing else in the file.

When the entry or the `msbuild-sdks` section is missing, the command adds it.
When the home directory has no `global.json`, the command creates the file.

### MSBuild files

An MSBuild file is a file whose extension is `.props` or `.targets`, or ends in `proj`, as `.csproj` does.

The command searches the home directory and its subdirectories for MSBuild files.
It skips:

- a file that Git ignores;
- the `artifacts` and `.buildvana-temp` directories of the home directory;
- a directory named `bin`, `obj`, or `node_modules`;
- a subdirectory that is [a home directory of its own](../../02-directory-structure.md#location-of-the-home-directory), such as a Git submodule, or a sample with a `buildvana.jsonc` of its own.

In an MSBuild file, the command reads the `PackageVersion`, `GlobalPackageReference`, and `PackageReference` items.
An item counts when its `Include` attribute names `bv`, `Buildvana.Sdk`, or `Buildvana.Runtime`, and the item has a `Version`.
The command sets the `Version` to the target version, and changes nothing else in the file.

An item with another name counts in one case alone, described in [Additional package groups](#additional-package-groups) below.

The command reads a file as text, and runs no MSBuild evaluation.
It therefore updates an item whatever a `Condition` says.

A `Version` that is not one literal version stays as it is, and [the report](#the-report) says `left alone`.
Examples are a property reference (`$(BuildvanaVersion)`), a version range (`[2.0.0,3.0.0)`), and a floating version (`2.*`).
The command treats an exact match (`[2.2.6]`) as a range, as NuGet does.  
`bv dependencies` leaves such versions alone too, and [its documentation](dependencies/01-pins-scopes-policies.md#unmanaged-versions) says why.

The command does not read the following, and reports nothing about them:

- a `VersionOverride`;
- an item with an `Update` attribute in place of `Include`;
- an item inside an XML comment.

### File-based apps

The file-based apps of a repository are the `.cs` files under `.buildvana/hooks/`.
The `fileBasedApps` setting of `buildvana.jsonc` can specify more locations for file-based apps.

The command skips the same files and directories as it does for MSBuild files.

In a file-based app, the command reads the `#:package` and `#:sdk` directives that name one of the three packages with a version.
It sets the version of each directive to the target version:

```csharp
#:package Buildvana.Runtime@2.2.99-preview
```

A version that is not one literal version stays as it is, as in an MSBuild file, and [the report](#the-report) says `left alone`.

A directive without a version holds nothing to update, and gets no line in the report.
In a file-based app, Buildvana SDK [gives `Buildvana.Runtime` the version of `Buildvana.Sdk`](../../04-sdk/05-modules/file-based-apps.md#package-directive), so `#:package Buildvana.Runtime` with no version works fine.

### Additional package groups

A repository may state package versions in files of its own, under an item name of its own.
An _additional package group_ is a set of such files, together with their item name.
The `dependencies.additionalPackages` setting of [`buildvana.jsonc`](../../03-configuration-file.md#settings) declares the groups, as [the documentation of `bv dependencies`](dependencies.md#additional-package-groups) describes.

The `files` setting of a group selects the files of the group.
The `items` setting of the group states its item name.

In each file of a group, the command reads the items with the item name of the group.
The extension of the file does not matter, so the command reads a file such as `Versions.xml` too.

What [MSBuild files](#msbuild-files) says about an item holds for these items too.
For example, an item counts when it names one of the three packages and has a `Version`.
The command reads a file of a group as text too, and runs no MSBuild evaluation.

A group has no effect outside its files.
Suppose that the item name of a group is `MyPackageVersion`.
A `MyPackageVersion` item in a file outside that group keeps its version, and gets no line in [the report](#the-report).

A file of a group may also be an MSBuild file, as a file named `Versions.props` is.
In such a file, the command reads the items with the item name of the group.
The command reads the `PackageVersion`, `GlobalPackageReference`, and `PackageReference` items there too.

A file may match the `files` setting of two groups.
The file then belongs to the first of the two, in the order of `buildvana.jsonc`.
In that file, the item name of the second group has no effect.

The command skips the same files and directories as it does for MSBuild files.
It does not read a skipped file, even when the `files` setting of a group selects that file.

### `buildvana.jsonc`

The command updates the schema reference of [`buildvana.jsonc`](../../03-configuration-file.md), which is its `$schema` property.
When the URL has the form below, the command sets the version segment to the target version:

```text
https://raw.githubusercontent.com/Tenacom/Buildvana/<version>/schemas/buildvana.schema.json
```

The command leaves a URL of any other form alone.
It adds no `$schema` property to a file that has none.

A `buildvana.jsonc` that `bv` cannot load does not fail the command.
`bv` reports each problem of the file as a warning, completes the update, and returns exit code 0.
The update includes the schema reference of the file.

The `bv` that you invoked may [hand off](#handoff) the run to the `bv` at the target version.
Each of the two then loads `buildvana.jsonc` and prints its own warnings.

In the run below, the invoked `bv` was at the target version, and met a setting that it does not know:

```text
warning: buildvana.jsonc could not be read; file-based apps are searched only under .buildvana/hooks, and Buildvana versions only under the built-in item types.
warning: buildvana.jsonc does not load cleanly with this bv version: Invalid C:\work\repo\buildvana.jsonc
C:\work\repo\buildvana.jsonc(5,23): error BV1103: Unknown property 'updateSchedule'.
```

The first warning says what the command could not take from the file.
The command then searches for file-based apps under `.buildvana/hooks/` alone.
The command also runs as if `buildvana.jsonc` declared no [additional package group](#additional-package-groups).
A Buildvana version left out for either reason keeps its value, and gets no line in the report.

The second warning carries the diagnostics of the file, as listed in [Configuration](../04-diagnostics.md#configuration-1100-1199).
Correct the file, because every other command that reads it fails until you do.
Then run `bv self-update --repair`, so that it finds the Buildvana versions it left out.

## The target version

Without an option, `bv self-update` picks the target version from the versions available in [the package sources of the repository](dependencies.md#where-versions-come-from).

`--preview`, `--to`, and `--repair` each change the choice.

### Downgrades

If any Buildvana version in the repository is above the target version, the requested self-update is a downgrade.
The command refuses a downgrade before it changes anything, unless you specify the `--force` option:

```text
error: The version given with --to is 2.2.5-preview, but the tool manifest has bv 2.2.6-preview, global.json has Buildvana.Sdk 2.2.6-preview, .buildvana/hooks/deps/post-update.cs has Buildvana.Runtime 2.2.6-preview, and Directory.Packages.props has Buildvana.Runtime 2.2.6-preview: updating would be a downgrade. Run 'dotnet bv self-update --to <version>' with a version at or above every Buildvana version, or pass --force to downgrade to 2.2.5-preview.
```

The schema reference in `buildvana.jsonc` is not a Buildvana version, so its version may go down without `--force`.

### Default behavior

The _starting version_ is the `bv` version stated in the tool manifest.
When the tool manifest has no `bv` entry, it is the version of the `bv` that you invoked.
The same holds when the home directory has no tool manifest.

The command asks the package sources for the versions of `bv`, ignoring delisted versions.
The target version is the first of these that exists:

1. the latest stable version at or above the starting version;
2. the latest prerelease at or above the starting version, when the starting version is a prerelease;
3. the starting version itself.

> [!NOTE]
> **A repository at a prerelease does not necessarily move to the latest prerelease.**  
> When a stable version and a newer prerelease are both above the starting version, the command picks the stable version.
>
> For example, a repository at 2.2.1-preview moves to 2.2.7 when the package sources list 2.2.7 and 2.3.1-preview.

When the target version is the same as the starting version, the command still moves every Buildvana version of the repository to it.

The command fails, and changes nothing, in three cases:

- no package source is configured;
- no package source knows `bv`;
- a package source cannot answer.

### `--preview`

With this option, the target version is the latest version at or above the starting version, stable or prerelease:

- When a stable version and a newer prerelease are both above the starting version, `bv self-update --preview` picks the prerelease instead of the stable version.
- When only prereleases are available above a stable starting version, `--preview` picks the latest prerelease, where the default behavior keeps the starting version.

Therefore, a repository at 2.2.2, when 2.2.7 and 2.2.8-preview are available, moves to the latter.
The command retains its [default behavior](#default-behavior) in all other respects.

### `--repair`

This option repairs a repository whose Buildvana versions disagree.
When `global.json` disagrees with the running `bv`, [the SDK version check](../01-command-line.md#the-sdk-version-check-fails) fails.
Its message suggests `--repair` as a remedy.
`bv self-update` itself runs no SDK version check.

With this option, every other Buildvana version moves to the one stated in the tool manifest for `bv`.
If the home directory has no tool manifest, or the tool manifest has no `bv` entry, the command fails.

> [!NOTE]
> `bv self-update --repair` does not query package sources for `bv` versions.

A Buildvana version above the one of the tool manifest makes the run a [downgrade](#downgrades).
The command will fail, unless you specify `--force` together with `--repair`.

The .NET CLI still runs on the tool manifest, and leaves the `bv` entry as it is.
A [handoff](#handoff) follows when the invoked `bv` is not at the version of that entry.

### `--to`

`--to <VERSION>` states the target version explicitly.

The command does not query package sources for `bv` versions.
**The specified version must be available** though.
Otherwise, the .NET CLI fails, and no file changes.

A version below a Buildvana version of the repository is a [downgrade](#downgrades).
The command will fail, unless you specify `--force` together with `--to <VERSION>`.

## The report

The report is the result of the command, and goes to [standard output](../01-command-line.md#output-streams) at every verbosity.

```text
bv: 2.2.6-preview -> 2.2.99-preview (tool manifest)
Buildvana.Sdk: 2.2.6-preview -> 2.2.99-preview (global.json)
Buildvana.Runtime: 2.2.6-preview -> 2.2.99-preview (.buildvana/hooks/deps/post-update.cs)
Buildvana.Runtime: 2.2.6-preview -> 2.2.99-preview (Directory.Packages.props)
Buildvana.Runtime: $(BuildvanaVersion) (src/MyTool/MyTool.csproj, left alone)
buildvana.jsonc: schema reference updated
```

The report has one line per Buildvana version, stating the package, the version, and the containing file.
Versions are reported in the following order:

- `bv` in the tool manifest;
- `Buildvana.Sdk` in `global.json`;
- every other Buildvana version, in the order in which the search meets its containing file.

A line without `->` ends with a justification, after the containing file:

| Justification | Meaning                                                                                                                                             |
| ------------- | --------------------------------------------------------------------------------------------------------------------------------------------------- |
| `added`       | The tool manifest or `global.json` had no entry for the package, and the command added one.                                                         |
| `unchanged`   | The version was the target version already.                                                                                                         |
| `left alone`  | The version is not one literal version, so the command did not change it.<br>It will not count when checking for a [downgrade](#downgrades) either. |

If `buildvana.jsonc` is present, an additional line names it and tells what the command did with it:

| Text                                              | Meaning                                                               |
| ------------------------------------------------- | --------------------------------------------------------------------- |
| `schema reference updated`                        | The command set the version segment of the URL to the target version. |
| `schema reference unchanged`                      | The URL held the target version already.                              |
| `schema reference not recognized, left unchanged` | The URL has another form than the one the command updates.            |
| `no schema reference found`                       | The file has no `$schema` property.                                   |

A Buildvana version without a line is one that the command did not find.
[What the command updates](#what-the-command-updates) says where the command looks.

The .NET CLI prints a line about its update of the tool manifest on standard output too, before the command's report.

## Handoff

[Delegation](../01-command-line.md#delegation) does not apply to `bv self-update`.
Instead, the following happens:

- The `bv` that you invoked picks the target version.
- It then loads `buildvana.jsonc`.
  When it cannot load the file, it prints a warning, and goes on.
- It searches the repository for Buildvana versions, and refuses a [downgrade](#downgrades), unless you pass `--force`.
- It updates the tool manifest.
- If necessary, the .NET CLI downloads `bv` at the target version.
- If the invoked `bv` is at the target version, that `bv` does the rest of the work itself.  
  Otherwise, the invoked `bv` _hands off_ the rest of the work to the `bv` at the target version.

The invoked `bv` announces the handoff on standard error.
In the run below, the target version was 2.2.99-preview:

```text
notice: Handing off to bv 2.2.99-preview.
```

The `bv` at the target version then updates the other five places, and prints [the report](#the-report).
It loads `buildvana.jsonc` again, by its own rules, and prints its own warnings about that file.
It also runs the .NET CLI on the tool manifest again, so the line of the .NET CLI appears twice.

> [!NOTE]
> No option stops a handoff, [`--skip-delegation`](../01-command-line.md#global-options) included.

The exit code of the command is the exit code of the `bv` that finishes the work.
