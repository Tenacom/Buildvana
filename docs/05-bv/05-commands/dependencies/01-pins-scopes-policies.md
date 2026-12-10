---
title: Pins, scopes, and policies
description: "Explains what a pin, a scope, and an update policy are, and which choices they leave to you."
x-type: concept
x-questions:
  - "What does `bv dependencies` manage in my repository?"
  - "What is a pin?"
  - "How do I see the pins in my repository?"
  - "Why are some versions listed as unmanaged?"
  - "Why aren't bv and Buildvana.Sdk listed in reports?"
  - "What is a scope, and which scopes are there?"
  - "What is an update policy?"
  - "Which policy does a pin get, and where do I see it?"
  - "Which decisions are left to me?"
---

<!--
Accepted exception: the introduction has three summary paragraphs instead of one.
The introduction needs to be more articulated than usual, as the page brings three new terms, not just one.
-->

The versions of a .NET repository's dependencies are scattered among several files.
There is `Directory.Packages.props` for the packages your projects reference, `global.json` for SDKs, and `dotnet-tools.json` for local tools.
`bv dependencies` helps you manage all of them at once.

`bv` manages dependencies by moving _pins_.  
Every pin belongs to a _scope_ and moves as far as its _update policy_ allows.

Let's see what all the terms above mean, using the [MyProduct sample repository](https://github.com/Tenacom/Buildvana/tree/main/samples/MyProduct) as an example.

## Pins

**A _pin_ is a single version of a dependency, written out literally.**
We're going to break this down in a moment.

`bv dependencies show` (or `bv deps show`, or even just `bv deps`) lists the pins of a repository.
Let's run it in the sample repository:

```text
Buildvana CLI tool v2.2.106-preview


=== .NET SDK (scope "netsdk") ===
    global.json
      = (the .NET SDK) 10.0.404 (major)

=== MSBuild project SDKs (scope "sdks") ===
    global.json
      = Microsoft.Build.Traversal 4.1.0 (minor)

=== .NET local tools (scope "tools") ===
    dotnet-tools.json
      = dotnet-reportgenerator-globaltool 5.2.0 (minor)

=== NuGet packages (scope "packages") ===
    Directory.Packages.props
      = Dapper 2.1.35 (minor)
        FluentValidation 11.9.0 (unmanaged: not a literal)
      = Humanizer.Core 2.14.1 (minor)
      = Microsoft.Extensions.Options 8.0.0 (patch)
        Newtonsoft.Json [13.0.3] (unmanaged: exact version match)
        Polly [7.2.4,8.0.0) (unmanaged: version range)
      = Serilog 3.0.1 (minor)
    src/MyApp/MyApp.csproj
      = Microsoft.Extensions.Logging 10.0.0 (patch)
      = Microsoft.Extensions.Logging 8.0.0 (patch)
        Newtonsoft.Json 13.* (unmanaged: floating version)
      = Serilog 2.12.0 (minor)
      = Spectre.Console 0.48.0 (minor)
    src/MyLibrary/MyLibrary.csproj
        Serilog 3.1.1 (unmanaged: VersionOverride)
    src/MyTool/MyTool.csproj
        CommandLineParser 2.8.0 (unmanaged: unknown origin)
      = Spectre.Console 0.48.0 (minor)

=== Transitive overrides ===
    none in effect
```

Every line that starts with `=` is a pin, with its update policy in parentheses (more on that later).

The report groups pins by containing file, and gives each pin a line of its own:

- Spectre.Console has two pins, in `MyApp.csproj` and in `MyTool.csproj`;
- Humanizer.Core has one, in `Directory.Packages.props`, however many projects reference it;
- Microsoft.Extensions.Logging has two pins in `MyApp.csproj` alone, one per target framework.

### Unmanaged versions

<!--
TODO: say why `bv` leaves alone a version that is not one literal version.
The explanation may go in this section, or in another page about `bv dependencies`.
Once it is written, `self-update.md` links it where it says `left alone`.
The points to make:
- A version range and an exact version match usually have a reason in the code that uses the package.
  For example, the code still has to adapt to a new major version.
  That reason is not `bv`'s to discuss, much less to disrupt.
- An MSBuild property or expression, an item with `Update`, and anything that is not a normal `Include` show that the user maintains the MSBuild files by hand, as code.
  `bv` does not reverse-engineer MSBuild logic to change them.
