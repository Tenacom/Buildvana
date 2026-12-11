# Terminology

This file is specific to this repository. Rewrite it when `.claude` is copied to another repository.

One name per thing, in every kind of prose: documentation, chat, commit messages, issues, and code comments. `output-styles/simple-tech.md` states the rule. This file holds the names. When a thing has no name here, add one before using it in a second place.

A change of this file starts no sweep. A text written after the change follows it. A text written before the change keeps its words until work touches its file, and takes the names of this file then.

| Thing                                                                                              | Name                | Not                                                                   |
| -------------------------------------------------------------------------------------------------- | ------------------- | --------------------------------------------------------------------- |
| The project, and the CLI tool and MSBuild SDK when acting as one                                   | Buildvana           | the Buildvana project                                                 |
| The MSBuild SDK                                                                                    | Buildvana SDK       | the SDK; the Buildvana SDK; `Buildvana.Sdk`, except as the package id |
| The CLI tool                                                                                       | `bv`                | the tool, Buildvana CLI tool, the Buildvana tool                      |
| The shared library package                                                                         | `Buildvana.Runtime` | the runtime                                                           |
| The directory Buildvana works from                                                                 | home directory      | repository root, solution directory                                   |
| A file that marks its directory as a home directory, such as `buildvana.jsonc`                     | home marker         | home-directory marker                                                 |
| Where `bv` runs, as `CIPlatform` detects it, listed below the table                                | CI platform         | build platform, cloud build, CI provider                              |
| The service that hosts the repository `repository.url` names, such as GitHub                       | Git host            | server, Git server                                                    |
| The remote of the clone whose URL names the repository `repository.url` names                      | release remote      | upstream remote, `origin`                                             |
| A `.buildvana/hooks/<context>/<event>.cs` file                                                     | hook                |                                                                       |
| A program the .NET CLI runs from a single `.cs` file, a hook included                              | file-based app      | file-based program, single-file app                                   |
| A `bv` verb, such as `build`                                                                       | command             | subcommand                                                            |
| A verb under a command group, such as `show` under `dependencies`                                  | subcommand          |                                                                       |
| A directory under `src/Buildvana.Sdk/Modules/`, such as `Wine`                                     | module              |                                                                       |
| A `bv` option accepted before or after the command name, such as `--verbosity`                     | global option       |                                                                       |
| The commands `clean`, `restore`, `build`, `test`, and `pack`, which run in that order              | build pipeline      | build commands, pipeline commands                                     |
| The arguments after `--` that `bv restore`, `bv build`, `bv test`, or `bv pack` passes to `dotnet` | forwarded arguments | pass-through arguments, extra arguments                               |
| A `dotnet-tools.json` file, the .NET local tool manifest                                           | tool manifest       | the manifest, local tool manifest                                     |
| Running an invocation through the local `bv`                                                       | delegation          |                                                                       |
| The `bv` that the tool manifest has an entry for, a .NET local tool                                | local `bv`          | pinned `bv`, the manifest version                                     |
| The transfer of a `bv self-update` run to the target version                                       | handoff             | delegation                                                            |
| The check that `global.json` has Buildvana SDK at the version of the running `bv`                  | SDK version check   | version check, SDK check                                              |
| A single version of a dependency, written out literally, that `bv dependencies` manages            | pin                 | managed pin                                                           |
| A version that `bv dependencies` does not manage, such as a version range                          | unmanaged version   | unmanaged pin                                                         |
| A pin or an unmanaged version, as one file states it                                               | version declaration | dependency version, pin                                               |
| `bv`, `Buildvana.Sdk`, or `Buildvana.Runtime`                                                      | Buildvana package   | family package, family member                                         |
| The three Buildvana packages together                                                              | Buildvana family    | Buildvana package family                                              |
| A version of a Buildvana package that a file of a repository states                                | Buildvana version   | family pin, Buildvana pin                                             |
| The commit `bv release` creates before the build, which the release tag names                      | release commit      | "Prepare release" commit                                              |
| The commit `bv release` adds after the build, with the self-reference rewrites and hook changes    | post-release commit | dogfood commit                                                        |
| The `<project>.assets.txt` file the `ReleaseAssetList` module writes                               | release asset list  | asset list, assets file                                               |
| A `PublicAPI.Shipped.txt` or `PublicAPI.Unshipped.txt` file                                        | public API file     |                                                                       |
| An `InternalAPI.Shipped.txt` or `InternalAPI.Unshipped.txt` file                                   | internal API file   |                                                                       |
| The public API files and the internal API files together                                           | declared API files  | API files                                                             |
| The documentation of the public API of `Buildvana.Runtime`, generated from its XML comments        | API reference       | API documentation, API docs                                           |
| The site that holds the API reference and the pages under `docs/`                                  | documentation site  | docs site, website                                                    |
| The page of the documentation site that `docs/index.md` holds                                      | home page           | index, landing page                                                   |
| The part of the documentation site that describes the stable release with the highest version      | stable part         | stable site, release documentation                                    |
| The part of the documentation site that describes the highest release, stable or prerelease        | preview part        | preview site, prerelease documentation                                |
| A documentation file in the register of `output-styles/informal-tech.md`                           | informal document   | non-technical documentation, article                                  |
| The lines printed by a `bv` command on standard output, about what it found or did                 | report              | summary, output                                                       |

The CI platforms are GitHub Actions, GitLab CI, Gitea Actions, Forgejo Actions, Generic CI, and Local.

A Buildvana version is not a pin, because `bv dependencies` does not manage it. `bv self-update` moves every Buildvana version of a repository at once. Write "version of Buildvana" where that order suits the sentence better.

Do not write the verb "to pin" about a dependency, and do not write "pinned". "Pin" is a noun here. In common use, the verb covers every version that a file fixes, an unmanaged version and a Buildvana version included. A reader who meets "the pinned version" of such a dependency takes it for a pin.

Another verb says what a file does, and the object of the verb decides which one:

- When the object is a package, with or without its version, the file "has" it. Example: "the tool manifest has `bv` 2.1.42-preview".
- When the object is a version alone, the file "states" it. Example: "the version stated in `global.json` for Buildvana SDK".

After a noun, "states" takes the form of the participle, as in the second example. "The version that `global.json` states" brings a second subject, which "Sentences" in `output-styles/simple-tech.md` rules out.

The tool manifest and `global.json` may also "have an entry for" a package. An MSBuild file has an item, and a file-based app has a directive, so "entry" does not fit them.

"Transitive pinning" stays, because it is the name NuGet gives to a feature.

A handoff is not delegation. `bv self-update` never delegates, and `--skip-delegation` does not stop a handoff.
