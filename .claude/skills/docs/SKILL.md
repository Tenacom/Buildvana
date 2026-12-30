---
name: docs
description: >-
  Design, write, or change the documentation under `docs/`. `/docs design <folder>`
  decides the pages of a folder. `/docs write <page>` writes a page together with
  the user. `/docs change <page>` brings a written page up to date after a change
  of behavior. The subagent `docs-writer` follows the third procedure for a session
  that changes code.
argument-hint: "[design <folder> | write <page> | change <page>]"
disable-model-invocation: true
---

# Writing documentation

This file is the same in every repository that copies `.claude`.

These rules govern the pages under `docs/`: which pages exist, what a page says, and how a page changes. `skills/docs/pages.md` holds the format of a page and the keys of its front matter. This file does not repeat them.

`$ARGUMENTS` names a procedure and its target: `design <folder>`, `write <page>`, or `change <page>`. When `$ARGUMENTS` is empty, ask the user which procedure to follow.

## Before every procedure

- This skill needs a Fable model, unless the user names another. The system prompt names the model of the session. When it is another model, stop and tell the user. The model decides the quality of a page more than any rule below.
- Read `rules/common/documentation.md`, `rules/project/documentation-inventory.md`, and `rules/project/terminology.md`, unless the session has loaded them. A subagent may start without them.
- Read `skills/docs/pages.md` and the layout file of the repository, as "Pages under `docs/`" in `rules/common/documentation.md` says. No session loads them by default.
- Read the contract of the page. See "The contract of a page".
- Read every instruction file of the page. See "Instruction files".
- Read the output style of the register that "Register" in `rules/common/documentation.md` gives the type of the page. Apply it to the text of the page alone. The chat keeps the style of the session.

## The contract of a page

A page exists for its reader. Three keys of the front matter state who the reader is, and what the reader wants:

- `x-type` is the type of the page. See "The four types".
- `x-reader` names the reader, and what the reader already knows.
- `x-questions` holds the questions the reader brings to the page, in the reader's words.

"Front matter" in `skills/docs/pages.md` says how each value is written, and when a folder supplies `x-type` and `x-reader`. Each page has its own `x-questions`.

The contract decides what goes on the page:

- A fact goes on a page when it answers one of the questions of the page. A true fact that answers none stays out.
- A page describes what the reader does, and what the reader then sees. It does not describe the code.
- The order of a page is the order of the reader's needs: the most frequent task first. It is not the order of the code, and not the order in which the features arrived.
- A page has one type. Content of another type goes on another page, behind a link.

### What stays out of every page

- The reason for a design decision: why two commands are separate, why a report has its layout, why an option does not exist.
- A step of an algorithm that the reader cannot observe.
- The name of an internal type, target, or property that the reader never sets and never reads.
- A sentence that answers an objection no reader raised.

A reason stays when the reader acts on it. "The command never asks for a password, so configure the credential provider before a CI run" changes what the reader does.

For each sentence, name the question it helps to answer. Delete a sentence that has none.

### The reader reads in order

The reader is a person. A person reads one sentence at a time, from the top, and cannot look ahead. You read a file whole, in one step, so you do not meet the gaps the reader meets. Write for the person, and check as the person reads.

"Sequential readability" and "Pace" in `output-styles/simple-tech.md` hold the rules. They hold for a page of every type, in either register.

Read the two sections before you write, unless `simple-tech.md` is the output style of the session. A subagent may start without it.

A reader who comes to a reference for one item still reads its entry from the first sentence. The rules therefore hold inside each entry of a reference.

The most frequent failure of a page is the context dump. "Pace" defines it, and lists its signs.

### Sources

- The first source is the behavior a user observes. Run the command. Read its `--help`. Read its output. Read the schema of a configuration file.
- Read the code to verify a statement, and to find a case the output does not show. Do not take the structure of a page from the structure of the code.
- A page that already exists is a source of facts, each to be verified. It is not a source of structure or of wording.
- Every example comes from a run. Paste what the command printed. Never invent output.
- Run a command that writes files on a copy under the scratchpad, never in the working tree.
- When an example could not be run, say so when you present the page.

