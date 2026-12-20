# Documentation

This file is the same in every repository that copies `.claude`. A fact specific to one repository lives in another rule file.

This file holds the rules for user documentation: what counts as documentation, the rules that every documentation file follows, and how a file is checked.

Several other files hold rules that this file relies on:

- `file-formats.md` holds the Markdown format rules, such as emphasis markers and indentation.
- `output-styles/simple-tech.md` and `output-styles/informal-tech.md` hold the two registers.
- `terminology.md` holds the name of each thing the repository documents.
- `changelog-bullets.md` holds the rules for a bullet of `CHANGELOG.md`.
- `skills/docs/pages.md` holds the rules for a page under `docs/`, in every repository.
- A layout file holds the rules that depend on what renders the pages under `docs/`. "Layout files" below defines it.
- `skills/docs/SKILL.md` says how a page under `docs/` is designed, written, and changed.
- `rules/project/documentation.md` lists what the rules apply to in the repository, such as its documentation files and the subfolders of `docs/`.
- `git-host.md` says how to identify the platform of a Git host.

## What is documentation

The following files are documentation:

- `README.md` files. The root one is the entry point, read before the rest of the documentation.
- `NuGet-README.md` files of packaged projects, which are entry points too.
- `CHANGELOG.md`.
- Every Markdown file under `docs/`.
- The API reference, in a repository that has one. A tool generates it from the XML comments of the code, so it is no file of the repository. `doc-layouts/site.md` says which rules it follows.

No other Markdown file is documentation, and the rules below do not apply to it. Examples:

- third-party notices;
- analyzer release files;
- the community files `CODE_OF_CONDUCT.md`, `CONTRIBUTING.md`, and `SECURITY.md`, where present;
- the files under `.claude/`.

All user documentation is Markdown, and something renders it for the reader.

The Git host renders every documentation file outside `docs/`, such as a `README.md` file and the changelog.

The files under `docs/` depend on the repository. In a repository with a documentation site, the site renders them. In a repository without one, the Git host renders them too.

## Which rules a file follows

Each kind of file has its own rules. Find the file you write in the table, and follow what its row names.

| The file you write                          | What to follow                                                                                                |
| ------------------------------------------- | ------------------------------------------------------------------------------------------------------------- |
| A page under `docs/`                        | `skills/docs/SKILL.md`, `skills/docs/pages.md`, the layout file of the repository, and "Rules for every file" |
| The root `README.md`                        | "The root README" and "Rules for every file"                                                                  |
| A `NuGet-README.md`, or another `README.md` | "Rules for every file"                                                                                        |
| A bullet of `CHANGELOG.md`                  | `changelog-bullets.md` and "Rules for every file"                                                             |
| An XML comment                              | `xml-comments.md`. No section of this file applies.                                                           |

Two sections serve every row. "Git hosts" says where the platforms render a file differently. "Checks" names the tools to run before a push.

Many sections end with one of two sentences, in this file and in the files the table names. "`lint-docs.cs` checks" names the rules that the tool verifies for you. "No tool checks" names the rules that you verify yourself, before you present a text.

## Pages under `docs/`

Most sessions write no page under `docs/`, and a page has more rules than any other documentation file. The rules for a page are therefore in files outside `rules/`, which no session loads by default. This section names the files, and says when to read them.

A repository may have no `docs/` directory. No rule for a page then applies.

### The rules for every repository

`.claude/skills/docs/pages.md` holds the rules that a page follows in every repository. Examples are the parts of a page, its type, and its front matter.

### Layout files

A repository has a documentation site when its home directory holds `docgen.json`. Without that file, no rule that names the documentation site or the API reference applies.

A page under `docs/` is built differently in the two kinds of repository. With a site, the site builds the navigation, and a page has no table of contents. Without a site, a page has a table of contents, and each folder has an index.

A layout file holds the rules of one kind of repository:

- `.claude/doc-layouts/site.md` is for a repository with a documentation site. It also describes the site and the API reference.
- `.claude/doc-layouts/no-site.md` is for a repository without one.

### When to read the files

Read `pages.md` and the layout file of the repository in full before you write, change, move, or review a page under `docs/`.

Read `site.md` also before you change `docgen.json`, or the workflow that publishes the site.

Do not read the layout file of the other kind, because its rules contradict the ones you need. A session therefore reads one layout file, and not both.

## Rules for every file

The rules of this section hold for every documentation file: a page, a `README.md`, a `NuGet-README.md`, and the changelog.

### Register

A documentation file follows one of two registers.

The default register is the one of `output-styles/simple-tech.md`.

The informal register is the one of `output-styles/informal-tech.md`. A file that follows it is an informal document.

#### Which register a file follows

A file is an informal document in each of these cases:

- Its name is `README.md` or `NuGet-README.md`.
- It is a page of the type `tutorial`, `guide`, or `concept`. `skills/docs/pages.md` defines the types, and says how a page gets its type.

A file that matches neither case follows the default register. A page of the type `reference` is an example, and so is a page without a type.

The file itself therefore says which register it follows, by its name or in its front matter. No list elsewhere does.

