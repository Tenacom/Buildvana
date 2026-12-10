// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

/// <summary>
/// Builds the content of a project assets file, with the sections read by <c>bv</c>.
/// </summary>
internal sealed class AssetsFile
{
    private const string DefaultTargetFramework = "net10.0";

    private readonly List<(string TargetFramework, string Id, string Version)> _packages = [];
    private readonly List<(string TargetFramework, string Id)> _direct = [];
    private readonly List<string> _frameworks = [];
    private readonly List<string> _logs = [];

    private bool _pinsTransitively;

    /// <summary>
    /// Adds a package resolved by the restore.
    /// </summary>
    /// <param name="id">The package id.</param>
    /// <param name="version">The resolved version.</param>
    /// <param name="direct"><see langword="true"/> to make the package a reference of the project; otherwise,
    /// <see langword="false"/>.</param>
    /// <param name="targetFramework">The target framework of the graph that resolves the package.</param>
    /// <returns>This instance, for chaining.</returns>
    public AssetsFile Resolves(
        string id,
        string version,
        bool direct = false,
        string targetFramework = DefaultTargetFramework)
    {
        Include(targetFramework);
        _packages.Add((targetFramework, id, version));
        if (direct)
        {
            _direct.Add((targetFramework, id));
        }

        return this;
    }

    /// <summary>
    /// Enables central package management and transitive pinning in the restore metadata of the file.
    /// </summary>
    /// <returns>This instance, for chaining.</returns>
    public AssetsFile PinsTransitively()
    {
        _pinsTransitively = true;
        return this;
    }

    /// <summary>
    /// Adds an entry to the log of the restore.
    /// </summary>
    /// <param name="code">The NuGet code, such as <c>NU1903</c>.</param>
    /// <param name="libraryId">The id of the package concerned by the entry, or an empty string for none.</param>
    /// <param name="level">The level, as written in the file, such as <c>Warning</c>.</param>
    /// <param name="targetFramework">The target framework of the graph concerned by the entry.</param>
    /// <returns>This instance, for chaining.</returns>
    public AssetsFile Reports(
        string code,
        string libraryId = "",
        string level = "Warning",
        string targetFramework = DefaultTargetFramework)
    {
        Include(targetFramework);
        var message = $"{code} about {(libraryId.Length == 0 ? "the restore" : libraryId)}";
        _logs.Add($$"""
                        {
                          "code": "{{code}}",
                          "level": "{{level}}",
                          "warningLevel": 1,
                          "message": "{{message}}",
                          "libraryId": "{{libraryId}}",
                          "targetGraphs": [ "{{targetFramework}}" ]
                        }
                    """);

        return this;
    }

    /// <summary>
    /// Builds the content of the file.
    /// </summary>
    /// <returns>The JSON text of the project assets file.</returns>
    public override string ToString()
    {
        var frameworks = _frameworks.Count > 0 ? _frameworks : [DefaultTargetFramework];
        var targets = string.Join(",\n", frameworks.Select(TargetOf));
        var projectFrameworks = string.Join(",\n", frameworks.Select(FrameworkOf));

        // LockFileFormat.Read finds a framework of the project through its alias in the restore metadata.
        // Without the aliases, the whole file fails to parse.
        var restoreFrameworks = string.Join(
            ",\n",
            frameworks.Select(static framework => $$"""        "{{framework}}": { "targetAlias": "{{framework}}" }"""));

        var originalFrameworks = string.Join(", ", frameworks.Select(static framework => $"\"{framework}\""));
        var dependencyGroups = string.Join(", ", frameworks.Select(static framework => $"\"{framework}\": []"));
        var centralPinning = _pinsTransitively ? "true" : "false";
        var logs = string.Join(",\n", _logs);
        return $$"""
                            {
                              "version": 4,
                              "targets": {
                            {{targets}}
                              },
                              "libraries": {},
                              "projectFileDependencyGroups": { {{dependencyGroups}} },
                              "packageFolders": {},
                              "project": {
                                "version": "1.0.0",
                                "restore": {
                                  "projectUniqueName": "Test.csproj",
                                  "projectName": "Test",
                                  "projectPath": "Test.csproj",
                                  "projectStyle": "PackageReference",
                                  "centralPackageVersionsManagementEnabled": {{centralPinning}},
                                  "CentralPackageTransitivePinningEnabled": {{centralPinning}},
                                  "originalTargetFrameworks": [ {{originalFrameworks}} ],
                                  "frameworks": {
                            {{restoreFrameworks}}
                                  }
                                },
                                "frameworks": {
                            {{projectFrameworks}}
                                }
                              },
                              "logs": [
                            {{logs}}
                              ]
                            }
                            """;
    }

    // The frameworks the file states, in the order the fixture met them.
    private void Include(string targetFramework)
    {
        if (!_frameworks.Contains(targetFramework))
        {
            _frameworks.Add(targetFramework);
        }
    }

    // One target graph, holding the packages that framework resolved.
    private string TargetOf(string framework)
    {
        var packages = string.Join(
            ",\n",
            _packages
                .Where(package => package.TargetFramework == framework)
                .Select(static package => $$"""      "{{package.Id}}/{{package.Version}}": { "type": "package" }"""));

        return $$"""
                    "{{framework}}": {
                {{packages}}
                    }
                """;
    }

    // What the project states for one framework: its alias, and the packages it references itself.
    private string FrameworkOf(string framework)
    {
        var dependencies = string.Join(
            ",\n",
            _direct
                .Where(reference => reference.TargetFramework == framework)
                .Select(static reference => $$"""          "{{reference.Id}}": { "target": "Package", "version": "[1.0.0, )" }"""));

        return $$"""
                      "{{framework}}": {
                        "targetAlias": "{{framework}}",
                        "dependencies": {
                {{dependencies}}
                        }
                      }
                """;
    }
}
