---
title: Testing
description: "Describes how Buildvana SDK keeps a test application out of a bv test run, when its target framework is not one that bv test selects."
x-type: reference
---

Coming soon.

<!-- TODO: The module reads `BV_TestTargetFrameworks`, which `bv test` passes to `dotnet test` when it skips a test application. In the evaluation for a target framework outside the list, the module sets `IsTestProject` and `IsTestingPlatformApplication` to `false`, and `dotnet test` then leaves the test application out. `src/Buildvana.Sdk/Modules/Testing/Module.targets` holds the rule, and `src/Buildvana.Tool/Build/TestSelection.cs` decides what `bv test` skips. -->
