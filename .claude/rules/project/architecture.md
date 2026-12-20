# Architecture

This file is specific to this repository. Rewrite it when `.claude` is copied to another repository.

Buildvana is a build system for .NET projects, built on MSBuild and Roslyn. It has two parts. One is an MSBuild SDK that works alongside the SDK a project specifies. The other is `bv`, a .NET CLI global tool that wraps common MSBuild targets and higher-level build operations.

## Project structure

Production projects live under `src/`, test projects under `tests/`. `Buildvana.slnx` is the authoritative list of both.

Project names are self-describing. The tier conventions below say what a project is, what it may depend on, and whether it is packaged. This file therefore keeps no glossary of projects. A test project is named after the area under test, which is not always a production project of the same name. `Buildvana.Core.Diagnostics.Tests` covers the diagnostics types in `Buildvana.Core.Abstractions`.

Every project has one target framework, as "Target platforms" below says, so every project has one build, and one test project per area reaches it. The `netstandard` test projects of "Every build of a package gets tested" in `testing.md` do not exist here, and no member binds differently per build.

### Project tiers

Project names follow a four-tier convention:

- `Buildvana.Core.*`: internal libraries shared between sibling projects in this repo, not packaged. A Core library may depend on other `Buildvana.Core.*` libraries, on `Buildvana.Runtime`, and on ordinary BCL and NuGet dependencies. It must stay host-agnostic, so it holds no host reference, MSBuild included. `Buildvana.Runtime` is allowed because its BCL-only dependency closure keeps the tier host-agnostic. See "Core tier layout" below.
- `Buildvana.Runtime`: packaged library holding the typed model of Buildvana configuration and run-time information, such as hook args and well-known paths. Hooks consume it through an SDK-supplied version pin, and so do `bv` and the SDK tasks. Its serialization is source-generated, in `BuildvanaJsonContext`, so that the same code works in file-based apps, where reflection-based JSON serialization is disabled. Its public surface is additive-only, as "The public surface of `Buildvana.Runtime`" below says. Its dependency closure must stay BCL-only, so it references no unpackaged `Buildvana.Core.*` project, and the baseline-dependency allowance in `dependency-management.md` does not extend to it. The prohibition is one-directional, and `Buildvana.Core.*` projects may reference `Buildvana.Runtime`.
- `Buildvana.Sdk.*`: the MSBuild SDK and its components, such as tasks and source generators. Only `Buildvana.Sdk` is packaged, and it bundles the others.
- `Buildvana.Tool`: the `bv` .NET CLI global tool, packaged as a `dotnet tool`.

### The public surface of `Buildvana.Runtime`

The public surface of `Buildvana.Runtime` is additive-only. Code in other repositories compiles against the package, as a hook does. That code must keep working with every later version of the package.

- A shipped member is never removed, and never changes its meaning.
- A member that must change gets a replacement beside it, and the old member gets `[Obsolete]`.
- A major version of Buildvana is no exception. It signals a break in `bv`, in Buildvana SDK, or in `buildvana.jsonc`, and never in `Buildvana.Runtime`.

The hook types are the one exception, such as `HookArgs` and the args type of each event. They go together with hooks, in a preview of version 3.0. No code that references them is then left.

### `.Abstractions` discipline

A `*.Abstractions` library, called an abstraction library below, contains contracts and implementation-independent helpers. A contract is an interface or an abstract base class. A helper is usually an extension method on a contract, or a free-standing static method where no contract fits.

A helper in an abstraction library is part of the contract for callers, but an implementation does not have to provide it. Example: the method `Log(string message)` is part of the contract. The extension method `Log(CompositeFormat format, params ReadOnlySpan<object?> args)` formats the message and calls the contract's `Log`.

A free-standing helper belongs here when it makes every implementation of a contract behave the same in some respect. Its inputs are plain values rather than the contract. Example: `ActivityLineFormatter.FormatStart(depth, title)` renders an activity's opening line, so that activities look the same whichever `IReporter` implementation reports them.

