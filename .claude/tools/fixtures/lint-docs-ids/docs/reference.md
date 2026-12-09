---
title: Reference
x-note: "FIX1000 in the front matter is an id under docs, and the code holds it."
---

A fixture for `lint-docs-ids.cs`.
The run reports seven findings, all on purpose.

## Core (1000-1099)

| Code      | Message                                            |
| --------- | -------------------------------------------------- |
| FIX1000   | Listed once here.                                  |
| `FIX1001` | Listed in a code span.                             |
| FIX1100   | DocsIdRange: 1100 is outside 1000-1099.            |
| FIX1000   | DocsIdDuplicate: the second listing.               |

## Parser (1100-1199)

### `FIX1150`

Listed by a level 3 heading, inside the range of the level 2 heading above.

### `FIX1199`

DocsIdUnknown: the code does not hold it.

### Notes

```text
| FIX1101 | A row in a fenced block lists nothing, so FIX1101 is DocsIdUnlisted. |
```

## Other

| Code    | Message                                      |
| ------- | -------------------------------------------- |
| FIX2000 | Under a heading without a range: no finding. |
| FIX2001 | _(retired)_                                  |

The last row is DocsIdUnknown, because its table has no Severity column.

## Retired (3000-3099)

| Code    |  Severity   | Message                                          |
| ------- | :---------: | ------------------------------------------------ |
| FIX3000 | _(retired)_ | The code does not hold it: no finding.           |
| FIX3001 | _(retired)_ | The code holds it, so FIX3001 is DocsIdRetired.  |
