---
title: Build pipeline
---

`bv clean`, `bv restore`, `bv build`, `bv test`, and `bv pack` are the build pipeline of `bv`.
This page says what each command does, how the arguments after `--` reach `dotnet`, and where the build configuration comes from.

## The pipeline

The five commands are steps of one pipeline, in the order `clean`, `restore`, `build`, `test`, `pack`.
Each command runs the steps before it and then its own.
`bv build` cleans, restores, and builds, and `bv pack` runs all five steps.

Every step but `clean` wraps the `dotnet` command of the same name, run on the solution file of the home directory.
`bv` takes the first `.slnx` file of the home directory, or the first `.sln` file when there is none.
With neither, it fails.

Every `dotnet` command of a step gets these arguments:

- `-nologo`, except `dotnet test`;
- the build configuration, as [The build configuration](#the-build-configuration) says, except `dotnet restore`, which rejects it;
- the arguments of the `dotnet.all` section of `buildvana.jsonc`, then the arguments of the `dotnet.<command>` section, then the [forwarded arguments](#forwarded-arguments);
- `ContinuousIntegrationBuild=false` on the Local [CI platform](../../index.md#ci-platforms), and `ContinuousIntegrationBuild=true` on every other;
- the verbosity of `bv`, as `--verbosity`.

The last two come last, so that no configured or forwarded argument overrides them.
Every `dotnet` command of a step also gets the environment variables of the `dotnet.all` section, and then those of the `dotnet.<command>` section.
A `null` value removes the variable from the environment of the child.

`bv` also evaluates the projects of the solution, to learn the target frameworks of each project, and which projects are test projects.
The evaluation covers the projects that Buildvana SDK reaches, and no other.
Buildvana SDK reaches a project through the [`Directory.Build.props` and `Directory.Build.targets`](../../02-directory-structure.md#directorybuildprops-and-directorybuildtargets) of the home directory.
[`bv build`](#bv-build) and [`bv test`](#bv-test) say what they take from the evaluation.
The hooks get it as the [solution model](../03-hooks.md#the-solution-model).

The evaluation gets the build configuration, and the properties a solution build sets, such as `SolutionDir`.
The other arguments and environment variables above do not reach it.
A setting that moves the output, such as `-p:OutputPath=...` in `dotnet.build.args`, makes the paths of the model wrong.

`bv` sets no `-maxcpucount`, so MSBuild uses its default parallelism unless you forward `-m` or `-maxcpucount`.

The build pipeline commands observe [cancellation](../01-command-line.md#cancellation).
Every command but `clean` runs [the SDK version check](../01-command-line.md#the-sdk-version-check) first.

## `bv clean`

```text
bv clean [AREA...] [OPTIONS]
```

`bv clean` deletes the output of builds and the caches of tools.
It can do what `dotnet clean` does, and more.

`bv clean` divides what it deletes into areas.
You can specify one or more areas to wipe.
`bv clean` wipes each area by deleting its contents:

| Area        | Alias   | What the area holds                                                                                                                                                 |
| ----------- | ------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `build`     |         | `bin\` and `obj\` of every project of the solution                                                                                                                  |
| `artifacts` |         | [`artifacts\`](../../02-directory-structure.md#artifacts) in the home directory, the results of builds                                                              |
| `scratch`   | `temp`  | [`.buildvana-temp\`](../../02-directory-structure.md#buildvana-temp) in the home directory, the scratch directory of `bv`                                           |
| `test`      | `tests` | `TestResults\` in the home directory, where [`bv test`](#bv-test) writes the test results.<br>Note that `TestResults\` directories under projects are not affected. |
| `hooks`     |         | the build cache of every [hook](../03-hooks.md#cleaning-hook-build-caches)                                                                                          |
| `vs`        |         | `.vs\` in the home directory, which Visual Studio writes                                                                                                            |
| `resharper` | `rs`    | `_ReSharper.Caches\` in the home directory, which ReSharper writes                                                                                                  |
| `default`   |         | the areas `build`, `artifacts`, `scratch`, `test`, and `hooks`                                                                                                      |
| `all`       |         | the areas of `default`, and the areas `vs` and `resharper`                                                                                                          |

Without an argument, `bv clean` wipes the area `default`.
It therefore leaves `.vs\` and `_ReSharper.Caches\` in place.
This lets `bv clean` run concurrently with Visual Studio and ReSharper.

`bv clean all` wipes all areas, including Visual Studio's and ReSharper's files that the `default` area leaves alone.

With arguments, `bv clean` only wipes the specified areas:

```shell
bv clean artifacts test
```

An argument is the name or the alias of an area.
Case is not important: `bv clean Artifacts ReSharper VS` wipes the areas `artifacts`, `resharper`, and `vs`.

`bv clean` wipes the areas in the order of the table, whatever the order of the arguments.

An argument that is not an area name or alias is refused with exit code 2.
No wipe occurs in this case, even if some of the arguments are valid:

```text
error: Unknown area 'bogus' for command 'clean'. Accepted areas: build, artifacts, scratch, temp, test, tests, hooks, vs, resharper, rs, default, all.
```

`bv clean` needs the solution file of the home directory, whichever areas it wipes.
In a home directory without one, `bv clean vs` fails with exit code 1, as `bv clean` does.

`bv clean` runs no `dotnet` command, needs no SDK version check, and refuses a `--` separator, because it has nothing to forward to.

The other commands of the build pipeline take no area.
Their clean step wipes the area `default`, and so does the clean step of [`bv release`](release.md#the-steps).

## `bv restore`

```text
bv restore [OPTIONS] [-- <ARGS FORWARDED TO DOTNET>]
```

`bv restore` cleans [the `default` area](#bv-clean), then runs `dotnet restore` on the solution, with `--disable-parallel`.

## `bv build`

```text
bv build [OPTIONS] [-- <ARGS FORWARDED TO DOTNET>]
```

`bv build` cleans [the `default` area](#bv-clean), restores, then runs `dotnet build` on the solution, with `--no-restore`.

`-f` or `--framework` names a target framework, and `bv build` then builds that target framework alone:

```shell
bv build --framework net10.0
```

Repeat the option to name several target frameworks, as in `bv build -f net48 -f net10.0`.
Write each name as the projects state it.
`bv` compares the names as text, without regard to case.
`net10.0` therefore does not select a project that states `net10.0-windows`.

With the option, the restore step still restores the whole solution.
The build step then builds each project for the named target frameworks among the ones it targets.
A project that targets none of them is not built for its own sake.
MSBuild still builds it when a project being built references it, for the target framework that the reference needs.
A `net48` test project may reference a library for `netstandard2.0` and `net10.0`, for example.
`bv build -f net48` then builds the `netstandard2.0` build of the library too.

`bv` takes the target frameworks of a project from the evaluation that [The pipeline](#the-pipeline) describes.
The evaluation leaves out a project not reached by Buildvana SDK, so `bv` does not know the target frameworks of such a project.
With the option, the build step builds such a project for all its target frameworks, and `bv` reports it:

```text
notice: Building Plain.csproj for every target framework: Buildvana SDK does not reach it, so its target frameworks are unknown.
```

A name that no project states is not an error.
`bv` reports the name, and the command still returns 0.

When no project targets any of the named target frameworks, the build step builds the projects not reached by Buildvana SDK, and no other.
When the solution has no such project either, the build step builds nothing, and `bv` reports it.
`bv build -f net7.0` prints these lines in a solution where no project targets `net7.0`, and Buildvana SDK reaches every project:

```text
notice: No project targets net7.0.
notice: No project targets a framework that --framework names, so nothing is built.
```

From the `normal` verbosity, `bv` also names each project that targets none of the named target frameworks.
From the `detailed` verbosity, it names each project and target framework that it builds.

With the option, `dotnet build` runs on a project file that `bv` writes under `.buildvana-temp\`, in place of the solution file.
It gets the arguments that [The pipeline](#the-pipeline) lists, and the properties a solution build sets.

## `bv test`

```text
bv test [OPTIONS] [-- <ARGS FORWARDED TO DOTNET>]
```

`bv test` cleans [the `default` area](#bv-clean), restores, builds, then runs the tests of the solution.

Microsoft.Testing.Platform is the only test runner `bv` supports.
A test project is a project whose `IsTestingPlatformApplication` property evaluates to `true`.
The test frameworks built on Microsoft.Testing.Platform set the property through their SDK, so a project rarely sets it itself.
A project whose name ends in `.Tests` is not a test project for that reason, and `bv` does not read `IsTestProject`, the property of VSTest.
A VSTest project fails at test time.
Buildvana SDK reads the same property, and sets [`BV_IsTestProject`](../../04-sdk/03-internal-use-properties.md#project-type) from it.

`bv test` finds the test projects in the evaluation that [The pipeline](#the-pipeline) describes.
A project that Buildvana SDK does not reach is no test project for `bv test`, whatever the property says.
When it finds no test project, `bv test` prints `notice: No test projects found, skipping tests.` and returns 0.

A test application is a Microsoft.Testing.Platform test project, built for one of its target frameworks.
A test project that targets `net48` and `net10.0` has two test applications.
`bv test` runs every test application of the solution, except the ones that two rules skip.

The first rule skips a test application that the operating system of the machine cannot run:

- A test application for .NET Framework, such as `net48`, runs on Windows alone.
- A test application for the `windows` target platform, such as `net10.0-windows`, runs on Windows alone.
- A test application for the `macos`, `maccatalyst`, `ios`, or `tvos` target platform runs on macOS alone.

Every other test application runs on every operating system.
A test project that targets `net48` and `net10.0` therefore needs no condition on `$(OS)`.
On Linux, `bv test` runs its `net10.0` tests, and skips its `net48` tests.
The rule holds for the tests alone, and the build step still builds every target framework.

The second rule is `-f` or `--framework`, which `bv test` accepts as [`bv build`](#bv-build) does.
With the option, the build step builds the same projects and target frameworks as `bv build` does.
The test step then skips every test application for a target framework not named by the option.

`bv test` reports each test application that the first rule skips:

```text
notice: Skipping the net10.0-ios tests of MyLibrary.AppleTests.csproj: they run on macOS alone.
```

From the `normal` verbosity, it also reports each test application that the second rule skips.
From the `detailed` verbosity, it names each test application that it runs.
With the option, a name that no test project targets is not an error, and `bv test` reports it:

```text
notice: No test project targets net7.0.
```

When the two rules skip every test application, `bv test` does not run `dotnet test`.
It prints `notice: Every test application was skipped, so no tests run.` and returns 0.

Otherwise `bv test` runs `dotnet test` once, on the solution, with `--no-restore` and `--no-build`, and with these arguments:

- `--results-directory TestResults`, so that every report goes to `TestResults\` in the home directory;
- `--output Detailed` at the `detailed` verbosity and above, and `--output Normal` below it;
- the target frameworks to run, in the [`BV_TestTargetFrameworks`](../../04-sdk/03-internal-use-properties.md#bv_testtargetframeworks) property, when a rule skipped a test application.

The [`Testing` module](../../04-sdk/05-modules/testing.md) of Buildvana SDK reads that property in each test project, and keeps the skipped test applications out of the run.
A test project that Buildvana SDK does not reach is therefore outside both rules.
When `dotnet test` runs, it runs every test application of such a project.
With `--framework`, the build step builds such a project for all its target frameworks, as [`bv build`](#bv-build) says.
The tests of the project then run for all its target frameworks, whatever the option names.

Each test project writes its own reports, under its own name, and `bv` merges none of them.
A coverage report is one of those reports, when the test run asks for coverage.
This repository asks for it in the `dotnet.test` section of its `buildvana.jsonc`, with the arguments `--coverage --coverage-output-format cobertura`.
A tool that consumes coverage, such as the Codecov action, then reads several `*.cobertura.xml` files, which the action accepts as a glob.

## `bv pack`

```text
bv pack [OPTIONS] [-- <ARGS FORWARDED TO DOTNET>]
```

`bv pack` cleans [the `default` area](#bv-clean), restores, builds, tests, then runs `dotnet pack` on the solution, with `--no-restore` and `--no-build`.
The packages go to `artifacts\<configuration>\`, such as `artifacts\Release\`.
Buildvana SDK may make the `Pack` target produce other artifacts, such as setup executables, in the same directory.

## Forwarded arguments

Everything after the first `--` is forwarded to `dotnet`, in the order given.
The forwarded arguments reach the `dotnet` command of every step of the run.
`bv pack -- -m:8` passes `-m:8` to `dotnet restore`, `dotnet build`, `dotnet test`, and `dotnet pack` alike.

`bv` neither parses nor validates a forwarded argument, except the options that it reads itself.
`bv` does not pass such an option to `dotnet`.
In every command, `bv` reads `-c` and `--configuration`, as [The build configuration](#the-build-configuration) says.
In `bv build` and `bv test`, it also reads `-f` and `--framework`, so `bv test -- -f net48` equals `bv test -f net48`.
`bv restore` and `bv pack` pass `-f` and `--framework` to `dotnet`, like any other forwarded argument.

The forwarded arguments do not reach the evaluation that [The pipeline](#the-pipeline) describes.
A forwarded argument that moves the output, such as `-p:OutputPath=...`, makes the paths of the [solution model](../03-hooks.md#the-solution-model) wrong.

A malformed or unknown forwarded argument is an error from `dotnet`, or from the test application under `dotnet test`, and not from `bv`.

Before `--`, a build pipeline command accepts the global options and its own [options](#options).
`bv clean` also accepts the names of [areas](#bv-clean).
Any other option, and any other argument, is refused with exit code 2:

```text
error: Unknown option '-m:8' for command 'build'. Forward arguments to dotnet after '--', e.g. 'bv build -- -m:8'.
```

## The build configuration

`bv` needs the build configuration to pass it to `dotnet`, and to find the artifacts.
It takes the first of these that states one:

1. `-c` or `--configuration` among the forwarded arguments, as `bv pack -- -c Debug`;
2. the `dotnet.configuration` setting of `buildvana.jsonc`;
3. `Release`.

`bv` owns `-c` and `--configuration` wherever they appear after `--`.
It reads the value, strips both names from what reaches `dotnet`, and passes the configuration itself, in the form each command accepts.
`dotnet build` and `dotnet pack` take `-p:Configuration=`, `dotnet test` takes `--property:Configuration=`, and `dotnet restore` takes none.
Left in, the option would fail every run at the restore step, because `dotnet restore` rejects `-c`.

Owning the two names has two consequences.
A trailing `-c` or `--configuration` with no value after it is an error from `bv`.
A `-c` meant as the value of another forwarded option is read as the configuration.

`bv release` takes `-c` as an [option of its own](release.md#options), because it needs the value to find the artifacts.

## Options

| Command | Option                                       | Meaning                                                                             |
| ------- | -------------------------------------------- | ----------------------------------------------------------------------------------- |
| `build` | [`-f`, `--framework <FRAMEWORK>`](#bv-build) | Build the named target frameworks alone, one per occurrence of the option.          |
| `test`  | [`-f`, `--framework <FRAMEWORK>`](#bv-test)  | Build and test the named target frameworks alone, one per occurrence of the option. |

`bv clean`, `bv restore`, and `bv pack` have no options of their own.
The [global options](../01-command-line.md#global-options) still apply to every command.
An option of `dotnet` goes after `--`, as [Forwarded arguments](#forwarded-arguments) says.

## Exit codes

The build pipeline commands return the [exit codes every `bv` command returns](../04-diagnostics.md#exit-codes).

Code 1 is a failure of `bv` itself.
Some causes stop a run before any `dotnet` command.
They are no home directory, no solution file, a `buildvana.jsonc` that does not load, and a failed SDK version check.
A file that `bv` cannot read or write is a cause at any step.
Examples are a file of the evaluation that [The pipeline](#the-pipeline) describes, and the project file written under `.buildvana-temp\` for `--framework`.

Code 2 is a refusal of the command line.
Before `--`, `bv` refuses an option that the command does not accept.
It also refuses an argument there, except the name of an [area](#bv-clean) after `bv clean`.
An option of `bv` with a blank value, or with none, is refused too, also after `--`.

Code 3 says that a `dotnet` command failed, and the message reports its exit code.
A build error and a failed test both end there, because `dotnet build` and the test application report them through their exit codes.
The evaluation runs MSBuild through `dotnet` too, so an evaluation that MSBuild cannot complete also ends there.

Code 4 comes from the evaluation too, when MSBuild completes it.
During the evaluation, the [`ProjectEvaluation` module](../../04-sdk/05-modules/project-evaluation.md) of Buildvana SDK writes the facts of each project to a file.
`bv` returns code 4 when it cannot use the content of such a file.
A command returns that code only when it evaluates the projects.
`bv test` and `bv pack` always do, and `bv build` does with `--framework` alone.

Code 130 is a run terminated with Ctrl-C.

## Migration of test projects without Buildvana SDK

Earlier versions of `bv test` asked MSBuild for the `IsTestingPlatformApplication` property of every project of the solution.
The answer did not depend on Buildvana SDK.
One test project that Buildvana SDK did not reach was then enough to make `bv test` run `dotnet test`.

`bv test` now finds the test projects through Buildvana SDK, as [`bv test`](#bv-test) says.
When Buildvana SDK reaches none of the test projects, `bv test` runs no test, and still returns 0:

```text
notice: No test projects found, skipping tests.
```

When Buildvana SDK reaches no project of the solution at all, a warning comes first:

```text
warning: No project of the solution answered the project evaluation, so bv test finds no test projects, and hooks get no evaluated facts. Buildvana SDK may reach none of the projects.
```

To run the tests again, make Buildvana SDK reach each test project.
A project is out of reach when a nearer `Directory.Build.props` or `Directory.Build.targets` hides the file of the home directory.
MSBuild imports the nearest file of each name above a project, and stops there.
Remove the nearer file, or make it import the file of the same name above it:

```xml
<Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />
```

A nearer `Directory.Build.targets` imports `Directory.Build.targets` the same way.

## Migration of the directories that `bv` no longer deletes

Earlier versions of `bv` deleted three more directories of the home directory: `.vs\`, `_ReSharper.Caches\`, and `temp\`.
`bv clean` deleted them, and so did the clean step of `bv restore`, `bv build`, `bv test`, `bv pack`, and `bv release`.

`bv clean` without an argument and the clean step now wipe the area `default`, as [`bv clean`](#bv-clean) says.
That area holds none of the three directories.

The areas `vs` and `resharper` hold `.vs\` and `_ReSharper.Caches\`.
To delete both directories with everything in `default`, run `bv clean` with the area `all`:

```shell
bv clean all
```

No area holds `temp\`, because Buildvana writes nothing there.
`temp` is an alias of the area `scratch`, so `bv clean temp` deletes `.buildvana-temp\`, and leaves `temp\` in place.
When a tool of yours writes to `temp\`, its housekeeping is up to you.
