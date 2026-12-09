# Changelog

This file is the same in every repository that copies `.claude`. A fact specific to one repository lives in another rule file.

This file holds the rules for a bullet of `CHANGELOG.md`. "Rules for every file" in `documentation.md` holds for the changelog too.

`CHANGELOG.md` follows Keep a Changelog.

`bv` owns the skeleton of the file. The skeleton is the "Unreleased changes" section, the release headings, and four subsections under each: "New features", "Changes to existing features", "Bugs fixed in this release", and "Known problems introduced by this release".

The rules below govern the bullets inside the skeleton.

## The reader of a bullet

The reader of a bullet is a person who upgrades to the release. The bullet says what that reader gets or loses.

A bullet does not summarize the PR. It does not say how the change is produced: no hook, no tool, no source file, unless the reader acts on it.

## The form of a bullet

- A bullet names what changed, with an identifier: a command, a property, a file, a diagnostic id.
- A bullet does not say "now", because every bullet describes a change.
- A bullet about a member says what the member does, and leaves out the condition under which the member acts. The condition and the edge cases belong in the documentation of the member. Write "`Trim` removes white space from both ends of a string", not "of a string that is not empty".
- A bullet has no nested list.

## The length of a bullet

A bullet is one sentence, or two.

The first sentence says what changed. A reader who stops there knows the change.

The second sentence is optional. It says what the reader must know to act on the change, such as what the change replaces.

- The second sentence goes on a continuation line, as "Lines" in `documentation.md` says for a list item.
- Do not join the two sentences into one to save a line. One sentence that carries several identifiers and the relations between them costs the reader more than two plain sentences.
- A bullet has no third sentence. A bullet that needs one says too much, and the rest belongs in the page that the bullet links.

## Which types and members get a bullet

A new type gets one bullet, whatever the number of its members.

- The bullet names the type by its fully qualified name, and names its package. A reader then finds the type in the API reference without a link.
- The bullet links the page under `docs/` that describes the type, when one exists. A planned page counts, as `skills/docs/pages.md` defines it.
- A type or member that exists only to support another gets no bullet. Given a new `Nutcracker` type, its contract `INutcracker` and its `NutcrackerWorkingMode` enum get none. The bullet of `Nutcracker` may name them.

A method added to a type that already exists gets a bullet, with two cases where methods share one:

- A method shares its bullet with its asynchronous counterpart. It also shares it with the same method for another type, such as a string and a character span.
- Related methods share one bullet, which describes the group. A bullet per method would bury the change under a dozen lines.

Methods are related when one sentence says what all of them do. Suppose a release adds six methods to a class of string extensions. `IsEmpty`, `IsWhiteSpace`, `IsAlphanumeric`, `IsIsoTimestamp`, and `IsNumeric` all test the content of a string, so they share a bullet. `ConvertEmojisToAscii` does another thing, so it gets its own.

## Links in a bullet

- Link the page under `docs/` that describes the feature inline, on the phrase that names the feature. Do not add a trailing "See X.", because the second sentence of a bullet is for a fact.
- The link names the Markdown file, by relative path, also in a repository with a documentation site. The tag of the release keeps the file, and a later build of the site may drop the page.
- No bullet links the documentation site, the API reference included, for the same reason. A bullet names a type or a member in a code span, without a link.

A released section keeps its links without your help. When `bv release` moves the "Unreleased changes" section into a release, it pins each relative link to the release tag. Do not edit a link in a released section by hand.

## Breaking changes

- A breaking change starts with `**BREAKING CHANGE**:`. It says what stops working for the reader, or what the reader must now do.
- The breaking changes come first in their subsection.
- When a feature changes by design, the migration steps go in a section of the page about the feature, and the bullet links that section.
  A breaking change that fixes a defect has no migration section, because the old behavior was never the design.

## A note for a whole release

A release section may open with a note, when the note applies to the whole release.

The note is one paragraph, one or more alerts, or a paragraph followed by alerts. "Lines" in `documentation.md` applies to it.

## Example

```markdown
- **BREAKING CHANGE**: `Parser.Parse` no longer accepts a leading `+` sign.
- `Parser.TryParse` accepts [a thousands separator](docs/parsing.md#separators).
- `Parser.Parse` reports PRS002 for an empty string.
  PRS001 covered this case before.
```

## What a tool checks

`lint-docs.cs` checks four things in the changelog:

- no bullet under "Unreleased changes" holds a nested list;
- no bullet under "Unreleased changes" links the documentation site;
- the breaking changes of a subsection come before its plain bullets;
- no released section holds a relative link.

The check of "Lines" in `documentation.md` holds for a bullet too. It reports a second sentence that is not on a continuation line.

No tool checks any other rule of this file.
