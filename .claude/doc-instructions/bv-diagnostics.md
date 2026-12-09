# The diagnostics page of `bv`

This file is specific to this repository. Rewrite it when `.claude` is copied to another repository.

This file is an instruction file, as "Instruction files" in `skills/docs/pages.md` defines it. It holds for one page, `docs/05-bv/04-diagnostics.md`.

The page is a reference with two subjects. It lists every diagnostic that `bv` raises, with one table row per diagnostic, and one section per range of numbers. Its last section lists the exit codes of `bv`.

## Sources

### The diagnostics

Each range of ids has a class named `DiagnosticCodes`, under `src/`. The class declares each id of the range as a string constant.

The code that raises a diagnostic names the constant. Search `src/` for the name of the constant to find that code, with the severity and the message.

A diagnostic of the configuration file is the one case where the message is elsewhere. `BuildvanaJsonConfigProvider` maps each kind of schema error to an id, and `JsonSchemaValidator` writes the message of each kind.

### The exit codes

The `ExitCodes` class, in `Buildvana.Core.Abstractions`, declares each exit code above 1, and says in its XML comments when `bv` returns it.

## The check

A tool compares the ids on the page with the ids in the code. Run it from the home directory:

```shell
dotnet run .claude/tools/lint-docs-ids.cs 'BV\d{4}' docs/05-bv/04-diagnostics.md src
```

The expression does not match an id of Buildvana SDK, such as `BVSDK1000`, because a letter follows `BV` there.

The check reads files alone. It builds nothing of the repository, and runs none of its code.

Run the check after every change to the page. Run it also after a change to the code that adds, removes, or renumbers a diagnostic. The page passes when the tool reports no finding.

The tool reports five things:

- an id that the code holds, and that the page does not list;
- an id that the code holds, and that the page lists as retired, as "Retired rows" below defines;
- an id in any page under `docs/` that the code does not hold, unless the page lists it as retired;
- an id that the page lists twice;
- an id under a heading whose range does not hold the number of the id.

The tool compares the ids, and nothing else of a row. Compare the severity, the message, and the description of a row with the code yourself. The tool does not read the exit codes either.

## Conventions

### The heading of a section

The check reads the range of a section from its heading. The heading of every section that lists diagnostics therefore ends with the range in parentheses, as in `Configuration (1100-1199)`.

### The Message column

A cell of the Message column holds the message as the user reads it, without the id.

A message may carry a value, such as the id of a package. These rules say how a cell shows one:

- A word or a phrase in italics and parentheses stands for the value, and names what the value is, as in `_(version)_`.
- The quotes around a value stay, as in `Unknown property '_(name)_'.`
- A message that `bv` takes whole from a library is one such phrase, as in `_(the reason the JSON parser gives)_`.

"Ranges" on the page tells the reader what the italics and the parentheses stand for. Keep that sentence when the section changes.

### Retired rows

A diagnostic that the code no longer raises keeps its row on the page, as a retired row. No later diagnostic can then take its id, and a search for the id in an old log finds one meaning.

A row is retired when its cell in the Severity column holds `_(retired)_` alone. Its cells in the Message and Description columns are empty.

The check finds a retired row by its Severity cell alone. Compare the other cells with this section yourself.

When the page gets its first retired row, "Ranges" gets two sentences that tell the reader what a retired row is.