#### Before you write an informal document

Claude Code loads `simple-tech.md` alone, as the output style that `settings.json` selects. So read `informal-tech.md` before you write or edit an informal document.

#### What the default register adds

A file in the default register follows `simple-tech.md`, and three more rules. No tool checks these rules:

- Address the reader as "you". Name the product as the actor: "the SDK reads", "the tool writes".
- No first person. No "we", no "let's".
- No rhetorical questions, no jokes, no asides.

`lint-docs.cs` checks the length of a sentence in the default register alone, as "Lines" below says. It knows an informal document by its name and by its type.

### Names

A thing has one name, in both registers. A second name makes the reader look for a second thing.

`terminology.md` lists the names. Look for a thing there before you name it.

A thing may have no name in the list. Then search the documentation files for the thing, because a page may already name it. A name that a page uses is the name of the thing.

Not every name needs an entry in the list. Add an entry when a second name is plausible, and name the second name in the "Not" column. A thing with one obvious name needs no entry.

No tool checks these rules.

### Lines

Write one sentence per line in prose, in both registers.

The rule changes nothing for the reader, because a single newline in a Markdown file is rendered as a space. It helps the review. A diff shows one sentence at a time, and the length of each sentence stays visible in the source.

Three cases need more than the rule:

- In a list item, a second sentence goes on a continuation line, indented to the text of the item.
- A table row is one line, so a table cell may hold several sentences. Where the automatic wrap would break a cell badly, a `<br>` tag breaks it by hand. markdownlint MD033 admits `br` for this reason.
- A line break inside a paragraph is two trailing spaces, as `file-formats.md` says. Use it only where the rendered text needs a break.

In a file of the default register, `lint-docs.cs` checks that a prose line holds one sentence of at most 25 words. It counts a code span as one word, and a link as the words of its text. It skips a fenced block, a table, an HTML comment, and a released section of the changelog.

In an informal document, no tool checks the lines.

### Links

The form of a link depends on its target:

- Link a file in the repository with a relative path. A tag then links to the files of the tag.
- Link an external site with its full URL.
- Link a section with the anchor of its heading. "Git hosts" below says how a heading gets its anchor.

Two kinds of file do not link a repository file with a relative path:

- A `NuGet-README.md` uses a full URL, because nuget.org renders the file outside the repository.
- A page of a documentation site follows the link rules of `doc-layouts/site.md`.

A link to a page of the documentation site is a full URL, in every file that the Git host renders. No tool checks that the page exists.

Never link a page or a section that does not exist. `doc-layouts/site.md` holds the one exception.

Two tools check the links:

- `lint-docs.cs` checks that a relative link names a file, and that an anchor in another file names a heading. It computes the anchor in the form of the platform that `GitHost` in `tools/ProjectFacts.cs` names.
- markdownlint MD051 checks an anchor within the same file, in GitHub's form.

No tool checks that a link has the form its target requires.

#### Numbers that look like references

Do not write `#1` for "number 1", and do not write `!1`.

Both read as a reference to an issue, a pull request, or a merge request. Every platform links them in a conversation, and "References" under "Git hosts" says which platform links them in a file too. A reader takes them for a reference even where the platform does not link them.

No tool checks this rule.

### Code blocks

`lint-docs.cs` checks this rule:

- Every fenced block has a lowercase language tag from this list: `csharp`, `json`, `jsonc`, `markdown`, `powershell`, `shell`, `text`, `xml`, `yaml`.

No tool checks these rules:

- `shell` is for command lines, with no prompt prefix. `text` is for output and directory trees.
- Code starts at column zero. Do not indent an MSBuild snippet to show where it sits in a project file.
- A snippet shows the elements the reader adds, not the file around them. Show a whole file only when the file is the subject.

### Admonitions

An alert is a block that sets a note, or a warning, apart from the prose. The platforms have five types of alert: `> [!NOTE]`, `> [!TIP]`, `> [!IMPORTANT]`, `> [!WARNING]`, and `> [!CAUTION]`.

Every platform renders them, as "Alerts" under "Git hosts" says. No tool checks these rules:

- Use alerts in GitHub's syntax, and with GitHub's meanings.
- Use no alert of another type, such as `> [!INFO]`. Each platform, and each generator of a site, renders an unknown type in its own way.
- Write the type in uppercase, with nothing else on its line. The platforms differ on both.
- Do not write a bold "NOTE:" inside a blockquote.
- An alert holds one paragraph, as a general rule. It may hold more when its content needs them.

### Emoji and glyphs

A word carries the meaning, and an emoji may decorate it.

A list may say "supported" with a heart, and "unsupported" with a thumb down. To a reader without the glyphs, that list says nothing.

"Glyphs never carry meaning alone" in `design-principles.md` states the rule for the console. It holds here. No tool checks it.

### Generated regions

A generated region is a part of a file that a tool maintains. It sits between two HTML comment markers:

```markdown
<!-- REGION-NAME:START -->
...
<!-- REGION-NAME:END -->
```

