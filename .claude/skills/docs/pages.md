# Pages under `docs/`

This file is the same in every repository that copies `.claude`. A fact specific to one repository lives in a rule file.

This file holds the rules that a page under `docs/` follows in every repository: what a page describes, its name, its parts, its type, and its front matter. "Pages under `docs/`" in `rules/common/documentation.md` says when to read it.

Three other files hold rules for a page:

- "Rules for every file" in `rules/common/documentation.md` holds for a page, as for every documentation file. It defines the two registers that this file names.
- The layout file of the repository adds the rules that depend on what renders the page. "Layout files" in `rules/common/documentation.md` defines it.
- `SKILL.md`, next to this file, says how a page is designed, written, and changed.

A repository may have no `docs/` directory. This file then applies to nothing.

## Pages describe the present

A page under `docs/` describes the code next to it.

It does not say when a feature arrived, and it does not describe behavior that is gone. The words "since", "new in", "previously", and "no longer" do not appear on a page.

The record of the versions is elsewhere. A tag serves the pages of its version, and the changelog lists the changes of each release.

A migration section is the one exception. It describes the old behavior, because its reader comes from that behavior.

No tool checks these rules.

## File names

`lint-docs.cs` checks this rule:

- Every Markdown file and every folder under `docs/` has a kebab-case name, except a file named `README.md`.

No tool checks these rules:

- The name of a file is a noun phrase for the topic: `getting-started.md`, `environment-variables.md`.
- The name does not contain the product name.
- A subfolder holds pages of one kind, and its name says the kind.

Subfolders nest to any depth. `rules/project/documentation-inventory.md` lists them.

## The parts of a page

A page has up to four parts: a title, a summary paragraph, its sections, and a closing paragraph. The layout file says how the title is written, and where each part goes.

### The summary paragraph

The summary paragraph holds one to three sentences, and says what the page covers. A reader who arrives from a link reads it before the sections.

A page in the default register always has a summary paragraph.

An informal document may have none. A chapter sometimes has nothing to say before its first section, and a paragraph written only to fill the place reads as dull.

An alert that applies to the whole page goes right after the summary paragraph. It is too important to blend into the prose. Several such alerts follow one another, each in its own block.

### The sections

Two rules govern the headings below the title:

- Level 3 is the deepest heading. Use level 4 only when the size of a document calls for it. A page that needs level 5 is two pages.
- A page has no "Overview" section, because the summary paragraph does that job. Content that an overview would hold goes in the first section, under a heading that names it.

### The closing paragraph

A page may end with a closing paragraph. It takes leave of the reader, or hands over to what comes next, in one or two short paragraphs. It states no rule.

The closing paragraph sits after the last section, below a horizontal ruler, so that it belongs to no section.

### What a tool checks

`lint-docs.cs` checks three things:

- a page has a title;
- a page in the default register has a summary paragraph;
- a page has no heading below level 4, and no "Overview" section.

No tool checks what the summary paragraph says, or whether a level 4 heading is justified.

## Multi-page documents

A multi-page document is a document of several pages that a reader reads in order. A tutorial and a manual are examples.

Each page of a multi-page document is a chapter. The chapters share one folder.

The layout file says what a chapter holds on top of the parts of a page.

## Page types

A page under `docs/` has one of four types. The type says what the reader wants from the page.

- A **tutorial** takes a reader who is new to the subject to a first working result.
- A **guide** shows a reader who knows the basics how to do a task, with one section per task.
- A **concept** page explains one idea that the tasks of several pages rely on.
- A **reference** lists every item of one kind: diagnostics, environment variables, properties, options.

`skills/docs/SKILL.md` says what a page of each type holds, and what it leaves to a page of another type.

### The two shapes of a reference

A reference has one of two shapes. The size of an item decides which.

- A table, when every item fits one line per column. A list of diagnostic ids with their messages is an example.
- One level 3 heading per item, named by the identifier in backticks, when an item needs paragraphs. A list of environment variables is an example.

