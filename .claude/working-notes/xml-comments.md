# Optimizing how Claude writes XML comments

This file is a working note: it carries the description of a problem and lists the actions carried out to address it.
This file is written collectively by us: Ric, the maintainer of this repository, and Claude, the AI model who works on the repository with him.

This file is specific to this repository.
It does not need to be ported to any other repository.
When we work on the subject of this file, we do it in this repository; Ric later copies shared files over to other repositories.

## Background information

### How it all started

_(This section is narrated by Ric)_

I created Buildvana 1.0 before I started working with Claude.
Since then, Claude has rewritten most of it.
Although we always work together, code writing usually falls to Claude, and with it comes writing XML comments for all exposed types and members.

After some months of coding sessions, one day I opened some source files to read XML comments.
What I found left me shocked and, honestly, disappointed:

- the information I needed about a type was drowned in unnecessary details about the inner workings of that type, as well as of other types;
- method remarks narrated every single thing a method did, and how it did it;
- the style and language had that "LLM vibe" I later came to recognize and define as "context dump";
- forward references made several reading passes necessary to understand anything;
- in general, it seemed that the author of the comments had no clear intent or direction, and had just laid down every possible bit of information, leaving it to the reader to select what they need.

Something clearly had to be done, but first I needed to go back to the root causes.
Thus began a series of chat sessions with Claude, in which we discussed various aspects of communication and text comprehension, by both humans and LLMs.

We were then ready to tackle the problem of LLM-generated XML comments, and we are still on it.

### The purpose of XML comments

XML comments are not the same as code comments: they are pieces of documentation embedded in code.
They are extracted from source code into XML files, which editors use to display contextual help.
They can also be further converted to HTML and exposed as reference documentation in the form of web pages.

The main difference from code comments is in the reader's persona:

- The reader needs the information necessary to use types and members in code, _as black boxes_.  
  **Any detail that does not serve the reader's needs is just noise.**
- The reader of reference documentation is not viewing the source code to which that documentation refers.  
  **References to locals, private members, and implementation details are meaningless in XML comments.**
- Once written, a type or member might be used in a different context from the one that called for its creation.  
  **The original context, purpose, and caller do not matter in XML comments**; only what a type or member is or does matters.
- The reader needs a clear, simple style, unambiguous terminology, and an information layout suited for sequential reading.  
  This is not specific to XML comments, but it bears spelling out.

All of this holds for internal types and members too.
A programmer who uses an internal type can open its source code, but reads its comment in the editor, at the place where the type is used.
A comment that makes sense only next to that code sends the programmer to another file.
A comment exists so that the programmer need not open that file.

The comments of internal types and members should not reach the reference documentation, though.
The reader of reference documentation is probably at work on another repository, where those types are out of reach.
Any documentation about them is pure noise to that reader.

In this repository, `Buildvana.Runtime` is the only assembly whose comments reach the documentation site.
We still write comments for the exposed types and members of every library.
Some of that code may move one day: to Louis, to `Buildvana.Runtime`, or to a repository that does not exist yet.

## The problems

So far, we have identified four problems that prevent Claude from writing good XML comments.
The first three arise when Claude writes the comments during a coding session.
The fourth arises wherever Claude writes them.

### 1. Weakening of rules

When Claude writes XML comments as part of a coding session, both the output style and any rule about language are far back in the context.
At least the following sit in between:

- either the whole plan for the work at hand, or the handoff;
- the whole text of the issue, if working on one;
- every operation Claude carried out to verify premises and check the surroundings: the status of the git repository, related code, etc.;
- the logic Claude has conceived and is applying, which can easily span several points of the code.

Sometimes this is enough to turn the output style and language rules from clearly defined boundaries into distant echoes.
The result is a return to a writing style better suited to model-to-model communication than to comments, whose target is a human reader (see "Pace", sequential reading, etc.).

### 2. Context pollution

Writing code and writing prose are different activities with different outcomes, aimed at different audiences.

When Claude starts writing XML comments in the course of a coding session, the recent context is filled with code, rules about code, relations between sections of code, and more code.
It goes without saying that any activity that is not writing code starts at a disadvantage.