- The tool rewrites everything between the markers, and its check mode reports drift.
- Nothing edits the region by hand. The prose around it is hand-written.
- `rules/project/documentation.md` names each region, and the tool that owns it.

`lint-docs.cs` checks that every marker has its pair.

## The root README

The root README is the entry point of the repository. A visitor reads it to decide whether to read on.

In every repository, it holds what that decision needs:

- what the product is, in two sentences;
- the packages, with their badges.

What follows depends on where the documentation is:

- In a repository with a documentation site, the root README links the site, and documents nothing itself.
- In a repository with a `docs/` directory and no site, it links the introduction, the getting-started page, and the index of `docs/`. It documents nothing itself.
- In a repository without a `docs/` directory, the root README is the documentation.

No tool checks these rules.

## Git hosts

`git-host.md` says how to identify the platform of a host. `rules/project/repository.md` names the hosts of the repository.

GitHub, GitLab, and Forgejo render a Markdown file the same way, except in three matters: anchors, alerts, and references. Each fact below comes from the documentation or the source of the platform.

### Anchors

An anchor is the name that a platform gives a heading, so that a link can point at the section.

Every platform builds an anchor from the text of the heading, in the same way:

- It lowercases the text.
- It turns each space into a hyphen.
- It leaves the Markdown formatting out. The backticks of a code span go. The text of a link stays, and its target goes.
- It gives the second heading of the same name the suffix `-1`, the third `-2`, and so on.

The platforms differ on punctuation:

- GitHub keeps letters, digits, hyphens, and underscores, and drops every other character. `Louis.Hosting` becomes `louishosting`, and `a - b` becomes `a---b`.
- GitLab renders through comrak, whose anchors follow GitHub's rules. In a snippet, and not in a repository file, an anchor also gets a prefix from the file name.
- Forgejo keeps letters, digits, and underscores. A run of any other characters between two kept characters becomes one hyphen, and such a run at either end is dropped. `Louis.Hosting` becomes `louis-hosting`, and `a - b` becomes `a-b`.

`lint-docs.cs` computes the anchor of the platform that `GitHost` in `tools/ProjectFacts.cs` names.

markdownlint MD051 knows GitHub's form alone. A repository on Forgejo therefore turns `link-fragments` off in `.markdownlint-cli2.jsonc`, and leaves the anchors to `lint-docs.cs`.

### Alerts

Every platform renders the five alerts of "Admonitions" above, in GitHub's syntax.

- GitHub documents the five types in uppercase.
- GitLab renders them from version 17.10, and documents them in lowercase. It takes text after the type on the marker line as the title of the alert, and GitHub does not.
- Forgejo renders them from version 7.0, in any case. It also renders the older `**Note**` form, which no other platform does.

### References

A reference is a token such as `#1` that the platform turns into a link to an issue, a pull request, or a merge request.

A conversation is an issue, a pull request, a comment, or a release body. The platforms differ on where they link a reference:

- GitHub links `#1` in a conversation. It links nothing in a repository file.
- GitLab links `#1` to an issue and `!1` to a merge request, in a conversation and in a repository file alike.
- Forgejo links `#1` and `!1` in a conversation. In a repository file, it links a cross-repository reference such as `owner/repo#1`, and leaves `#1` alone.

## Checks

Two tools check the documentation files in every repository: markdownlint and `lint-docs.cs`. A repository with a documentation site has a third, the generator of the site, which `doc-layouts/site.md` describes.

### markdownlint

markdownlint runs with the configuration in `.markdownlint-cli2.jsonc`, which holds the rules it enforces.

`file-formats.md` says how to suppress one of those rules, and when.

### `lint-docs.cs`

`.claude/tools/lint-docs.cs` checks the rules that a tool can measure. The rules are in this file, in `changelog-bullets.md`, in `skills/docs/pages.md`, and in the layout file. Each section says which of its rules the tool checks.

The tool runs in two ways:

- `dotnet run .claude/tools/lint-docs.cs` runs it alone, from the home directory.
- `dotnet run .claude/tools/inspect.cs --gate` and `dotnet run .claude/tools/inspect.cs --docs` run it as their first phase.

The tool reads these files: the root `README.md`, `CHANGELOG.md`, the `NuGet-README.md` files, and the files under `docs/`. A `README.md` elsewhere gets no check.

A file of that set may not exist, such as `CHANGELOG.md`, or the whole of `docs/`. The tool then skips it, and names it on standard error. A repository without documentation therefore passes.

The tool takes two facts about the repository from `tools/ProjectFacts.cs`:

- `GitHost` names the platform whose anchors the tool computes.
- `Documentation.SiteUrl` holds the URL of the documentation site, or an empty string when there is none.

The tool has one option, `--design`. With it, the tool checks nothing, and prints the design of `docs/` as a tree.

```shell
dotnet run .claude/tools/lint-docs.cs --design
```

The tree shows each folder and each page with its title and its type, the planned ones included. The tool takes them from the front matter of the pages, and from the `_folder.yml` files.

### What no tool checks

A tool measures the form of a text. It does not read what the text says.

The rules under "No tool checks" are about what a text says, and to whom. Go through them yourself before you present a text.