## The four types

### Tutorial

- The reader is new to the subject, and wants a first working result.
- A tutorial follows one path. It offers no alternative and no option the path does not need.
- It starts from a state the page names, and ends with a result the reader can see.
- Each step has an action, the command, and the result on the screen.
- It explains what the current step needs, and nothing else.
- A tutorial of several pages is a multi-page document, as `skills/docs/pages.md` defines it. Each chapter ends in a working state.

### Guide

- The reader knows the basics, and has a task.
- A guide has one section per task. The heading names the task as the reader would: "Update one package".
- A section says when the reader needs the task, in one sentence. Then it gives the command, the output, and what to check next.
- A section covers the common case. An edge case appears only when most readers meet it.
- The full list of options is in the reference, and the guide links it.

### Concept

- The reader needs a model before the tasks make sense.
- A concept page explains one idea that the tasks of several pages rely on, such as the terms every command of a group uses.
- When one task alone needs an idea, explain the idea in the section of that task. It needs no page.
- It says what the thing is, shows one example, and says which decisions the idea leaves to the reader.
- It holds no procedure and no complete list.
- It holds only what the reader observes or decides.

### Reference

- The reader comes for one item, and reads its entry from the top.
- A reference is complete: every option, every exit code, every setting of its subject. Completeness is a goal of this type alone.
- Its entries are uniform: a table, or one heading per item, as "Page types" in `skills/docs/pages.md` says.
- An entry says what the item is, the values it takes, its default, and its effect. The conditions and the edge cases of an item go here.
- A reference holds no narrative and no task. It links the guide that shows the item in use.

## Design a folder

The procedure decides which pages a folder holds. It writes no body text.

1. Read what exists. `dotnet run .claude/tools/lint-docs.cs --design` prints the design of `docs/` as it stands. Then read the pages of the folder, its `_folder.yml`, the folders next to it, and the inventory in `rules/project/documentation-inventory.md`.
2. Ask the user who reads the folder, and to do what, unless the request says so.
3. List in chat the questions the readers bring, in their words. Take them from the tasks a user has, and from the surface of the product: its commands, its settings, its diagnostics.
4. Group the questions into pages, one type per page.
5. Present the design in chat, as a tree. For each file, give the name, the title, the type, the reader, and the description. For each page that exists, say whether it stays, which pages replace it, or that it goes.
6. Wait for the user's agreement.
7. Create each new page as a planned page, as "Planned pages" in `skills/docs/pages.md` says. Create the `_folder.yml` of each new folder.
8. Stop.

- A page that exists stays where it is until the pages that replace it are written.
- A page that the design rewrites under its own name gets its contract when it is rewritten. Until then, record the contract in a `TODO` comment at the top of the page, because a page with `x-type` counts as written under these rules.
- The names and the number prefixes follow "File names" in `skills/docs/pages.md`, and the layout file.

## Write a page

The procedure writes a planned page, or rewrites a page that exists. It runs in a session with the user, and the user reads every draft.

1. Read the contract. It needs `title`, `description`, `x-type`, and `x-reader`. When a key is missing, ask the user. Do not infer the reader from the content.
2. Read the comments of the page. See "Comments in a page". A `TODO` comment holds what the user wants from this session.
3. Gather the facts from the sources. Read the pages next to this one, to link them and to repeat nothing they say.
4. Propose in chat the `x-questions` and the outline: one line per section, with the question it answers. Wait for the user's agreement.
5. Write the whole page to its file, in one pass.
6. Run the checks. See "Checks".
7. Present the page with a link to the file. List the facts you left out on purpose, and the examples you could not run. The user then sees what is missing, and can object.
8. Refine the page with the user until the user accepts it. A draft is whole at every round: rewrite a section the comments change, and do not append to it.
9. Run the acceptance test. See "Acceptance test".
10. Commit as `workflow.md` says.

