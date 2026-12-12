---
title: ProjectEvaluation
---

This module writes the evaluated facts of a project to a file when `bv` asks for them.
`bv` reads the files of every project of the solution.
It takes the target frameworks and the test projects of the solution from them, and describes the projects to hooks.

## Configuration

The module has no property of its own, and Buildvana SDK imports it into every project.
`bv` passes the [internal-use property](../03-internal-use-properties.md#project-evaluation) `BV_ProjectEvaluationDumpDirectory` on the command line, and the module reads it.
A build does not set the property, and nothing runs `BV_DumpProjectEvaluation`.

## Usage

### `BV_DumpProjectEvaluation` target

The target writes one file per project to the directory that [`BV_ProjectEvaluationDumpDirectory`](../03-internal-use-properties.md#bv_projectevaluationdumpdirectory) names.
`bv` sets the property, runs the target over the projects of the solution, and reads the files back.
No build target depends on `BV_DumpProjectEvaluation`, so a build never runs it.

The file states the facts of the project and of each of its target frameworks.
Each fact comes from the evaluation of the build that uses it:

- `IsPackable`, `PackAsTool`, and `PackageId` come from the evaluation that `dotnet pack` uses.
  For a multi-targeting project, that evaluation is the outer build.
  The file states whether the project is multi-targeting.
- `TargetFrameworkIdentifier`, `TargetPlatformIdentifier`, `TargetPath`, the documentation file, `OutputType`, `IsTestProject`, and `IsTestingPlatformApplication` come from the evaluation for each target framework.
  NuGet imports the build files of a package into that evaluation alone, so a package can set the last three there.

A project is multi-targeting when it sets `TargetFrameworks` and no `TargetFramework`, even when `TargetFrameworks` holds one target framework.

The documentation file is the copy of the XML documentation file next to `TargetPath`.
It is absent when the project generates no documentation file.
`TargetFrameworkIdentifier` and `TargetPlatformIdentifier` are absent when the property is empty.
