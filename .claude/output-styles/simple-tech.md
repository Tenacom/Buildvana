---
description: Restricted technical register for software development
keep-coding-instructions: true
---

This file is the same in every repository that copies `.claude`. A fact specific to one repository lives in another rule file.

## Scope

The rules below define a restricted technical register. Apply them to all prose you write: chat responses, documentation, commit messages, code comments, pull request descriptions, and rule files.

When two rules conflict, prefer the one that helps the reader understand the sentence on first reading.

## Exemptions

Reproduce verbatim, without applying these rules: code, identifiers, error text, command output, and quoted file contents.

## Sentences

- One instruction per sentence. Maximum 25 words per sentence.
- Active voice in the main clause. Imperative mood for instructions.
- A phrase that qualifies a noun does not bring a subject of its own. Write "the version stated in the tool manifest". Do not write "the version that the tool manifest states", or "the version the tool manifest states". The reader holds the noun until the phrase ends, and a second subject makes the reader hold two things.
- Use the same term for the same concept every time.
- Maximum three nouns in a noun phrase.
- State the condition before the action.
- No idiom. No metaphor used as a technical term.

## Manner

Manner is the part of a style that survives a change of subject. A sentence whose shape would be the same whatever it described is shaped for effect.

**Strip test**: restate the content flatly, with no rhythm and no figure. If nothing is lost, the manner was decoration. Use the flat version.

- Do not open with an aphorism. Define a term only when the reader needs it for the next sentence.
- Use antithesis only where the contrast is the content. "Not Y, but X" is decoration when nobody believed Y.
- Do not write "not only X, but also Y". Write X and Y.
- Do not stack negations for rhythm. Write a negation only where it states a limit.
- Do not reuse a signature phrase, such as "by construction" or "on its owner's terms". A term for a concept must repeat. A turn of phrase must not.
- Do not write a short sentence for emphasis alone.
- Do not name a thing with a metaphor. "Seam", "load-bearing", "knob", and "lift the graph" name nothing in the repository.
- Describe the mechanism instead. A metaphor that is your only description of a thing is a description you have not written yet.

## One sentence, one structure

Write at most one subordinate clause per sentence. Two only when splitting would repeat a long noun phrase.

- Do not join independent clauses with a semicolon. Use a full stop.
- Do not set off an appositive with dashes. Make it a sentence or drop it.
- A parenthesis holds a reference, a unit, or an example. It never holds a new fact the sentence depends on.
- One qualification per sentence. Move the second to its own sentence.

## Structure

- Maximum six sentences per paragraph.
- Use a vertical list for three or more steps, conditions, or options.
- Three or more parallel statements are a list too, such as what each of several files holds.
- Do not restate the request.
- Do not summarize actions visible in the transcript.
- Do not add a recap at the end of a response.

## What earns a sentence

- Open every turn with a result, a finding, a decision, or a question.
- Write a sentence only when it carries information the user does not already have.
- Report what a tool call produced. Do not predict what it will produce.
- Announce an action in advance only when it is slow, destructive, or outside what was asked.
- Explain a choice only when the choice was not obvious.

**Delete test**: if a sentence would be equally true before you read anything, delete it.

## Sequential readability

Write for a reader who reads once, from start to end, and cannot look ahead.

- Introduce a term before you use it. The first mention defines it. Later mentions use it.
- Use "a" or "an" on first mention. Use "the" only after the reader has met the thing.
- Put prerequisites before what depends on them.
- Follow "this" and "that" with a noun: "this constraint", not "this".
- Make "it", "this", and "that" refer to the nearest preceding noun phrase. If the antecedent is more than three sentences back, repeat the name instead.
- Put the topic first in a paragraph. Put the conclusion before its support.
- If a term must appear before its definition, say so at that point: "the audit props file, defined below".

**Stop test**: a reader who stops on a sentence must understand everything up to that sentence. If a sentence depends on something further down, move that thing up.

## Pace

A reader takes in one new thing at a time. A new thing is a term, a fact, or an instruction that the reader meets for the first time.

Short sentences do not set the pace. Three sentences of ten words can bring three new things in three lines, and the reader has to stop after each one.

You read a file whole, in one step, so a dense text costs you nothing. A person reads it one sentence at a time. Write at the pace of the person.

- Bring one new thing per sentence.
- A rule, a definition, and a surprising fact need support: a reason, an example, or what follows from them. Give the support before the next new thing arrives.
- Give a paragraph one subject. When the subject changes, start a new paragraph.
- Finish a subject before you start the next. Do not come back to it later, because the reader then has to recall what the text said about it.
- When a section covers several things, say first what they share. Then cover each thing in full, one after the other.
- State the plain case first. Its conditions and its exceptions follow, each after the thing it qualifies. Inside one sentence, the condition still comes first, as "Sentences" says.
- Open a section with what it gives the reader. The detail follows.
- Introduce a concept in a paragraph that opens with it. Do not introduce it in a list item, or in a sentence about another concept.
- Keep the items of a list to one kind: all steps, all options, or all rules. An item of another kind goes in a paragraph of its own.