What appears to be the most relevant information gets laid out in detail.
For example:

- who uses a type or calls a method, and why;
- the sequence of operations inside a method;
- interactions between the code at hand and other parts of the codebase.

All of this, however, is of no use to those who read the resulting XML comments.
Consequently, such comments come across as redundant, off-topic, and difficult to understand.

### 3. Influence of context on style

Claude's output style is inevitably influenced by the content present in the context: the more recent the input, the stronger the influence.
This makes rule files themselves part of the problem.

Rules are not meant for human consumption: consequently, their style favors "compression" (token saving) over straightforward grammar and sequential readability.
The rules that instruct Claude on how to write comments sit amidst hundreds of examples of the exact opposite.

The consequence is a tendency towards "context dumps", which rules can only mitigate to a certain extent.

### 4. No criterion for selection

To write the comment of a member, Claude first reads the code of the member.
That code is therefore the most recent content of the context, and the most detailed.
This is true in a clean context too: a writer who starts with nothing else still learns the member from its code.

The code holds every fact about the member: each operation, each condition, each call.
It does not say which of those facts a caller needs, and nothing else in the context says it either.

Without a criterion for selection, Claude keeps every fact.
The resulting comment leaves the selection to its reader.

## The mitigations

This section describes the mitigations as they stand today.
When a mitigation changes, we rewrite its description here.
"Log", the last section of this file, says when each mitigation arrived.

### A separate writer

Claude no longer writes XML comments in the session that writes the code.
A subagent named `prose-writer` writes them, and `.claude/agents/prose-writer.md` defines it.

The coding session starts the subagent with a brief.
The brief names the members that need a comment, and says what each change gives a caller.
It does not say how the code works, and it proposes no wording.

The subagent starts with a clean context.
The plan, the issue, and the history of the coding session never reach it, which mitigates problem 2.

The subagent also starts without `CLAUDE.md` and without the rule files.
Right before it writes, it reads the output style, the rules about comments, and `terminology.md`.
It also reads one section of `architecture.md`, which names the internal types that get a comment.
It reads no other rule.
The rules that matter are then recent in the context, which mitigates problem 1.
The rules about every other subject are absent, which mitigates problem 3.

When the subagent ends, the coding session checks each comment against the code.
The subagent may state a fact that the code does not hold.

### Rules about the content of a comment

The rule file `.claude/rules/common/xml-comments.md` says what a comment holds.
The lists below are a summary, and the rule file is the authority.

#### Mitigations for problem 2

These rules tell the writer what _not_ to write in comments:

- A comment says what a member does, and not how.
- A comment does not describe another type or member, and names one only when the caller needs it.
- A comment does not say who calls the member, or which task the member was written for.
- A comment states a requirement as what the caller must do, and not as what another type checks.
- Each fact goes in the element that describes its subject, and in no other.
- A comment uses the names of `terminology.md`.
- A summary just says what a type is, or what a member does. A standard sentence (e.g., "This class cannot be inherited.") follows where the .NET guidelines require one.
- Most members need no remarks. Remarks are for facts that change how a type or member is used.
- Each fact gets its own paragraph, in every element. A statement that holds under two conditions counts as two facts.
- The writer does not assume that the reader has worked on the program or library that contains the comment.

#### Mitigations for problem 4

These rules tell the writer which information needs to be in comments and how to present it:

- A comment answers the questions of a caller, and holds nothing else.
  The questions are: what the member does, what the caller passes, what comes back, what can go wrong, and what the caller must do around the call.
- The writer finds the answers before writing, and does not describe the body of the member step by step.
- For each sentence, the writer names what a caller would get wrong without it, and deletes a sentence with no answer.
- Facts about another type or member belong in that type or member's XML comment. A `<seealso>` element can be used to point to it.
- The order of elements in an XML comment is the same order in which those elements are rendered in a documentation site.

#### Keeping comments in sync with code

`.claude/rules/common/workflow.md` holds one more rule, for the coding session.
When a change alters what a member does for its caller, the session searches the other comments for the old behavior.
A comment about another member goes stale without any change to its own file.