Writing a page is a discussion between two authors. The user may edit the file between two rounds.

- Read the file again, in full, at the start of every round.
- An edit of the user is a proposal, as a draft of yours is. Verify each fact it states against the sources.
- Correct its grammar and its spelling, and say that you did.
- When an edit breaks a rule of this file or of the register, say so, and propose a wording. Do not revert the edit.
- When you do not see the purpose of an edit, ask.
- Propose every improvement you see, in the user's text as in yours.

When the user accepts an exception, or settles a convention of the document, record it. A rule for one page or one section goes in a comment of the page. A rule for several pages goes in an instruction file. Propose the line, and add it on the user's agreement.

## Change a page

The procedure brings a written page up to date after a change of behavior. Its input is a brief: what changed for the user, in commands, options, output, exit codes, settings, and diagnostics. A request from the user is a brief too.

1. Read the brief. When it describes the code and not what a user observes, find out what a user observes, from the sources.
2. Find the pages the change affects. Search `docs/` for the names of the commands, the options, and the settings the brief names.
3. For each page, read the whole page, its contract, and its instruction files.
4. Decide where each fact of the brief belongs:
   - A reference takes every fact about an item of its subject.
   - A tutorial, a guide, or a concept page takes a fact only when the fact changes a step, an output, or an answer to one of its questions.
   - A fact may belong on several pages, or on none.
5. Rewrite each section a fact belongs to, so that it reads as written in one pass. Do not append a sentence to a paragraph. Delete what the change made false, with every sentence that depended on it.
6. Run the checks.
7. Report, as "The report" below says.

- A page without `x-type` is not written under these rules. Make the smallest change that keeps it true, and say in the report that the page is not migrated. A key that its front matter has still holds, as "Which keys a page has" in `skills/docs/pages.md` says.
- A planned page has no body to change. Leave it, and name it in the report.
- Act on a `TODO` comment that sits in a section you rewrite, when the brief gives you the facts it needs. Then remove the comment. Leave every other `TODO` comment in place, and name it in the report.
- Do not write a new page in this procedure. When the change calls for one, say so in the report.
- When a section no longer fits its type or its size after the change, say so in the report, and propose the split. Do not restructure a page on your own.

### The report

The report goes to the user, or to the session that started the subagent. For each page the search found, it states:

- whether the page changed, and which sections were rewritten;
- each fact of the brief the page did not take, with the reason;
- each statement you could not verify, and each example you could not run.

## Instruction files

A page may have rules of its own: a source to read, a check to run, a convention, an exception the user accepted.

- `x-instructions`, in the front matter of a page or in a `_folder.yml`, lists the instruction files. Each entry is a path relative to `.claude/doc-instructions/`.
- A page follows its own instruction files, and the ones of every folder above it.
- Where an instruction file differs from this file, the instruction file wins.
- When an instruction names a command, run it, and compare its output with the page.
- An accepted exception holds for the place it names. It does not widen a limit.

An instruction file holds:

- the sources of the page, such as a command whose `--help` lists every option the page must hold;
- the checks of the page;
- the conventions of the document: its terms, its running example;
- the exceptions the user accepted, one by one.

## Comments in a page

An HTML comment in a page is addressed to whoever writes the page. The site does not publish it. The Markdown file is still in the repository, for everyone who can read the repository. Write nothing private in one.

- A comment is an instruction for the place it sits in. Before the first heading, it holds for the whole page. Under a heading, it holds for that section.
- An instruction comment stays in the page. It wins over this file and over the instruction files, as the narrowest rule.
- A comment that starts with `TODO:` is a note from the user about work to do: `<!-- TODO: add the case of a private feed -->`. Do what it asks, then remove it.
- A planned page may hold `TODO` comments, before or after its one sentence. They are the user's notes for the session that writes the page.
- A markdownlint directive and a marker of a generated region are not instructions. Leave them as they are.

