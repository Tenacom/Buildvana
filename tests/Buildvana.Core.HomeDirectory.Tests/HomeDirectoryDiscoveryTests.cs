// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using Buildvana.Core.HomeDirectory;
using Buildvana.Core.Testing;

internal sealed class HomeDirectoryDiscoveryTests
{
    [Test]
    [Arguments("buildvana.json")]
    [Arguments("buildvana.jsonc")]
    [Arguments(".git")]
    [Arguments(".git/HEAD")]
    public async Task TryDiscover_MarkerInStartDirectory_MarksIt(string marker)
    {
        var root = NewDir();
        try
        {
            WriteFile(root, marker);
            var found = HomeDirectoryDiscovery.TryDiscover(root, out var home);
            await Assert.That(found).IsTrue();
            await Assert.That(home).IsEqualTo(WithTrailingSeparator(root));
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    // Hooks are projects living under .buildvana/, so discovery runs from there on every hook build.
    // Nothing inside that directory is a marker, which is what keeps a hook's home directory the repository's own.
    [Test]
    public async Task TryDiscover_StartingUnderBuildvanaDirectory_FindsHomeDirectory()
    {
        var root = NewDir();
        try
        {
            WriteFile(root, "buildvana.jsonc");
            var start = Path.Combine(root, ".buildvana", "hooks", "release");
            _ = Directory.CreateDirectory(start);
            var found = HomeDirectoryDiscovery.TryDiscover(start, out var home);
            await Assert.That(found).IsTrue();
            await Assert.That(home).IsEqualTo(WithTrailingSeparator(root));
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Test]
    public async Task TryDiscover_BuildvanaDirectory_IsNotMarker()
    {
        var root = NewDir();
        try
        {
            WriteFile(root, ".git/HEAD");
            var child = Path.Combine(root, "child");
            WriteFile(child, ".buildvana/hooks/release/post-release.cs");
            var found = HomeDirectoryDiscovery.TryDiscover(child, out var home);
            await Assert.That(found).IsTrue();
            await Assert.That(home).IsEqualTo(WithTrailingSeparator(root));
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    // A configuration file marks the directory it sits in, and only that one. This is the rule that used to have
    // an exception for .buildvana/, and the exception is what made every hook's own directory a home directory.
    [Test]
    public async Task TryDiscover_ConfigFileInBuildvanaSubdirectory_DoesNotMarkTheParent()
    {
        var root = NewDir();
        try
        {
            WriteFile(root, ".git/HEAD");
            var nested = Path.Combine(root, "nested");
            WriteFile(nested, ".buildvana/buildvana.jsonc");
            var found = HomeDirectoryDiscovery.TryDiscover(nested, out var home);
            await Assert.That(found).IsTrue();
            await Assert.That(home).IsEqualTo(WithTrailingSeparator(root));
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Test]
    public async Task TryDiscover_MultipleMarkers_NearestWins()
    {
        var root = NewDir();
        try
        {
            WriteFile(root, ".git/HEAD");
            var nested = Path.Combine(root, "nested");
            WriteFile(nested, "buildvana.json");
            var start = Path.Combine(nested, "src");
            _ = Directory.CreateDirectory(start);
            var found = HomeDirectoryDiscovery.TryDiscover(start, out var home);
            await Assert.That(found).IsTrue();
            await Assert.That(home).IsEqualTo(WithTrailingSeparator(nested));
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Test]
    [Arguments("buildvana.json", true)]
    [Arguments("buildvana.jsonc", true)]
    [Arguments(".git", true)]
    [Arguments(".git/HEAD", true)]
    [Arguments(".git/config", false)]
    [Arguments("sub/buildvana.jsonc", false)]
    [Arguments(".buildvana/buildvana.jsonc", false)]
    public async Task ContainsMarker_TestsTheDirectoryItself(string file, bool expected)
    {
        var root = NewDir();
        try
        {
            WriteFile(root, file);
            await Assert.That(HomeDirectoryDiscovery.ContainsMarker(root)).IsEqualTo(expected);
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    private static string NewDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "bvtest_" + Guid.NewGuid().ToString("N"));
        _ = Directory.CreateDirectory(dir);
        return dir;
    }

    private static void WriteFile(string root, string relativePath)
    {
        var path = Path.Combine(root, relativePath);
        var directory = Path.GetDirectoryName(path);
        Debug.Assert(directory is not null, "GetDirectoryName returns null only for a root, and a file path is not one.");
        _ = Directory.CreateDirectory(directory);
        File.WriteAllText(path, string.Empty);
    }

    private static string WithTrailingSeparator(string path)
        => path.EndsWith(Path.DirectorySeparatorChar) ? path : path + Path.DirectorySeparatorChar;
}