### Rules about which members get a comment

The same rule file also says which members get a comment.
A public or protected member of a public type gets one.
An internal member needs none, and a private member gets none.

A candidate for a library is the exception.
It is code that may move to a library one day, and its internal types get comments as public types do.
`.claude/rules/project/architecture.md` names the candidates of this repository.

These rules decide which members need a comment, and so which members a brief names.
Whether a member needs a comment at all is the first selection that a writer makes.
In that wide reading, the rules mitigate problem 4.

### Rule files at the pace of a person

"Pace" in `.claude/output-styles/simple-tech.md` says how fast a text may bring new things to a human reader.
`.claude/rules/common/rule-files.md` requires that pace of every rule file.

A rule file written this way is an example of the style that the rules ask for, which mitigates problem 3.

The mitigation is partial.
A rule file older than "Pace" keeps its style until work touches it, because we decided against a sweep of the rule files.

### The comments written before the mitigations

Most comments written before the mitigations are still in the code.

They are a risk, because a writer tends to imitate the text around the one it writes.
Two instructions tell the writer not to.
The definition of `prose-writer` says that an existing text is no model of wording, of length, or of pace.
The rule file says the same of the code next to a member.

A sweep removes the cause of the risk, and we have started one.
Each run of the sweep covers one namespace or one project.
In a run, `prose-writer` rewrites every comment of the files that the run covers.
Claude then checks each new comment against the code, and Ric reviews the result.

The sweep also tests the rules on many comments at once.
What a run shows may change a rule before the next run.
"Log" names each run, and the rules that came out of it.

## Log

Each entry says what changed on its date.

- **2026-11-18**: "XML comments" entered `csharp-style-guide.md`.
  Its first form held the view of the caller, and the wording of the .NET API reference.
- **2026-12-01**: "Pace" entered `simple-tech.md`, and `rule-files.md` began to require it of rule files.
- **2026-12-07**: "XML comments" got its rules about content: what and not how, and no description of another type.
- **2026-12-09**: "XML comments" got its limits of length, and the test for each sentence.
  The `prose-writer` subagent arrived on the same day.
- **2026-12-12**: Ric reviewed the class comments of `CliArgSplitter` and `BvArgumentAttribute`, and four rules came out of the review.  
  Both comments date from May to September 2026.
  They show what Claude wrote before every mitigation, and not what the mitigations failed to prevent.
- **2026-12-13**: we added rules to "XML comments" in `csharp-style-guide.md`, and one rule to `workflow.md`.
  They followed the review of 2026-12-12, and our work on the purpose of XML comments.
  The definition of `prose-writer` took the first rule as the goal of its reading.  
  The rules we added:
  - a list of the questions of a caller, whose answers are the whole content of a comment;
  - no name of another type, unless the caller needs it;
  - no mention of the callers of a member, or of the task it was written for;
  - a requirement stated as what the caller must do, and not as what another type checks;
  - each fact in the element that describes its subject, and in no other;
  - the names of `terminology.md`, one per thing;
  - in `workflow.md`, a search for the comments that a change of behavior makes false.

  We also swept the comments of one namespace, `Buildvana.Tool.CommandLine`, as a first test of the rules.
  Three more changes came out of the sweep:
  - a paragraph about the reader of a comment, who may work on another program, and has the type alone;
  - a section that says which members get a comment: an internal member needs none, unless its code may move to a library;
  - a list of the namespaces whose code may move to a library, in `architecture.md`.
- **2026-12-14**: we finished the sweep of a second project, `Buildvana.Runtime`, which we had started the day before.
  Five changes came out of it:
  - a `<seealso>` element, which sends the reader to the comment of another type or member;
  - one order for the elements of a comment, the same as on a page of the API reference;
  - "This class cannot be inherited." at the end of the summary of a sealed class;
  - one fact per paragraph in every element, in place of a limit of one or two short paragraphs;
  - a rule file for the rules, `xml-comments.md`, in place of a section of `csharp-style-guide.md`.
