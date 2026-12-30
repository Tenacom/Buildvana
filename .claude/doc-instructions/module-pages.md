# The module pages of Buildvana SDK

This file is specific to this repository. Rewrite it when `.claude` is copied to another repository.

This file is an instruction file, as "Instruction files" in `skills/docs/pages.md` defines it. It holds for every page of one folder, `docs/04-sdk/05-modules/`.

A page of the folder is a module page. It documents one module of Buildvana SDK. "Module pages" in `rules/project/documentation-inventory.md` holds the shared outline of these pages.

This file says which pages the folder holds, and how a page names its module.

## Sources

Each directory under `src/Buildvana.Sdk/Modules` is a module. The name of the directory is the name of the module, as in `Wine`.

The files of that directory are the first source of the page of the module.

## One page per module

- Every module has one page in the folder.
- Every page of the folder documents one module.

A new module therefore needs a new page. A session that changes code writes no new page, as "A new page, in a code session" in `workflow.md` says.

## Conventions

### The title of a page

The `title` of a page is the name of its module, letter for letter, as in `title: NuGetPack`.

### The name of a file

The file of a page is named after its module, in lowercase, with a hyphen between two words. The page of `NuGetPack` is `nuget-pack.md`.

## The check

No tool compares the pages with the modules. Compare them yourself, after a change that adds, removes, or renames a page or a module.

A tool prints the title of every page, from the home directory:

```shell
dotnet run .claude/tools/lint-docs.cs --design
```

Compare the titles under `05-modules/` in its output with the names of the directories under `src/Buildvana.Sdk/Modules`. The two lists hold the same names.

The check reads files alone. It builds nothing of the repository, and runs none of its code.
