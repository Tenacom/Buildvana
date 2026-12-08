# The page of `bv self-update`

This file is specific to this repository. Rewrite it when `.claude` is copied to another repository.

This file is an instruction file, as "Instruction files" in `skills/docs/pages.md` defines it. It holds for one page, `docs/05-bv/05-commands/self-update.md`.

`command-pages.md` holds for the page too. It says where the "Options" table of the page comes from, and how to check it.

The examples of the page come from runs of `bv self-update` in a copy of the sample repository, `samples/MyProduct/`. This file says how to prepare the runs, and which run gives each example.

## Conventions

- The page does not go into fine details. The `dotnet` command lines that `bv` runs are an example.
- A run whose output is redirected breaks a report line at column 80. The page shows such a line unbroken.
- An example shows `C:\work\repo` in place of the directory of its run, which is a directory under the scratchpad. Nothing else of the output changes.
- An example holds the versions that its run printed. A later run prints other versions, and the page keeps its blocks until a change of the page runs them again.
- The handoff notice is the one exception. It shows the target version of the report example, in place of the version that its run printed. The two examples then read as one run.

## Prepare the runs

The runs need three things: the `bv` of the working tree, a package source that has it, and a copy of the sample that states Buildvana versions in every place the command reads.

### The `bv` of the working tree

The page describes the `bv` of the working tree, as `command-pages.md` says. Pack it into a new directory under the scratchpad, from the home directory of this repository:

```shell
dotnet pack src/Buildvana.Tool -c Release -o <feed directory>
```

The pack also builds `bv`. `dotnet msbuild src/Buildvana.Tool -getProperty:TargetPath -p:Configuration=Release` prints the path of the assembly.

The package has the version of the repository, which `dotnet bv version` reports as "Current version". That version is above every released one.

A run without options picks that version as the target version while the sample states a prerelease, and no stable version is at or above it. When a run picks a released version instead, it hands off to the released `bv`, and the output is not the output of the working tree. Pass `--preview` then, which picks the highest version.

### The package source

`bv self-update` updates the tool manifest through the .NET CLI. The .NET CLI downloads `bv` at the target version from a package source, and no package source has the version of the working tree.

The feed directory is that package source. The copy of the sample names it in its `nuget.config`, as the next section says.

NuGet keeps each downloaded version in its global packages folder. Two facts follow:

- A second pack at the same version does not replace the first one there. Before you pack again without a commit in between, remove the `bv/<version>` directory from that folder. `dotnet nuget locals global-packages --list` prints the path of the folder.
- The version stays there after the session. A release may take the same version later, with other content. Ask the maintainer to remove the directory once the page is accepted.

### The copy of the sample

`dependencies-sample.md` describes the sample. The sample states two Buildvana versions, in the tool manifest and in `global.json`, and has a schema reference in `buildvana.jsonc`.

Copy the sample to a directory under the scratchpad, and add what the sample lacks. Each addition is there for one case of the page:

| Addition                                                                                      | Case                                             |
| --------------------------------------------------------------------------------------------- | ------------------------------------------------ |
| In `nuget.config`, the feed directory as a package source, mapped to the pattern `bv`         | The .NET CLI finds `bv` at the target version    |
| In `Directory.Packages.props`, a `PackageVersion` item of `Buildvana.Runtime`                 | A Buildvana version in an MSBuild file           |
| `.buildvana/hooks/deps/post-update.cs`, with a `#:package` directive of `Buildvana.Runtime`   | A Buildvana version in a file-based app          |
| In a project without central package management, `Buildvana.Runtime` at `$(BuildvanaVersion)` | A version listed in the report as `left alone`   |

The `PackageVersion` item and the `#:package` directive state the version that the tool manifest of the sample states.

Do not commit the additions to the sample. `bv dependencies` reports none of them, so the pages about `bv dependencies` have no use for them.

## Run `bv self-update`

Make a new copy of the prepared sample for each run, because a run changes the files it finds. Run the assembly with the copy as the current directory:

```shell
env -C <copy> dotnet <path of the assembly> self-update <options>
```

The command needs neither `--skip-delegation` nor `--skip-sdk-check`. `bv self-update` never delegates, and runs no SDK version check.

Redirect standard output and standard error to two files. The report goes to the first, and the warnings and the handoff notice to the second.

## Which run gives each example

| Example of the page                        | Run                                                                                 |
| ------------------------------------------ | ----------------------------------------------------------------------------------- |
| The report, in "The report"                | No option                                                                           |
| The `#:package` line, in "File-based apps" | The same run: the line of the hook after the update                                 |
| The warnings, in "`buildvana.jsonc`"       | No option, in a copy whose `buildvana.jsonc` holds a setting that no schema defines |
| The error message, in "Downgrades"         | `--to` with a version below the one that the sample states                          |
| The handoff notice, in "Handoff"           | `--to` with the version that the sample states                                      |

The first run hands nothing off, because the invoked `bv` is at the target version. Its standard output starts with a line of the .NET CLI, which the block of the report leaves out.

The last run hands off to a released `bv`. The notice comes from the `bv` of the working tree, and everything after it from the released one.

The page states other cases without an example, such as a tool manifest without a `bv` entry, or two of `--preview`, `--repair`, and `--to` together. Run a case before you change what the page says about it.

## The check

No tool compares the examples with the output of `bv`. After a change to the code that alters a message or the report of `bv self-update`, run the examples again, and replace each block that changed.

Then check the "Options" table, as `command-pages.md` says.
