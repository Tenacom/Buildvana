// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

#:package Buildvana.Runtime

using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Buildvana.Runtime;

// release/post-release hook: promotes buildvana.next.jsonc over the configuration file, then keeps the
// file's $schema URL pointing at the release tag of the version being released. The guard is the one of
// the built-in self-reference rewrites. Both edits go with the version of the local bv, so the hook makes
// them only when the release moves that version.
var hookArgs = PostReleaseHookArgs.Load();
if (!hookArgs.Dogfooding)
{
    return;
}

var configFile = hookArgs.RuntimeInfo.ConfigFile;
if (configFile is null)
{
    return;
}

// Promote the next configuration file before the edit of the $schema URL below. The same commit moves the
// version of the local bv to the version being released, so the file and the bv that reads it arrive
// together. The next file sits beside the one it replaces, and is checked in, so a missing one is a
// broken tree: File.Copy throws, the hook exits non-zero, and the release fails naming the path. Skipping
// instead would revert the configuration file at the release after.
var configDirectory = Path.GetDirectoryName(configFile);
Debug.Assert(configDirectory is not null, "GetDirectoryName returns null only for a root, and a file path is not one.");
var nextConfigFile = Path.Combine(configDirectory, "buildvana.next.jsonc");
File.Copy(nextConfigFile, configFile, overwrite: true);

// Same expression as SelfVersionService.SchemaUrlRegex in src/Buildvana.Tool, which `bv self-update` applies to
// consumer repositories' configuration files; keep the two copies identical.
var text = File.ReadAllText(configFile);
text = Regex.Replace(text, "(Tenacom/Buildvana/)[^/]+(/schemas/)", $"${{1}}{hookArgs.Release.SemVer}$2");
File.WriteAllText(configFile, text);
