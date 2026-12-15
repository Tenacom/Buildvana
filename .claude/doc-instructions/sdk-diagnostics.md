# The diagnostics page of Buildvana SDK

This file is specific to this repository. Rewrite it when `.claude` is copied to another repository.

This file is an instruction file, as "Instruction files" in `skills/docs/pages.md` defines it. It holds for one page, `docs/04-sdk/04-diagnostics.md`.

The page is a reference. It lists every diagnostic that Buildvana SDK raises, with one table row per diagnostic, and one section per range of numbers.

## Sources

The source of the page is the code that raises the diagnostics. Three kinds of code raise one, all under `src/`:

- A `.props` or `.targets` file of `Buildvana.Sdk` raises a diagnostic with an `EvaluationError` or `EvaluationWarning` item, or with an `Error` or `Warning` task. The id is the value of `Include` or of `Code`, and the message is the value of `Text`.
- A task of `Buildvana.Sdk.Tasks` raises a diagnostic with a message of its `Strings` class. Most messages start with the id and a colon. `RewriteDocumentationLinks` logs the id apart from the message, and `DocumentationDiagnostic` pairs each id with its message.
- A source generator of `Buildvana.Sdk.SourceGenerators` raises a diagnostic with a `DiagnosticDescriptor`. The id is the first argument of the descriptor, and the message is its message format.

In each of the three, the id opens a quoted string. A search of `src/` for `"BVSDK` therefore finds every place that raises a diagnostic.

## The check

A tool compares the ids on the page with the ids in the code. Run it from the home directory:

```shell
dotnet run .claude/tools/lint-docs-ids.cs 'BVSDK\d{4}' docs/04-sdk/04-diagnostics.md src
```

The check reads files alone. It builds nothing of the repository, and runs none of its code.

Run the check after every change to the page. Run it also after a change to the code that adds, removes, or renumbers a diagnostic. The page passes when the tool reports no finding.

The tool reports five things:

- an id that the code holds, and that the page does not list;
- an id that the code holds, and that the page lists as retired, as "Retired rows" below defines;
- an id in any page under `docs/` that the code does not hold, unless the page lists it as retired;
- an id that the page lists twice;
- an id under a heading whose range does not hold the number of the id.

The tool compares the ids, and nothing else of a row. Compare the severity, the message, and the description of a row with the code yourself.

## Conventions

### The heading of a section

The check reads the range of a section from its heading. The heading of every section that lists diagnostics therefore ends with the range in parentheses, as in `Wine module (2200-2299)`.

### The Message column

A cell of the Message column holds the message as the user reads it, without the id and the colon before it.

A message may carry a value, such as a file name. These rules say how a cell shows one:

- `...` stands for the value. In the code, the value is an MSBuild expression such as `$(Language)`, or a placeholder such as `{0}`.
- The quotes around a value stay, as in `Certificate file '...' not found.`
- Where a full stop follows the value in the code, the cell holds `...` alone, with no fourth dot.
- Where a value is the same in every message of an id, such as the name of a configuration file, the cell holds the value itself.

"Ranges" on the page tells the reader what `...` stands for. Keep that sentence when the section changes.

### Retired rows

A diagnostic that the code no longer raises keeps its row on the page, as a retired row. No later diagnostic can then take its id, and a search for the id in an old log finds one meaning.

A row is retired when its cell in the Severity column holds `_(retired)_` alone. Its cells in the Message and Description columns are empty.

The check finds a retired row by its Severity cell alone. Compare the other cells with this section yourself.

"Ranges" on the page tells the reader what a retired row is. Keep those sentences when the section changes.
