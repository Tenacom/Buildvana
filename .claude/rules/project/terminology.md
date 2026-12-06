# Terminology

This file is specific to this repository. Rewrite it when `.claude` is copied to another repository.

One name per thing, in every kind of prose: documentation, chat, commit messages, issues, and code comments. `output-styles/simple-tech.md` states the rule. This file holds the names. When a thing has no name here, add one before using it in a second place.

| Thing                                                                                              | Name                | Not                                                |
| -------------------------------------------------------------------------------------------------- | ------------------- | -------------------------------------------------- |
| The project, and the family of packages                                                            | Buildvana           | the Buildvana project                              |
| The MSBuild SDK                                                                                    | Buildvana SDK       | the SDK; `Buildvana.Sdk`, except as the package id |
| The CLI tool                                                                                       | `bv`                | the tool, Buildvana CLI tool, the Buildvana tool   |
| The shared library package                                                                         | `Buildvana.Runtime` | the runtime                                        |
| The directory Buildvana works from                                                                 | home directory      | repository root, solution directory                |
| Where `bv` runs, as `CIPlatform` detects it, listed below the table                                | CI platform         | build platform, cloud build, CI provider           |
| The service that hosts the repository `repository.url` names, such as GitHub                       | Git host            | server, Git server                                 |
| The remote of the clone whose URL names the repository `repository.url` names                      | release remote      | upstream remote, `origin`                          |
| The configuration file, in either spelling                                                         | `buildvana.jsonc`   | `buildvana.json`, the configuration file           |
| A `.buildvana/hooks/<context>/<event>.cs` file                                                     | hook                |                                                    |
| A program the .NET CLI runs from a single `.cs` file, a hook included                              | file-based app      | file-based program, single-file app                |
| A `bv` verb, such as `build`                                                                       | command             | subcommand                                         |
| A verb under a command group, such as `show` under `dependencies`                                  | subcommand          |                                                    |
| A directory under `src/Buildvana.Sdk/Modules/`, such as `Wine`                                     | module              |                                                    |
| A `bv` option accepted before or after the command name, such as `--verbosity`                     | global option       |                                                    |
| The commands `clean`, `restore`, `build`, `test`, and `pack`, which run in that order              | build pipeline      | build commands, pipeline commands                  |
| The arguments after `--` that `bv restore`, `bv build`, `bv test`, or `bv pack` passes to `dotnet` | forwarded arguments | pass-through arguments, extra arguments            |
| A `dotnet-tools.json` file, the .NET local tool manifest                                           | tool manifest       | the manifest, local tool manifest                  |
| Running an invocation through the `bv` version that `dotnet-tools.json` pins                       | delegation          |                                                    |
| The `bv` version that `dotnet-tools.json` pins                                                     | pinned `bv`         | the manifest version, the local `bv`               |
| The check that `global.json` pins Buildvana SDK at the version of the running `bv`                 | SDK version check   | version check, SDK check                           |
| A single version of a dependency, written out literally, that `bv dependencies` manages            | pin                 | managed pin                                        |
| A version that `bv dependencies` does not manage, such as a version range                          | unmanaged version   | unmanaged pin                                      |
| `bv`, `Buildvana.Sdk`, or `Buildvana.Runtime`                                                      | Buildvana package   | family package, family member                      |
| The three Buildvana packages together                                                              | Buildvana family    | Buildvana package family                           |
| A version of a Buildvana package that a file of a repository states                                | Buildvana version   | family pin, Buildvana pin                          |
| The commit `bv release` creates before the build, which the release tag names                      | release commit      | "Prepare release" commit                           |
| The commit `bv release` adds after the build, with the self-reference rewrites and hook changes    | post-release commit | dogfood commit                                     |
| The `<project>.assets.txt` file the `ReleaseAssetList` module writes                               | release asset list  | asset list, assets file                            |
| A `PublicAPI.Shipped.txt` or `PublicAPI.Unshipped.txt` file                                        | public API file     |                                                    |
| An `InternalAPI.Shipped.txt` or `InternalAPI.Unshipped.txt` file                                   | internal API file   |                                                    |
| The public API files and the internal API files together                                           | declared API files  | API files                                          |
| The documentation of the public API of `Buildvana.Runtime`, generated from its XML comments        | API reference       | API documentation, API docs                        |
| The site that holds the API reference and the pages under `docs/`                                  | documentation site  | docs site, website                                 |
| The page of the documentation site that `docs/index.md` holds                                      | home page           | index, landing page                                |
| The part of the documentation site that describes the stable release with the highest version      | stable part         | stable site, release documentation                 |
| The part of the documentation site that describes the highest release, stable or prerelease        | preview part        | preview site, prerelease documentation             |
| A documentation file in the register of `output-styles/informal-tech.md`                           | informal document   | non-technical documentation, article               |

The CI platforms are GitHub Actions, GitLab CI, Gitea Actions, Forgejo Actions, Generic CI, and Local.

A Buildvana version is not a pin, because `bv dependencies` does not manage it. `bv self-update` moves every Buildvana version of a repository at once. Write "version of Buildvana" where that order suits the sentence better.

`buildvana.jsonc` stands for either spelling because the name reminds the reader that comments and trailing commas are accepted. The page about the configuration file says that `buildvana.json` is accepted too.
