# The command line page of `bv`

This file is specific to this repository. Rewrite it when `.claude` is copied to another repository.

This file is an instruction file, as "Instruction files" in `skills/docs/pages.md` defines it. It holds for one page, `docs/05-bv/01-command-line.md`.

The page says how to invoke `bv`, and what every command has in common. Two of its tables list things that the code declares: the "Commands" table and the "Global options" table. This file is about those two tables.

## Sources

### Which `bv` to run

The help of `bv` is a source of both tables.

`dotnet bv` runs the pinned `bv`, which is the last release of Buildvana. Its help does not show a change of the working tree.

Run the `bv` of the working tree instead, from the home directory:

```shell
dotnet run --project src/Buildvana.Tool -- --skip-delegation --help
```

Keep `--skip-delegation` in the command. Without it, the `bv` of the working tree hands the run to the pinned `bv`, as "Delegation" on the page says.

### The commands

A class under `src/Buildvana.Tool/Subcommands` declares a command with an `ImplementsCommand` attribute. A search of that directory for `[ImplementsCommand(` finds every command.

Each attribute is one row of the "Commands" table. A command group has no attribute, and no row. Each of its subcommands has one.

The attribute gives three cells of the row:

- The first argument of the attribute is a list of names, separated by `|`. The first name of the list goes in the "Command" column.
- The other names of the list go in the "Aliases" column.
- `usesSdk` decides the "SDK version check" column. The cell holds `yes` when `usesSdk` is `true`. It holds `no` when `usesSdk` is `false`, or absent.

The help shows the names too. The command above lists the top-level commands. With `<command> --help` in place of `--help`, it lists the aliases of a command, and the subcommands of a command group.

The help does not show `usesSdk`. The attribute is the one source of the "SDK version check" column.

### The global options

The command above prints a "GLOBAL OPTIONS" section. Each line of that section is one row of the "Global options" table.

## The check

No tool compares the two tables with the code. Compare them yourself, after every change to either table. Compare them also after a change to the code that adds, removes, or renames a command, an alias, or a global option.

- The "Commands" table has one row per `ImplementsCommand` attribute, and no other row. Each row agrees with its attribute in the three cells above.
- The rows of the "Commands" table come in the order that "The order of the commands" below states.
- The "Global options" table has one row per line of the "GLOBAL OPTIONS" section, and no other row.

The check runs `bv` from the working tree. It is therefore not a check that reads files alone.

## Conventions

### The order of the commands

The rows of the "Commands" table come in a fixed order. A new command gets its row at the place that the order gives it, and no other row moves.

- The build pipeline commands come first, in the order in which they run.
- Every other command follows, in alphabetical order of its name. A command group takes its place by the name of the group.
- The subcommands of a command group stay together. They come in the order in which the page of the group documents them.

### The "Page" column

The "Page" column links the page of the commands folder that documents the command. `command-pages.md`, the instruction file of that folder, says which page documents a command.

### The form of an option

A cell of the "Option" column holds the option as the help prints it:

- The short name comes first, when the option has one. The long name follows, after a comma and a space.
- Each name is a code span.
- An option that takes a value shows the name of the value, in angle brackets, inside the code span of the last name.

An example is `` `-v`, `--verbosity <LEVEL>` ``.
