---
name: review-docs
description: Review the pages under `docs/` against a pull request in this repository and post the review.
argument-hint: "[pr-number]"
disable-model-invocation: true
allowed-tools: Bash(gh *) Bash(glab *) Bash(curl *) Bash(jq *) Bash(git *) Bash(sleep *) Bash(dotnet run .claude/tools/*)
---

# Documentation review rules

This file is the same in every repository that copies `.claude`.

These rules govern a documentation review of a pull request in this repository.
`.claude/skills/review-pr/procedure.md` holds the rules that a review of every kind
follows. Read it in full first. This file adds what a documentation review reads and
reports.

A documentation review has the kind `Documentation review`. `$ARGUMENTS` holds the PR
number when the user passed one, and `procedure.md` calls it the argument of the skill.

## What a documentation review judges

A page is a Markdown file under `docs/`. A PR can make the pages wrong in three ways: it
changes a page, it changes the behavior that a page describes, or it adds a thing that
needs a page of its own. A documentation review looks for the three.

It does not judge the code. A code review does, under `.claude/skills/review-pr/SKILL.md`,
and it comes first.

In a repository without a `docs/` directory, a documentation review has nothing to judge.
Stop and tell the user.

## What to read

A page follows rules that a session does not load by default. Read these files:

- `.claude/skills/docs/pages.md`, in full. It defines the type of a page, the keys of its
  front matter, and the planned page.
- The layout file of the repository, in full. "Layout files" in
  `rules/common/documentation.md` says which file it is. Do not read the layout file of
  the other kind, because its rules contradict the ones you need.

Then read the PR:

- Read the diff of the files outside `docs/`. Look for what the PR changes for a user: a
  command, an option, an output, an exit code, a setting, or a diagnostic.
- Read a file of code whole only to verify a statement of a page.
- Read each page the PR changes, whole.

## Which pages to judge

Judge every page the PR changes.

Search the files under `docs/` for the name of each thing that the PR changes for a user.
Read each page the search finds, whole, and judge it too.

Read the instruction files of each page you judge. "Instruction files" in `pages.md` says
where they are, and "Keys from a folder" says which ones a folder adds.

An instruction file names the sources of a page, the checks of the page, and the
exceptions that hold for it.

A source may be a command, such as one whose `--help` lists the options a page holds. Do
not run the command. Read the code that produces its output, as "What the gate and CI
already cover" in `procedure.md` says.

A check is a command too. Run a check only when its instruction file says that the check
reads files alone. Such a check builds nothing of the repository, and runs none of its
code. A tool that compares the ids on a page with the ids in the code is an example.

Run the check from the home directory, on the head commit. Each finding of the check is an
error of a page, and "What to report" below says when to report it.

## What to report

"Findings" in `procedure.md` holds the rules for every review. A documentation review
reports the errors of the pages, and each error is a finding that blocks the merge.

### An error in a page

An error is one of two things.

The first is a false statement: the page says what the code at the head commit does not
do. Name the statement, and the code that contradicts it.

The second is a question without an answer. A page with a type lists the questions of its
reader under `x-questions`, and answers each of them. Name the question that the page
leaves without an answer.

A reference has one more kind of error, because a reference is complete. It lists every
item of its subject, with the conditions and the edge cases of each. Name the item, the
condition, or the edge case that a reference leaves out, unless an instruction file
excepts it.

A page of another type covers the common case, and links the reference for the rest. A
missing option or a missing edge case is no error there.

### An error in a page the PR does not change

In a page the PR does not change, report an error only when the PR causes it. A statement
that the change of behavior makes false is an example. So is an item that the PR adds, and
that a reference leaves out.

Such an error is a defect the PR introduces, as "Scope" in `procedure.md` requires of a
finding. An error that the page held before the PR belongs to another PR.

The page is outside the diff, so no comment can sit on it. Anchor the comment at the line
of code that causes the error. Name the page and the statement in the body of the comment.

### A page that is missing

A PR may add a thing that no page has a place for. A new command is an example, where each
command has a page of its own.

Report the missing page as an error. Anchor the comment at the line of code that adds the
thing.

A PR writes no new page, as "A new page, in a code session" in `rules/common/workflow.md`
says. The author therefore answers the finding with a planned page, which `pages.md`
defines.

### What not to report

Report nothing else about a page: not its wording, its order, its length, or its register.

The gate checks the form of a page, with `lint-docs.cs`. A person judges how a page reads.
You read a file whole, in one step, and a reader takes one sentence at a time.

Report nothing about the code, even when you find a defect while you verify a statement.

### A PR that concerns no page

A PR may change no page, and nothing that a user observes. The search then has no name to
look for. Accept the PR, and say in the body of the review that the PR concerns no page.
