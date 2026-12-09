# Fixtures of the tools

This file is the same in every repository that copies `.claude`, and so is every file under this directory.

A fixture is a small directory tree on which a tool reports known findings. Every finding of a fixture is there on purpose.

Run the fixtures of a tool after you change the tool, from the home directory. Compare the count of findings of each run with the count this file gives. When a count differs, the change added a check, removed one, or broke one. When the change is meant to alter a count, change the fixture or this file in the same commit.

Each run exits non-zero, because it reports findings.

## `lint-docs/site`

The fixture is the root of a repository with a documentation site, so it follows `doc-layouts/site.md`.

It covers the contract keys of a page, a key that a page takes from its `_folder.yml`, an unknown `x-type`, an instruction file that does not exist, a planned page, a planned folder, and HTML comments.

```shell
dotnet run .claude/tools/lint-docs.cs .claude/tools/fixtures/lint-docs/site
```

The run reports 14 findings.

## `lint-docs/no-site`

The fixture is the root of a repository without a documentation site, so it follows `doc-layouts/no-site.md`.

It covers the page template with comments, a planned page, an informal page without a summary paragraph, and a folder of three chapters.

```shell
dotnet run .claude/tools/lint-docs.cs .claude/tools/fixtures/lint-docs/no-site
```

The run reports 3 findings.

## `lint-docs-ids`

The fixture holds a reference page, a second page, and a source directory. The ids have the form `FIX` and four digits.

It covers each code of the tool, and a `DocsIdUnknown` finding in a page other than the reference page.

It also covers what the tool skips: a file under `obj`, a binary file, an id outside a quoted string, an id inside a longer word, and a table row in a fenced block.

It also covers retired ids: a retired id that the code does not hold, the same id in another page, and the marker in a table without a Severity column.

```shell
dotnet run .claude/tools/lint-docs-ids.cs 'FIX\d{4}' .claude/tools/fixtures/lint-docs-ids/docs/reference.md .claude/tools/fixtures/lint-docs-ids/src
```

The run reports 7 findings.
