# The command pages of `bv`

This file is specific to this repository. Rewrite it when `.claude` is copied to another repository.

This file is an instruction file, as "Instruction files" in `skills/docs/pages.md` defines it. The `_folder.yml` of `docs/05-bv/05-commands/` names it, so every page under that folder gets it. It applies to the command pages alone.

A command page documents one `bv` command, or one command group with its subcommands. "Command pages" in `rules/project/documentation-inventory.md` holds the shared outline of these pages.

This file is about the two tables of a command page. The "Options" table lists what the code declares, and most of this file is about it. The "Exit codes" table has two conventions, at the end of this file.

## Which page documents a command

Every command has one command page, and a command page may document several commands:

- A command group has one command page, which documents all of its subcommands.
- The build pipeline commands share one command page, `build-pipeline.md`.
- Every other command has a command page of its own.

A command page is a file of the commands folder, as a rule. A command whose documentation takes several pages has a folder there instead, such as `dependencies/`. Its command page is the one page of the type `reference` in that folder. The other pages of the folder are guides and concept pages, and nothing below applies to them.

The "Commands" table of `docs/05-bv/01-command-line.md` links the command page of each command.

A new command may need a new page, and it always needs a row in that table. A session that changes code writes no new page, as "A new page, in a code session" in `workflow.md` says.

## Sources

The help of a command is the source of the "Options" section of its page.

`dotnet bv` runs the pinned `bv`, which is the last release of Buildvana. Its help does not show a change of the working tree.

Run the `bv` of the working tree instead, from the home directory:

```shell
dotnet run --project src/Buildvana.Tool -- --skip-delegation <command> --help
```

Keep `--skip-delegation` in the command. Without it, the `bv` of the working tree hands the run to the pinned `bv`.

For a subcommand, `<command>` is the name of the group and the name of the subcommand, as in `dependencies update`. The help of a group alone shows the options of its default subcommand.

The help prints three sections that matter to the page:

- "OPTIONS" lists the options of the command. They are the rows of the "Options" table.
- "ARGUMENTS" lists the arguments of the command. The page describes them in prose.
- "GLOBAL OPTIONS" lists the global options. They stay out of a command page, because `docs/05-bv/01-command-line.md` lists them.

A help without an "OPTIONS" section belongs to a command with no options of its own. "Command pages" in `rules/project/documentation-inventory.md` gives the sentence that the "Options" section then holds.

## The check

No tool compares a page with the help. Compare them yourself, after every change to the "Options" section of a page. Compare them also after a change to the code that adds, removes, or renames an option.

Run the help of each command that the page documents. On the page of a command group, run it once per subcommand.

- The "Options" table has one row per option of the help, and no other row.
- On the page of a command group, the "Subcommand" cell of a row names every subcommand whose help lists the option, and no other subcommand.

The check runs `bv` from the working tree. It is therefore not a check that reads files alone.

## Conventions

### The "Options" table

A page has one "Options" table. Its columns are "Option" and "Meaning".

The page of a command group has a third column, "Subcommand", before the other two. A cell of that column names each subcommand in a code span, with a comma and a space between two names. An example is `` `update`, `prune` ``.

A page that documents several commands that form no group, such as `build-pipeline.md`, has a third column too, "Command", before the other two. A cell names each command in a code span, as a cell of the "Subcommand" column does.

An option that several subcommands accept, with one meaning, is one row.

The table holds options alone. An argument of the command gets no row.

### The form of an option

A cell of the "Option" column holds the option as the help prints it:

- The short name comes first, when the option has one. The long name follows, after a comma and a space.
- Each name is a code span.
- An option that takes a value shows the name of the value, in angle brackets, inside the code span of the last name.

An example is `` `-c`, `--configuration <NAME>` ``.

The name of an option links the topic section that explains the option, when the page has one. The link goes around the code span, as in `` [`--to <VERSION>`](#--to) ``.

### The "Exit codes" table

The "Code" column is aligned to the right, because an exit code is a number. Its delimiter cell is `---:`, and each code is padded on the left.

A row names "the user" for an action at the keyboard, such as Ctrl-C. It does not say "you", because the reader may write a script that other people run. This is an exception to "What the default register adds" in `rules/common/documentation.md`.
