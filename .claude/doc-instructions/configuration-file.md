# The configuration file page

This file is specific to this repository. Rewrite it when `.claude` is copied to another repository.

This file is an instruction file, as "Instruction files" in `skills/docs/pages.md` defines it. It holds for one page, `docs/03-configuration-file.md`.

The page describes `buildvana.jsonc`. Its "Settings" section holds a table with one row per setting. This file is about that table, which lists what the code declares.

## Sources

### The schema

The source of the table is `schemas/buildvana.schema.json`, the JSON schema of `buildvana.jsonc`.

A tool generates the schema from the typed model in `Buildvana.Core.Configuration`. The schema in the working tree may therefore be older than the model. Before you read the schema, check it, from the home directory:

```shell
dotnet run tools/generate-config-schema.cs
```

The command writes nothing. It fails when the schema does not match the model. Report a failure, and do not generate the schema yourself.

### Which members are settings

The schema is a tree of members, under `properties`. A member is either a section or a setting.

- A member that has `properties` of its own is a section. The table has no row for a section. Its members are read in turn.
- Every other member is a setting, and one row of the table.

The name of a setting is the path to its member, with a dot between two names, as in `release.checkPublicApi`.

Two cases need care:

- A member may hold `$ref`, as `dotnet.restore.args` does. The reference points at another member of the schema, and that member says whether the first one is a section.
- A member whose member names are data is a setting, and one row. It has `additionalProperties`, and no `properties`. `dotnet.all.env` is an example.

### The fallbacks

Some settings have no fixed default, and take the value of another setting instead. The schema states no `default` for them. `BuildvanaConfigFactory`, in `Buildvana.Core.Configuration`, resolves them when `bv` runs.

"Resolution" on the page names these settings. Keep that list and the "Default" column in agreement.

## The check

No tool compares the table with the schema. Compare them yourself, after every change to the table. Compare them also after a change to the code that adds, removes, renames, or moves a setting, or changes a default.

- The table has one row per setting of the schema, and no other row.
- The rows come in the order of the schema. The page says so to its reader.
- The "Default" cell of each row follows "The Default column" below.

The comparison reads files alone. The command that checks the schema against the model does not: it builds and runs code of the repository. `ci.yml` runs the same command on every pull request.

## Conventions

### The Default column

A cell of the "Default" column holds one of three things:

- The `default` of the setting in the schema, in a code span. A string shows its text, without quotes, as in `Release`. Any other value shows its JSON, as in `true`.
- The name of another setting, in a code span, when the setting falls back to that one.
- The word "none", in every other case.

A setting may add its stated value to a built-in value, as `fileBasedApps` does. Its cell holds "none", because "Resolution" tells the reader that a stated setting replaces its default.

### A setting whose member names are data

Such a setting is one row. The page that the row links explains its members.