### Shared outlines

Some pages of one type sit in one subfolder, and have the same set of headings. The pages about the commands of a tool are an example.

That set of headings is a shared outline. A reader who knows one page of the subfolder then finds the same section in every page of it.

`rules/project/documentation-inventory.md` names the shared outlines of the repository, with the subfolder and the headings of each.

## Front matter

The front matter is the YAML block at the top of a page. It holds the contract of the page.

The contract says who reads the page, and what the reader wants from it. `skills/docs/SKILL.md` says how the contract decides what goes on the page.

### The keys of the contract

- `title`: the title of the page.
- `description`: one sentence that says what the page gives its reader.
- `x-type`: the type of the page, as one of `tutorial`, `guide`, `concept`, and `reference`.
- `x-reader`: the reader of the page, and what the reader already knows.
- `x-questions`: the questions the reader brings to the page, in the reader's words. The value is a list with one question per item, a string, or a block of several lines.
- `x-instructions`: a list of instruction files, which "Instruction files" below defines.

### Which keys a page has

A written page has every key of the contract, except `x-instructions`, which is optional.

A planned page has fewer keys, as "Planned pages" below says.

A page with no type is a page that nobody has written under these rules yet. No key of the contract is required of it.

A key that such a page has still holds, as on a written page. The instruction files that its `x-instructions` names are an example.

Every rule outside "Front matter" applies to a page with no type. "Change a page" in `skills/docs/SKILL.md` says how such a page changes.

`lint-docs.cs` checks that a page with a type has the keys it needs, and that `x-type` names one of the four types.

### Values

Every value is valid YAML, because the generator of a documentation site parses the front matter as YAML.

Put every value that is a sentence in double quotes: `description`, `x-reader`, and each question of `x-questions`. YAML gives a meaning to many characters of plain text, such as a colon, a `#`, and a leading backtick. A value in double quotes keeps them as text.

Inside double quotes, write `\"` for a double quote, and `\\` for a backslash.

A block of several lines is the one exception. YAML reads a block as text, so a block takes no quotes.

### Instruction files

An instruction file holds what one page, or the pages of one folder, need on top of the rule files. A source to read, a check to run, a convention, and an accepted exception are examples.

The instruction files live under `.claude/doc-instructions/`. They sit outside `rules/`, so that no session loads them by default.

`x-instructions` names each instruction file by its path relative to `.claude/doc-instructions/`. `lint-docs.cs` checks that each path names a file.

### Keys from a folder

In a repository with a documentation site, a folder has a `_folder.yml` file, which `doc-layouts/site.md` describes. That file may hold three keys of the contract.

- `x-type` and `x-reader` hold for every page under the folder, at any depth. A page that sets the key keeps its own value. So does a page under a nearer `_folder.yml` that sets the key.
- `x-instructions` adds its files to the instruction files of every page under the folder.

A folder never holds `x-questions`. Each page has its own.

## No stubs

A page exists when it has content.

Do not commit a page that holds a pointer to where the content will be, or a note about the work to do, in place of the content.

A planned page is the one exception. The next section defines it.

No tool checks this rule.

## Planned pages

A planned page is a page that the design of `docs/` holds, and that nobody has written yet.

It records a decision: the page will exist, with this type, for this reader. The session that writes the page starts from that decision.

A planned page holds three things, and nothing else:

- a front matter with `title`, `description`, `x-type`, and `x-reader`, and with `x-instructions` when the page needs it;
- below the title, the one sentence `Coming soon.`;
- HTML comments, which "Comments in a page" in `skills/docs/SKILL.md` governs.

It holds no `x-questions`, because the session that writes the page proposes them.

A planned page comes from the design of its folder, as "Design a folder" in `skills/docs/SKILL.md` says.

`lint-docs.cs` checks that a planned page holds nothing else.

`doc-layouts/site.md` says how a documentation site treats a planned page. It also defines the planned folder.
