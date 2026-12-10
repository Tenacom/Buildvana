# The sample repository of the pages about `bv dependencies`

This file is specific to this repository. Rewrite it when `.claude` is copied to another repository.

This file is an instruction file, as "Instruction files" in `skills/docs/pages.md` defines it. The `_folder.yml` of `docs/05-bv/05-commands/dependencies/` names it, so every page of that folder gets it.

The pages of the folder take their examples from one sample repository, `samples/MyProduct/`. The pages then show the same package ids, and a reader who goes from one page to the next meets the same repository.

This file says what the sample holds, how to run `bv` in it, and how to change it.

## Conventions

- Every report that a page of the folder shows comes from a run in the sample.
- A page shows a block of a report whole, from its heading to its last line. It does not join lines that the report does not print together.
- The `bv` of the working tree prints its version with build metadata, such as `v2.2.106-preview.g8cc705d654`. A page shows the version without it, `v2.2.106-preview`, as a distributed `bv` prints it.
- The prose quotes each reason that a report prints, such as "exact version match". A reader who searches a page for the words of a report then finds their explanation.
- A page says what a project of the sample does differently in one sentence, next to the report that shows the effect. No page describes the sample ahead of its first report. The reader then knows why a line of a report is there, and needs no tour of the sample first.

## What the sample holds

The sample is the repository that `docs/01-getting-started.md` builds, with dependencies added. It has no `VERSION` file, because the Versioning module needs a Git repository in the home directory, and the sample sits inside this one. `buildvana.jsonc` makes its directory a home directory, so `bv` and Buildvana SDK treat it as a repository of its own.

The sample has these projects, under `src/`:

- `MyLibrary` takes its versions from `Directory.Packages.props`, as the project of `docs/01-getting-started.md` does.
- `MyApp` and `MyTool` turn central package management off. Each of them states the versions of its own packages.
  The version of `CommandLineParser` in `MyTool` is the exception, because an `Update` item in `Common.targets` states it.
- `MyApp` targets two frameworks, so that it can state one package at a version per framework.

Each version is there for one case. A row that names no project is about a file in the home directory, such as `Directory.Packages.props`.

| Version                                                     | Case                                                                       |
| ----------------------------------------------------------- | -------------------------------------------------------------------------- |
| .NET SDK 10.0.404                                           | A `netsdk` pin that the default policy, `major`, moves                     |
| `Microsoft.Build.Traversal` 4.1.0                           | A `sdks` pin. No project uses the SDK                                      |
| `dotnet-reportgenerator-globaltool` 5.2.0                   | A `tools` pin                                                              |
| `Serilog` 3.0.1                                             | A pin that moves within its major version, below the latest version        |
| `Humanizer.Core` 2.14.1                                     | A pin that its policy holds, because every later version has another major |
| `Microsoft.Extensions.Options` 8.0.0                        | A pin that gets `patch` from a pattern of `dependencies.policies`          |
| `Polly` `[7.2.4,8.0.0)`                                     | A version range, which `bv` does not manage                                |
| `Newtonsoft.Json` `[13.0.3]`                                | An exact version match, which `bv` does not manage                         |
| `FluentValidation` `$(FluentValidationVersion)`             | A version through an MSBuild property, which `bv` does not manage          |
| `Serilog` 3.1.1, in `MyLibrary`                             | A `VersionOverride`, which `bv` does not manage                            |
| `Newtonsoft.Json` `13.*`, in `MyApp`                        | A floating version, which `bv` does not manage                             |
| `CommandLineParser` 2.8.0, in `Common.targets`              | An `Update` item, which `bv` does not manage. `MyTool` states no version   |
| `Microsoft.Extensions.Logging` 8.0.0 and 10.0.0, in `MyApp` | One package at two versions, one per target framework                      |
| `Spectre.Console` 0.48.0, in `MyApp` and in `MyTool`        | One package that two projects pin                                          |
| `Serilog` 2.12.0, in `MyApp`                                | A package that a project pins, and `Directory.Packages.props` pins too     |
| `Dapper` 2.1.35                                             | A central pin that no project references, for `bv dependencies prune`      |
| `bv` and `Buildvana.Sdk`                                    | The Buildvana versions, which no report shows                              |

One kind of version that `bv` does not manage is missing: text that NuGet reads as neither a version nor a range. A restore rejects such a version, and the sample must restore.

The sample holds no vulnerable transitive package yet. The session that writes the "Transitive overrides" guide adds one.

The versions are old on purpose. Do not update them.

## Run `bv` in the sample

The pages describe the `bv` of the working tree, as `command-pages.md` says. Build it once, from the home directory of this repository:

```shell
dotnet build src/Buildvana.Tool
```

`dotnet msbuild src/Buildvana.Tool -getProperty:TargetPath` prints the path of the assembly that the build wrote.

Then run the assembly with the directory of the sample as the current directory:

```shell
dotnet <path of the assembly> --skip-delegation --skip-sdk-check dependencies show
```

- `--skip-delegation` keeps the run in the `bv` of the working tree, as `command-pages.md` says.
- `--skip-sdk-check` is needed because the sample pins Buildvana SDK at a released version, and the `bv` of the working tree has a later one.
- A session sets the current directory without `cd`, with `env -C <directory> dotnet ...`.

A page does not show these two options, or the path of the assembly. It names the command as a reader types it.

A command that writes nothing runs in `samples/MyProduct/` itself. `show`, and `update` and `prune` with `--check`, are such commands.

A command that writes files runs on a copy of the sample under the scratchpad, as "Sources" in `skills/docs/SKILL.md` says. Make a new copy for each run, so that an earlier run changes nothing of what the command finds.

A report holds the versions that the package sources had on the day of the run. A later run prints other versions, and a page keeps its blocks until a change of the page runs them again.

## Change the sample

When a page needs a case that the sample lacks, add the case to the sample and to the table above, in the commit of the page. Then run the examples of every written page of the folder again, and replace each block that changed.

Two values of the sample depend on this repository and on the machine:

- `Buildvana.Sdk` in `global.json`, `bv` in `dotnet-tools.json`, and the schema URL in `buildvana.jsonc` carry one released version of Buildvana. Nothing moves them at a release. Set them to the version that the `global.json` of this repository pins when a run fails with the older one.
- `sdk.version` in `global.json` names a .NET SDK that the machine must have. It is not the latest, so that a report shows a move. It is at or above the minimum that "Toolchain" in `docs/index.md` states.
