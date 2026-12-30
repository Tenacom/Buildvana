# Layout of a repository without a documentation site

This file is the same in every repository that copies `.claude`. A fact specific to one repository lives in a rule file.

This file is a layout file, as "Layout files" in `rules/common/documentation.md` defines it. It holds the rules for a repository whose home directory holds no `docgen.json`. The Git host renders the pages under `docs/` of such a repository.

The rules of `rules/common/documentation.md` and of `skills/docs/pages.md` hold too, and this file adds to them. Do not read `site.md` with this file, because its rules contradict the ones below.

A page has one of two shapes here. A page that stands alone follows the page template. A chapter of a multi-page document follows the chapter template. Both templates are below, after the indexes.

## Indexes

An index is a `README.md` file under `docs/`. The Git host shows it to a reader who opens the directory, so the index tells that reader what the directory holds.

`lint-docs.cs` checks these rules:

- `docs/` has an index, and so does every folder under it that holds a page, at any depth.
- An index links every page of its directory, and the index of every subfolder that has one.
- An index links only existing pages.
- An index has no table of contents, because it is one.

No tool checks this rule:

- Each link has one line that says what the page or the subfolder covers.

An index has this shape:

- a title;
- one paragraph;
- a list of links, or one level 2 heading per group of links.

## Front matter

A page holds its contract in a front matter, as "Front matter" in `skills/docs/pages.md` says. Both templates start after the front matter.

The Git host shows the front matter as a table above the page. The table changes how the page looks, and nothing else. In exchange, the page itself says who reads it, and no list elsewhere has to.

The title is written twice: as `title` in the front matter, and as the level 1 heading of the page. The two are the same text.

markdownlint MD025 takes `title` in a front matter for the title of the page, and reports the level 1 heading as a second title. A repository without a site therefore sets `front_matter_title` of `single-title` to an empty string in `.markdownlint-cli2.jsonc`.

No `_folder.yml` exists in this layout, so each page states its own `x-type` and `x-reader`.

## Page template

A page that stands alone follows the template below. `rules/project/documentation-inventory.md` lists the pages that follow neither template, when the repository has any.

```markdown
# Title

One to three sentences saying what the page covers. A reader arriving from a link reads them before the table of contents.

---

<!-- markdownlint-disable MD036 -->
**Table of contents**
<!-- markdownlint-enable MD036 -->

- [Level 2 heading](#level-2-heading)
  - [Level 3 heading](#level-3-heading)

---

## Level 2 heading

Text.

### Level 3 heading

Text.
```

The template has four parts above the text of the sections:

- The title is a level 1 heading on the first line.
- The summary paragraph follows the title. An alert that applies to the whole page goes after it, before the first ruler.
- The table of contents lists every heading of level 2 and below, in document order. It does not list the title.
- A horizontal ruler precedes every level 2 heading, with a blank line above the ruler. Without the blank line, `---` turns the line above it into a heading.

An informal document may have no summary paragraph. The table of contents then follows the title.

`lint-docs.cs` checks every part of the template, and checks the table of contents against the headings.

## Chapter template

A chapter is a page of a multi-page document, as "Multi-page documents" in `skills/docs/pages.md` defines it. A reader goes through the chapters in order, so a chapter also says where the reader is, and where to go next.

```markdown
# Title of the chapter

---

| [:point_up: Index](README.md) | [:point_left: Title of the chapter before](01-first-steps.md) | [:point_right: Title of the chapter after](03-next-steps.md) |

---

- [Level 2 heading](#level-2-heading)
  - [Level 3 heading](#level-3-heading)
- [Another level 2 heading](#another-level-2-heading)

---

One to three sentences saying what the chapter covers, and why it comes at this point.

---

## Level 2 heading

Text.

### Level 3 heading

Text.

---

## Another level 2 heading

Text.

---

A closing paragraph.

[^1]: A footnote.
```

### File names

A chapter file is named `NN-slug.md`: two digits, a hyphen, then a kebab-case name. The digits give the order of the chapters, and start at `01`.

### The navigation line

The navigation line links three places: the index of the document, the chapter before, and the chapter after.

- The line is a paragraph, and not a table. It has no delimiter row on purpose, so that markdownlint does not take it for a table.
- The first chapter has no chapter before it. Its second cell is `:point_left: ~~(previous chapter)~~`.
- The last chapter has no chapter after it. Its third cell is `:point_right: ~~(next chapter)~~`.
- A new last chapter changes the chapter before it. The third cell of that chapter becomes a link to the new chapter.

Each cell holds a title, so the three emoji decorate words, as "Emoji and glyphs" in `rules/common/documentation.md` requires.

### The local index

The local index is the table of contents of a chapter. It is a list of two levels, with a link to every heading of level 2 and of level 3.

It has no "Table of contents" line above it, because the rulers set it apart.

### The introductory paragraph

The introductory paragraph is the summary paragraph of a chapter. It sits below the local index, between two rulers.

A chapter may have none, as "The parts of a page" in `skills/docs/pages.md` allows for an informal document. One ruler then separates the local index from the first section.

### Rulers

A horizontal ruler precedes every level 2 heading, the first included. A ruler also precedes the closing paragraph, when the chapter has one.

### Footnotes

The footnotes of a chapter go at the end of the file, after the closing paragraph.

### Numbered headings

A manual that serves as a later reference numbers its headings. A reader can then cite a section as "3.1.2".

- The title of chapter 3 is `# 3. Title`.
- Its sections are `## 3.1 Title`, and under them `### 3.1.1 Title`.
- The local index and the navigation line show the same numbers.

A number changes the anchor of a heading, and the platforms differ on a dot. "Anchors" under "Git hosts" in `rules/common/documentation.md` has the rule of each platform.

A tutorial does not number its headings, because nobody cites a section of it later.

### What a tool checks

`lint-docs.cs` knows a chapter by its file name, which starts with two digits and a hyphen. A page that stands alone therefore has no such name.

`lint-docs.cs` checks these parts of a chapter:

- the title, the navigation line, the local index, and the introductory paragraph, in that order, with a ruler between one part and the next;
- the navigation line, against the titles and the file names of the chapters in the folder;
- the local index, against the headings of level 2 and of level 3;
- the ruler before every level 2 heading.

The tool requires the introductory paragraph in the default register alone.

No tool checks the closing paragraph, the footnotes, the numbers of the headings, or that the digits of the file names start at `01`.

## Planned pages

"Planned pages" in `skills/docs/pages.md` defines the planned page.

In this layout, a planned page holds its front matter, its title as a level 1 heading, and its one sentence. It has no table of contents, because it has no section.

No folder is planned here. A folder has no file of its own in this layout, so nothing can record the plan.

## Anchors

The Git host gives each heading its anchor, as "Anchors" under "Git hosts" in `rules/common/documentation.md` says.

`lint-docs.cs` checks every entry of a table of contents in the form of that platform.