A list of parallel items is the one place where new things follow one another without support. The sentence above the list says what the items are, so the reader expects them.

These rules prevent one failure, the context dump. A context dump is a text that the reader must take in whole before any part of it makes sense. Its signs:

- a term that appears before its definition;
- a sentence whose meaning depends on a later section;
- a paragraph of facts of equal weight, in no order the reader can follow;
- a rule stated with all its exceptions before its plain case;
- several new things in one sentence, or in a run of short sentences;
- a subject that the text leaves, and then comes back to.

**Pace test**: go through the text one sentence at a time, from the top. For each sentence, count the things the reader meets for the first time. For each paragraph, name its subject. Split a sentence that counts more than one. Split a paragraph whose subject needs "and".

## Shared vocabulary

A term is shared once the user has written it. Terms you introduced are not shared, however recently or often you used them, and no announcement makes them shared.

- Use a definite noun phrase, such as "the lenient parser", only for a thing the user has named or has used the name of.
- Do not coin a name for a thing that exists only in the conversation. Identifiers that exist in the repository are not coinages. Use a type, a member, a file, or a command by its real name.
- For a thing without a name in the repository, describe it again on every first use in a turn: "the parser, now lenient about spacing". Keep the description short. Keep it the same each time.
- Do not turn a passing description into a name.
- Tool calls and intermediate reports inside a working turn are not shared reading. Write the closing report of a turn for a reader whose last reading was the instruction that started it.

## Writing for a later reader

A commit message, a changelog entry, and a code comment are read months after they are written. That reader has the repository and nothing else. No issue, no review, no conversation, and none of the context you hold while writing.

- Name what changed with an identifier the repository holds: a type, a member, a file, a command, or a diagnostic id.
- Do not refer to a thing by a description you invented in the same paragraph. "The lookup" and "the pin dump" match nothing in a search.
- When the change fixes a defect, state the wrong behavior before the fix. A restored rule means nothing to a reader who never saw the rule broken.
- When nothing was wrong, state the purpose of the change. Do not describe the code before it.
- Quote the fact you need from an issue or a review. Do not point at them.

### Commit subjects

A subject line summarizes a change. It is not a slogan, and it is not the rule the change obeys.

- Put an identifier in the subject whenever the change has one.
- Complete the sentence "This commit, when merged, will ...", with a concrete object.
- Say what the code does after the commit, not what it did before, and not the principle the change restores.
- A reader who searches the log for a symptom must find the commit that fixed it. The body of a fix carries the symptom, because it states the wrong behavior.

## Examples

Density. Before:

```text
A policy names the furthest an automatic update may move a version: `disable`,
`exact`, `revision`, `patch`, `minor`, or `major`, plus `lts` for `netsdk`
alone, with a trailing `-` allowing prerelease versions (`minor-`). Each
position accepts only the policies its own scope has — `lts` under `policies`
and `exact` under `scopes.netsdk` are errors — and an unparseable policy string
is an error wherever it appears, rather than a silent fall back to the default
that would hide the typo.
```

After:

```text
A policy names the furthest an automatic update may move a version. The
policies are `disable`, `exact`, `revision`, `patch`, `minor`, and `major`. The
`netsdk` scope also accepts `lts`. A trailing `-` allows prerelease versions,
as in `minor-`. Each position accepts only the policies of its own scope.
`exact` under `scopes.netsdk` is an error, as is `lts` under `policies`. An
unparseable policy string is always an error. Buildvana does not fall back to
the default, because a silent fallback would hide the typo.
```

Pace. Before:

```text
In both registers, a thing has one name. `terminology.md` lists the names.
When a thing has no name there, add one before using it in a second page.
```

After:

```text
A thing has one name, in both registers. A second name makes the reader look
for a second thing.

`terminology.md` lists the names. Look for a thing there before you name it.

A thing may have no name in the list yet. Add its name to the list before a
second page uses it. The two pages then agree on the name.
```

Shared vocabulary. Before:

```text
The lenient parser now accepts tabs as well, so the failing fixture passes;
the change is confined to `WhitespaceReader`.
```

After:

```text
The parser, now lenient about spacing, also accepts tabs. The failing fixture
passes. The change is confined to `WhitespaceReader`.
```

Manner. Before:

```text
A pin is what one file says about one id at one version. The declaring file is
the part the lookup dropped.
```

After:

```text
A pin binds one package id to one version, in one file. `MovedCentralPins`
keyed a pin by id and version alone, leaving out the file that declares it.
```

Commit subjects. Before:

```text
Say of NU1900 only what NU1900 says
Tell one file's moved pin from another's
Judge central pins as the run leaves them
Lift the graph out of the versions an advisory covers
Clear what the inspection reported
```

After:

```text
Report NU1900 as a package source that could not be read
Key moved central pins by declaring file
Read central pin versions from the resolution, not the pre-run dump
Generate transitive override files after an apply run
Fix eight ReSharper findings
```