- The sum: maximum freedom for advanced MSBuild users, and maximum ease of use for everybody else.
  A user manages some dependencies in any way, and leaves the others to `bv`.
-->

An _unmanaged version_ is a version `bv dependencies` will not touch: a non-pin, in other words.
The report lists it without the `=`, and gives the reason in place of the update policy.

A version can be unmanaged for the following reasons:

- A version range (`[7.2.4,8.0.0)`) and a floating version (`13.*`) are unmanaged because they are not single versions.
- A version held in an MSBuild property or expression (`Version="$(FluentValidationVersion)"`) is unmanaged because it is not a literal.
  The report shows the value of the property as computed by MSBuild (`11.9.0`).

A version of unknown origin is unmanaged too: `bv` cannot find the text that sets it, and so has nothing to rewrite.
The usual cause is an item with an `Update` attribute, which sets the version of a package referenced by another item.
In the sample, `MyTool.csproj` references CommandLineParser without a version, and the [`Common.targets`](../../../02-directory-structure.md#commonprops-and-commontargets) next to `Directory.Packages.props` holds `<PackageReference Update="CommandLineParser" Version="2.8.0" />`.
The report lists 2.8.0 under `MyTool.csproj`, the file with the reference, whichever file holds the `Update` item.

Additionally, `bv` will take the following as your decisions and not manage the versions involved:

- a version in brackets (`[13.0.3]`), or "exact version match" as [NuGet defines it](https://learn.microsoft.com/en-us/nuget/concepts/package-versioning#version-ranges), which tells NuGet to accept that version and no other;
- a `VersionOverride`, which makes one project depart from the version in `Directory.Packages.props`.

The version overridden by a `VersionOverride` can still be a pin, as Serilog 3.0.1 is in the sample.

### The Buildvana family

`bv`, `Buildvana.Sdk`, and `Buildvana.Runtime` form the Buildvana family of packages.
They work together and interact frequently, so they are always released together, and a repository uses the same version for all three.

`bv dependencies` does not manage their versions, and its reports do not list them.
The [`bv self-update`](../self-update.md) command moves them all at once.

There is one exception: a `bv` entry in a tool manifest that sits in a subdirectory.
`bv self-update` only reads the tool manifest of the [home directory](../../../02-directory-structure.md#location-of-the-home-directory), so `bv dependencies` treats that entry as a pin like any other.

## Scopes

Each of the first four headings of the report above names a _scope_, which is simply one kind of dependency.
`bv` can manage pins in four scopes:

- `netsdk`: the .NET SDK, stated in the `sdk` section of `global.json`;
- `sdks`: the MSBuild project SDKs, stated in the `msbuild-sdks` section of `global.json`;
- `tools`: the .NET local tools, stated in the tool manifest;
- `packages`: the NuGet packages, stated in `Directory.Packages.props` and in the project files.

In the `packages` scope, `bv` looks for pins in `PackageReference`, `GlobalPackageReference`, and `PackageVersion` items.

The four scopes reach a few more files than these, such as a tool manifest in a subdirectory.
The [command reference](05-command-reference.md) lists them all.

The scope names are worth remembering, because you can use them on the command line and in configuration:

- `bv dependencies update --packages`, for example, will only update pins in the `packages` scope;
- similarly, `bv dependencies update --no-netsdk` will update all dependencies except for the .NET SDK;
- in `buildvana.jsonc`, a setting per scope holds its update policy (we'll come to that in a moment).

### Transitive overrides

The last heading of the report, "Transitive overrides", is not a scope.
It lists the versions that `bv` forces for [transitive dependencies](https://en.wikipedia.org/wiki/Transitive_dependency) when the one NuGet would choose has a known vulnerability.
See [Transitive overrides](04-transitive-overrides.md) for the whole story.

## Update policies

An _update policy_ says **how far an automatic update may move a pin** from the version it has now.
`bv dependencies update` moves every pin as far as its policy allows, and no further.

To see a policy at work, let's ask what an update would do.
`bv dependencies update --check --all` answers that: `--check` means "report and write nothing", `--all` means "list every pin".
Here is the part of its report about the NuGet packages:

```text
=== NuGet packages (scope "packages") ===
    Directory.Packages.props
      > Dapper 2.1.35 (minor) -> 2.1.100 (latest: 2.1.100)
        FluentValidation 11.9.0 (unmanaged: not a literal)
      = Humanizer.Core 2.14.1 (minor) -> up to date (latest: 3.0.10)
      > Microsoft.Extensions.Options 8.0.0 (patch) -> 8.0.2 (latest: 11.0.1)
        Newtonsoft.Json [13.0.3] (unmanaged: exact version match)
        Polly [7.2.4,8.0.0) (unmanaged: version range)
      > Serilog 3.0.1 (minor) -> 3.1.1 (latest: 4.4.2)
    src/MyApp/MyApp.csproj
      > Microsoft.Extensions.Logging 10.0.0 (patch) -> 10.0.16 (latest: 11.0.1)
      > Microsoft.Extensions.Logging 8.0.0 (patch) -> 8.0.1 (latest: 11.0.1)
        Newtonsoft.Json 13.* (unmanaged: floating version)
      = Serilog 2.12.0 (minor) -> up to date (latest: 4.4.2)
      > Spectre.Console 0.48.0 (minor) -> 0.57.2 (latest: 0.57.2, 0.57.3-alpha.0.58)
    src/MyLibrary/MyLibrary.csproj
        Serilog 3.1.1 (unmanaged: VersionOverride)
    src/MyTool/MyTool.csproj
        CommandLineParser 2.8.0 (unmanaged: unknown origin)
      > Spectre.Console 0.48.0 (minor) -> 0.57.2 (latest: 0.57.2, 0.57.3-alpha.0.58)
    7 pins would change.
```

Some things to notice:

- Pins that would move, such as Dapper, are marked by `>` instead of `=`.
- Humanizer.Core would not move to its latest version (3.0.10): its `minor` policy allows no later major version, and it's already at the latest 2.*.
- For the same reason, Serilog in `Directory.Packages.props` would move to the latest 3.* version instead of 4.4.2.
- Microsoft.Extensions.Options would move from 8.0.0 to 8.0.2: its `patch` policy would not even allow 8.1.0.[^1]
- A Spectre.Console prerelease, newer than its latest stable release, is available.
  `bv` reports it, and would still move the pin to 0.57.2: a policy ignores prereleases unless you ask (more on that below).

### Policy names

An update policy is usually named after the highest part of a version that an update may change: `major`, `minor`, `patch`.
One exception is `disable`, which freezes a pin.
A `-` after the name, as in `minor-`, admits prerelease versions, which a policy otherwise ignores.
The [command reference](05-command-reference.md) has the whole list.

A policy always measures from the version the pin has now.
If you edit the Serilog version in `Directory.Packages.props` to 4.0.0, `minor` means the 4.* line from then on.

### Which policy a pin gets

Every pin has an update policy, whether stated explicitly or taken from a default.
Each scope has a default: `major` for `netsdk`, and `minor` for the other three.
That is why most pins of the two reports above say `(minor)`.

The three Microsoft.Extensions pins say `(patch)` instead, because the `buildvana.jsonc` of the sample repository holds this:

```jsonc
"dependencies": {
  "policies": {
    "Microsoft.Extensions.*": "patch"
  }
}
```

A pattern under `dependencies.policies` gives its policy to every pin whose id matches it, and wins over the default of the scope.
So Microsoft.Extensions.Options moves from 8.0.0 to 8.0.2, and leaves 11.0.1 alone.

There are other places to state a policy, down to a single pin, and [Configuration](03-configuration.md) shows each of them.
You never have to work out which one wins, though.
**The report prints the policy in effect next to every pin.**

## What is left to you

`bv` does the legwork: it asks the package sources, compares the versions, and edits the files.
The choices stay with you:

- you can decide which scopes `bv` manages;
- you can explicitly assign policies to whole scopes, groups (globs) of packages, or single packages;
- you can always change a version manually, and `bv` will re-evaluate its policy from there, for example when the sample code is ready for version 3 of Humanizer.Core;
- plus, of course, `bv` will move nothing until you run `bv dependencies update`.

These topics are covered in more detail by [Configuration](03-configuration.md) and [Updating dependencies](02-updates.md).

[^1]: Before you open an issue about this page: that was just an example.
    I know there is no version 8.1.0 of `Microsoft.Extensions.Options`.
