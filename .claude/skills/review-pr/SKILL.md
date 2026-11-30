---
name: review-pr
description: Review the code of a pull request in this repository and post the review.
argument-hint: "[pr-number]"
disable-model-invocation: true
allowed-tools: Bash(gh *) Bash(glab *) Bash(curl *) Bash(jq *) Bash(git *) Bash(sleep *)
---

# Code review rules

This file is the same in every repository that copies `.claude`.

These rules govern a code review of a pull request in this repository. `procedure.md`,
next to this file, holds the rules that a review of every kind follows. Read it in full
first. This file adds what a code review reads and reports.

A code review has the kind `Review`. `$ARGUMENTS` holds the PR number when the user
passed one, and `procedure.md` calls it the argument of the skill.

## What to read

- Read each changed file whole. A hunk does not show enough to judge an outcome.
- Do not read a file under `docs/`, changed or not. The pages under `docs/` belong to
  the documentation review, which `.claude/skills/review-docs/SKILL.md` governs.
- Do not read the files that hold the rules for a page: the files under
  `.claude/skills/docs/`, `.claude/doc-layouts/`, and `.claude/doc-instructions/`.
- When the PR text names another PR to co-deploy with it, read that PR too. See "Pull
  requests deployed together".

## Scope

"Scope" in `procedure.md` holds the rules for every review. These rules add to them.

- Do not report a defect that only a project on an unsupported framework meets. When
  `rules/project/architecture.md` states the frameworks the repository supports, every
  other framework is unsupported.
- Report nothing about a page under `docs/`, even when the PR makes a page wrong. The
  documentation review finds the page.

## Pull requests deployed together

- The PR text may name another PR to co-deploy with it, in another repository.
- Read the other PR and the changes it makes, with "Read another PR". What the host
  holds about that PR is a source of the review, as "Sources" in `procedure.md` says of
  the PR you review.
- Check that the two sets of changes work together. Check that the caller uses each
  interface with the names, the arguments, and the result shape the callee defines.
- When the two sides disagree, name the contract each side assumes. Decide which side is
  wrong. Do not assume that the PR you review holds the mistake.
- Report the mismatch only when the PR you review holds the wrong side. See "Scope".
- When the other PR holds the wrong side, do not report the mismatch as a finding. Write
  one sentence at the end of the review body, and name the other PR and the mismatch.
- That sentence is not a finding. It does not block the merge, and the author owes no
  answer to it.
- Do not add detail to that sentence. The other PR gets a review under these same rules.

## What to report

"Findings" in `procedure.md` holds the rules for every review. These rules add to them.

- Report a finding only when it blocks the merge. Everything else costs the author
  another round, and rounds are the expensive part of a review.
- Report correctness problems first.
- A finding blocks the merge when it names one of these:
  - an outcome the code gets wrong
  - an outcome the code gets right by accident
  - a mistake in the public API
  - a contract stated in this repository that the code breaks
  - a test that pins nothing
  - a test that pins the wrong thing
  - a risk of data loss
  - a risk of a broken release
- A finding must name what goes wrong. When you cannot name a case where the code does
  the wrong thing, and cannot name a contract the code breaks, do not report the finding.
- In the first round only, report a misleading name, a wrong comment, and an error in a
  documentation file outside `docs/`, in a changelog bullet, or in the PR text. A
  `README.md` is such a file. Put such findings in their own section, marked as
  non-blocking. Do not report a finding of this kind after the first round.