## Checks

Run these before you present a page, and before you report a change.

- Every question of `x-questions` has its answer on the page. Name the section for each.
- Every sentence helps to answer a question. Nothing of "What stays out of every page" is on the page.
- Run the stop test and the pace test of `output-styles/simple-tech.md` on the page, one sentence at a time, from the top. None of the signs of a context dump is on the page.
- Every example comes from a run.
- No `TODO` comment you acted on is left, and every instruction comment is followed.
- The page has the shape of its type.
- Read the output style of the register again, and check the text against it.
- Run every check of the instruction files.
- Run `dotnet run .claude/tools/lint-docs.cs`, and fix what it reports.

## Acceptance test

The test measures whether a reader can use the page. Run it at the end of "Write a page". Run it in "Change a page" when a rewritten section belongs to a tutorial, a guide, or a concept page.

Do a session break before each run. A run and its challenge add long reports to a context that already holds the rounds on the page. Update the handoff, suggest a new session to the user, and end the turn. The new session starts the run.

A subagent has no session to break, so it starts the run at once.

1. Start a fresh `docs-reader` subagent, defined in `.claude/agents/docs-reader.md`. It starts without `CLAUDE.md` and the rule files, because a reader has never seen them.
2. Give it the path of the page, the `x-reader` of the page, and the questions of `x-questions`. The page may take `x-reader` from a `_folder.yml`, which the subagent does not read. For a tutorial or a guide, phrase each question as a task: "Which command do you run to update one package, and what does it print?"
3. Tell it to answer each question from the page, and from the pages under `docs/` that the page links. It quotes the lines it used. It answers "the page does not say" when that is the case. It reads no other file.
4. Tell it to go through the page again, one sentence at a time, from the top. It lists every term and every fact that a sentence uses before the page has introduced it. It leaves out a term that `x-reader` says the reader knows.
5. Tell it to say, for each term that it lists in step 4, where its own knowledge of the term comes from: the page, a linked page, `x-reader`, or another source that it names.
6. Put no fact about the subject in the prompt, and no expected answer.
7. Compare each answer with what you know to be true.

The subagent differs from a reader in two ways.

It has the whole page at once, as you do, and a reader has not. Step 4 makes up for a part of that difference.

It may also know more than a reader. A subagent of another type starts with the rule files, which explain the terms of the product, so a term never stops it as it stops a reader. The `docs-reader` subagent starts without them. Step 5 shows whether a term still reached it from another source.

The user's own reading remains the one test of how the page reads.

- A wrong answer is a finding. So is "the page does not say". So is an answer that needed another page for something this page should say.
- Each term or fact that step 4 lists is a finding, unless the subagent retracts it. "A finding about a term" below says when to ask.
- A matter that the page leaves to a planned page, behind a link, is no finding. Say so in the prompt, because the subagent finds no answer behind the link.
- Fix the page, not the question. Then run the test again, with a new subagent.
- Tell the user the result of the last run: each question, and whether its answer was right.
- When the session cannot start a subagent, say that the test was not run.

### A finding about a term

A subagent may answer every question right, and still list in step 4 a term that the page uses throughout. Such a finding is often noise. The subagent looked for a definition and found none, but the term did not stop it.

Challenge such a finding before you tell the user the result. Continue the same subagent, so that it keeps what it read:

1. Ask whether it thinks it understood the page, and what it did not understand. Ask nothing else in that message.
2. When it says yes, point out that it understood the page without a definition of the term. Ask it to keep or retract the finding, with its reason. Say that either answer is acceptable.

Do not give the subagent a reason to retract, such as what `x-reader` implies. A subagent that is handed a reason repeats it.

- A finding that the subagent retracts is no finding.
- A finding that it keeps is a finding in the form it then gives. That form is often narrower: one sentence of the page, and not the term.
- Tell the user what the subagent answered, in its words.