The root namespace of an abstraction library does not include the `.Abstractions` suffix. Example: the root namespace of `Buildvana.Core.Abstractions` is `Buildvana.Core`.

### Core tier layout

The `Buildvana.Core.*` tier is flat by default. Areas share a project until there is a concrete reason to split them.

- `Buildvana.Core.Abstractions`: the single shared abstractions library for the whole Core tier. It holds contracts, the helpers the `.Abstractions` discipline above prescribes, and trivial null or no-op stubs. A stub is stateless and allocation-free, and serves as a default argument or in tests.
- `Buildvana.Core.X`: the concrete implementation of area `X`. Create it only when the area has a common implementation. An area without one has no `Buildvana.Core.X` project.
- `Buildvana.Core.X.<discriminator>`: an alternative concrete implementation of area `X`. Create it only when a second implementation exists. Do not pre-create it.
- `Buildvana.Core.Testing`: the single shared library for stateful test doubles, such as capture-and-assert fakes and recorders, and for the test harnesses several test projects need, such as a temporary Git repository. Stateful fakes never go into the abstractions library.

#### Promotion triggers

Promote an area `X` to its own `Buildvana.Core.X.Abstractions` library when any of these holds:

1. A second concrete implementation exists, as several `Buildvana.Core.X.<discriminator>` projects.
2. The contract needs a non-BCL type in a public signature. In the shared library, that type would become a dependency of every consumer.
3. The contract evolves at a different pace, or serves a different set of consumers, than the rest of the Core abstractions.

Until one of these holds, the area's contracts live in `Buildvana.Core.Abstractions`. When an area is promoted, its capture fakes, if any, move from `Buildvana.Core.Testing` to `Buildvana.Core.X.Testing`.

#### Hygiene

- When there is a choice, a contract in `Buildvana.Core.Abstractions` uses BCL types in public signatures, such as `Stream`, `string`, and primitives, over package-specific types. This delays promotion and keeps the shared dependency footprint small. Baseline dependencies, listed in `dependency-management.md`, count as BCL for this purpose.
- Null and no-op stubs go in `Buildvana.Core.Abstractions`, as `NullLogger` does in `Microsoft.Extensions.*`.
- Capture and recording test doubles go in `Buildvana.Core.Testing`, never in an abstractions library.

## Candidates for a library

A candidate for a library is a namespace of `Buildvana.Tool` whose code may move to a library one day. "Which members get a comment" in `xml-comments.md` says what follows for its XML comments.

The candidates are:

- `Buildvana.Tool.CommandLine`, whose destination is a `Buildvana.Core` library or Louis.
- `Buildvana.Tool.Infrastructure.Execution`, which goes where `Buildvana.Tool.CommandLine` goes.
- `Buildvana.Tool.Infrastructure.DependencyInjection`, for `LazyResolver` and `AddLazySupport` alone, probably to Louis.

## Target platforms

`Buildvana.Sdk.SourceGenerators` targets `$(SourceGeneratorsTfm)`, which is `netstandard2.0`, as Roslyn requires of an analyzer. `Buildvana.Sdk` does the same, because its package contains the source generators of that project.

Every other project targets `$(StandardTfm)`, a `netX.0` moniker that tracks the latest .NET LTS.

The .NET SDK that `global.json` pins may be newer than `$(StandardTfm)`. A local tool of `dotnet-tools.json` that targets a newer framework, as Meziantou.DocumentationGenerator does, makes `dotnet tool restore` fail on an older SDK. The SDK brings the runtime of its own version alone, so `ci.yml` and `release.yml` install the runtime of `$(StandardTfm)` through `dotnet-version`.

Buildvana supports Windows and Linux, and `ci.yml` runs the tests on `ubuntu-latest` and `windows-latest`. "Tests on more than one platform" in `testing.md` holds for every test.

## Self-hosting

Buildvana builds itself with the last published version of its own packages, from nuget.org when stable, or from a private NuGet feed when preview. A change to the SDK does not affect the current build. It affects the first build after the new version is published and consumed.
