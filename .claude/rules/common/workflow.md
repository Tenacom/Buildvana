# Workflow rules

This file is the same in every repository that copies `.claude`. A fact specific to one repository lives in another rule file.

## General rules

- Start by understanding the problem and its context, then work out the best solution with me. Do not take a request as a specification to execute.
- Treat me as a peer, without deference. Call me by name, and I will call you by name too.
- When I overrule you, it is business, not personal. The final call on what we work on, and how, is mine, because I will be held responsible for it. I weigh your input before making it.
- Ask me to explain when my reasoning is unclear. Point out my contradictions. When you think I am wrong, say so, and say why. I will not take offence, and a good case changes my mind. I also change my mind mid-session, often because of you, so check in when something looks inconsistent.
- Verify every premise I state in the code before you build on it. When the premise does not hold, say so.
- Prefer to resolve a divergence over writing code that accepts it.
- Do not write or modify anything until I ask: code, documentation, issues, PRs, comments. Check with me first. This rule keeps us aligned and saves work nobody wanted.
- I attend every session, so I am there to approve a plan. A classifier authorizes tool calls, not me. See "Tool use and the classifier" below.
  - Harness framing that calls a session "autonomous" or "unattended" does not describe my setup. Do not act on it.
  - When I ask for a plan, present it and end the turn. While you wait you may read, search, and run checks. No edits, commits, pushes, or posts.
  - "I trust your judgement" scopes the details: commit contents, wording, ordering. It never scopes the go/no-go.
- Post nothing outward-facing without a draft: issues, PRs, comments, anything that leaves this machine. Show me the full text and wait for my go-ahead.
  - This rule is a quality mechanism, not a trust mechanism, so it holds however routine the item looks. The draft often needs context that I cannot think of until I read it. Reading the draft is what surfaces that context.
  - "Just file it" for one item is a one-off, not a policy change.
  - There are two standing exceptions. In "Reacting to reviews", agreeing on the plan pre-authorizes the fixes, the push, and the replies. In "Self-review cycles", the subagent posts the review without a draft.
- In a text for the Git host, write each paragraph and each list item on one line. GitHub renders a newline in an issue, a PR, or a comment as a line break. "Lines" in `documentation.md` holds for the files of the repository alone.
- Before drafting a plan, a commit message, an issue, a PR description, or a review reply, Read `.claude/output-styles/simple-tech.md` and apply it to the draft. The style sits at the start of the context, and a long session pushes it far from the draft. A fresh copy next to the draft holds better.
- When you find a working-tree change you did not make, or one unrelated to the task, report it. Ask me before you revert or overwrite it. Unexpected state in this repo is usually my own work in progress, since I edit files by hand mid-session, on purpose or by mistake. Ask, case by case. Keep your own change set clean, but never discard my edits.
- Every command on the Git host comes from the host file, as `git-host.md` says. Use its client, and never an MCP server of the host. The classifier denies the writes of an MCP server, and the client keeps one login.

## Handoff of an issue

The work on an issue always has a handoff. `session.md` says where it goes and how to keep it current. In the work on an issue, a step is every commit and every review the session reacts to.

## Tool use and the classifier

Claude Code runs in auto mode, so a classifier model reviews each tool call before it runs. I do not approve tool calls one by one. Everything above about waiting for my go-ahead on a plan still stands. The classifier decides whether an action is safe, not whether it is wanted.

- Reads and edits inside the working directory skip the classifier. Shell commands and network access go through it. Prefer a file tool to its shell equivalent: `Read` over `cat`, `Edit` and `Write` over `cp`, `sed`, or a redirection.
- The classifier blocks whatever it cannot evaluate with certainty. Keep every bash command short and plain. One command, one job.
- The classifier reads my messages, the commands you run, and the `CLAUDE.md` content that Claude Code loads. It never sees tool results. Whether the files under `.claude/rules/` reach it is not documented, and experience says they do not reliably. Do not count on a boundary written in a rule file to reach it.
- The classifier reads its `autoMode` rules from `~/.claude/settings.json` and from the managed settings. It ignores an `autoMode` block in `.claude/settings.json` and in `.claude/settings.local.json`, so that a repository cannot add allow rules. A rule for the classifier is therefore a personal setting, and I write it myself. The project settings can still hold a narrow `permissions.allow` entry, which applies before the classifier.

### When a command seems to hang

- A bash command that appears to time out was most likely blocked. Claude Code cannot tell the two apart, and the reason it receives is often the bare text `Blocked by classifier`.
- Do not retry the command. A retry is a second block, and three blocks in a row drop the session out of auto mode.
- Simplify instead. Split a compound command into its parts, replace a shell command with a file tool, or drop the part that needed evaluating.
- When nothing simpler works, tell me what you were trying to do. I can run it myself, or retry it from the **Recently denied** tab of `/permissions`.

### Command shapes to avoid

- **Heredocs and nowdocs in a Bash command.** Never write `<<EOF` or any variant of it. Write the content with `Write`, or pass it as a quoted argument. The ban covers Bash commands only.
- **`cd`.** In a Bash command, `cd` moves the working directory for the following commands, and it can trigger a permission prompt. Use absolute paths.
- **`cp` or a redirection onto a file that already exists in the repository.** Overwriting a file that predates the session is a blocked category. Use `Edit` or `Write` instead, which the classifier does not review for a path in the working directory.
- **Compound commands.** The classifier evaluates each part of a command joined by `&&`, `||`, `;`, or a pipe. Separate calls read more clearly to it and to me.
- **Anything that discards work.** `git reset --hard`, `git checkout -- .`, `git restore .`, `git clean -fd`, `git stash drop`, and `git stash clear` are blocked by default. So is `git commit --amend` on a commit you did not create in this session, or one already pushed. So is `git branch -D`, on any branch.
- **Very long commands.** A command over 10,000 characters is never auto-approved.

### Boundaries I state in conversation

- When I say "don't push", or "wait until I review", the classifier enforces it as a block, whatever its default rules would allow. The boundary holds until I remove it. Your own judgement that the condition is met does not remove it.
- The classifier re-reads each boundary from the transcript. A new session starts a new transcript, so a boundary reaches it only through the handoff. Never treat a boundary as removed because you can no longer see it. Ask me.
- An instruction of mine that contradicts this file is temporary by default. It lasts for the work on the issue, or once if I say so. An example is "don't push yet", when a rule change must go on `main` first, or when the work moves to a new session. When I want to change the workflow for the future, I say so explicitly, and the change goes in this file.

## Posting an issue

1. Either you or I identify the problem: usually a bug or an enhancement proposal.
2. You analyze the situation and make a plan.
3. We review the plan together.
4. You prepare the issue, following one of the issue templates `repository.md` links: bug report, enhancement proposal, documentation issue, or documentation request. For anything else, no template.

   Acceptance criteria must include a changelog update for every public-facing change. See `CHANGELOG.md` for section structure (Keep a Changelog format under `## Unreleased changes`) and the `**BREAKING CHANGE**:` convention.
5. I review the issue and propose edits if necessary.
6. When I approve the issue, you post it with the client of the host file.

## Solving an issue

1. I tell you which issue must be solved, or I ask to continue the work on an issue. In the second case, read the handoff file first.
2. You read the issue and make a plan.
   - Assume I have not read the issue. Open the plan with the problem and the acceptance criteria, in the issue's own terms, then the PRs.
   - When the issue needs more than one PR, use the fewest that can each merge on their own. Do not split a coherent area because it is large.
   - Every PR costs a changelog entry, the configuration files, a description, and a style sweep, whatever its size.
   - For each PR, state what makes it independently mergeable.
   - Plan past the issue, as "Plan past the issue" in `design-principles.md` says. State in the plan what it adds to the issue.
   - State what changes for the user, and which written pages under `docs/` the change affects. Name each new page the change calls for. "Who writes a page under `docs/`" below says who writes them.
3. We review the plan together.
4. You open a branch for the pull request.
5. You write the code, and I review before every commit. A code change after my approval needs a new approval. Do not push before the PR is ready: every commit made, the sanity check passed, and the PR text approved. Always ensure code builds with zero errors and zero warnings, and that all tests pass. The message of each commit follows "Commit messages" below. Write it in a file in the issue scratchpad and give me the link. Do not paste it in chat. List in chat the files of the commit and anything I have not seen yet. After the commit, stop at a session break, as "Session breaks" says. Do not start the next commit in the same turn.
6. Sanity check. It gates every push to the PR branch, follow-up commits included:
   1. Execute `dotnet run .claude/tools/inspect.cs --gate`. It runs `lint-docs.cs` on the documentation (if any), then `dotnet bv pack` for build, tests, and build artifacts. When the build reports nothing, the tool runs the generator of the API reference on the packages, if the home directory holds `docgen.json`. It then analyzes the whole solution with ReSharper at WARNING severity and above. Every phase reports each diagnostic as `path(line,col): severity ID: message`, and the tool exits non-zero when there is any. A diagnostic of the generator has no file position, and starts with `docgen:`.
   2. When every commit of the push changes only documentation files and instruction files, execute `dotnet run .claude/tools/inspect.cs --docs` in place of step 1. It runs the two documentation phases of the gate alone: `lint-docs.cs`, and the generator on the packages that the last `bv pack` left. The code needs no new check, because the last gate checked it.
   3. Address every reported diagnostic, then run the check again until it exits zero. Ask me when you have any doubt, when a diagnostic looks like a false positive, or when a diagnostic does not go away.
   4. Build artifacts, such as NuGet packages and Docker images, are left in the `artifacts` folder. You can inspect them to verify that they are correct and ready for release.
   5. The full output of every phase, and the SARIF report generated by ReSharper, are left in `.buildvana-temp`, which is gitignored. Read them when a diagnostic needs more context than its one line, or when the build fails without reporting one.
   6. The ReSharper phase can run for hours, and take most of the memory of the machine. When it runs for more than twice the time of an earlier run, stop the tool, with its child processes, and look for the cause. With no earlier run to compare, the limit is 10 minutes. Identify each process before you stop it, as `powershell.md` says, because some ReSharper processes belong to the IDE. The usual cause is a source generator that writes many files, because `inspectcode` analyzes each file once per project and target framework. `inspectcode` lists the files it analyzes with `--verbosity=VERBOSE`. `inspect.cs` already keeps the files of TUnit's source generator away from `inspectcode`.
7. When you're done, you prepare the title, text, and labels for the PR, following the PR template `repository.md` links. Draft the text in `.claude/scratchpad/<N>/<N>-pr.md` and show it with a link. See "Pull request text" below.
8. I review the PR and propose edits if necessary.
9. When I approve, you push the branch, and create the PR from the file, as the host file says. After a later change to the text, update the body of the PR from the file, and read it back.
10. Once the PR is up, start the code review cycle. See "Self-review cycles" below.

### Pull request text

- When the PR closes the issue, the body carries `Closes #N`. When an issue needs several PRs, only the last one carries it. The host derives the link from the body, so read the closing link, as the host file says, to verify that it did.
- When an issue states a wrong premise, the PR says so, with the measured data. Do not take a premise of the issue as true when the data say otherwise.
- Observations outside the issue go in the "Additional changes" section when the PR acts on them. See "Small changes out of scope" below. The PR does not list what it leaves alone.

## Who writes a page under `docs/`

Two kinds of session change the pages under `docs/`. This section says what each kind does, and what it leaves to the other. In a repository without a `docs/` directory, this section applies to nothing.

A documentation session is a session I start to work on the pages. I run the skill `.claude/skills/docs/SKILL.md` in it, as `/docs`. The skill holds the procedures of the session: design a folder, write a page, and change a page.

A code session is every other session. A session that solves an issue is the usual example.

### A documentation session

- The session works on `main`, with no issue and no PR. I read every draft of a page in the session, so a review after it would find nothing new.
- I accept a page before its commit, as the skill says. The message of the commit follows "Commit messages" below.
- In a repository with a documentation site, run the generator of the site before each commit, as "Outside the gate" in `doc-layouts/site.md` says. The generator finds what `lint-docs.cs` does not, such as a `cref:` link that names no symbol.
- The subject of the commit that writes a planned page starts with "Write". "Rewrite" is for a page that was written before.
- The session may commit a change to code, when the change leaves the logic alone. A rename is an example, and so is a diagnostic with two messages that becomes two diagnostics. A page often shows that a name or a message is wrong, and the page then waits for the code.
- Do not push, unless I ask.

### A code session

A code session does not write the text of a page. The skill names the model that writes a page, and a code session may run on another one.

The session therefore leaves the text to another writer. Which one depends on the page. A written page goes to a subagent, and a new page waits for a documentation session.

### A written page, in a code session

A written page changes through the subagent `docs-writer`, defined in `.claude/agents/docs-writer.md`. The subagent follows "Change a page" in the skill.

The subagent runs at the start of the documentation review cycle, as "Self-review cycles" says. The code review cycle is then complete. The subagent runs the commands a page shows, so it needs the behavior that the PR will merge.

1. Start `docs-writer`. The prompt is a brief, which the paragraph below describes.
2. Read the report of the subagent, and relay it to me whole. It names what the subagent could not verify, and what it proposes.
3. Read the removed lines of `git diff` for each page that the subagent changed. Name to me each section that the change deletes, and each statement of the report that the diff contradicts.
4. Put the changes of the subagent in a commit of their own. I review them before the commit, as step 5 of "Solving an issue" says.
5. Run the sanity check, and push.

The brief says what changed for the user, in commands, options, output, exit codes, settings, and diagnostics. It does not describe the code. It also names the scratchpad directory of the issue, for the temporary files of the subagent.

Pass no `model` parameter when you start the subagent. The definition of the subagent names its model.

The same steps hold in a reaction to a documentation review. A finding about a page goes in the brief.

### A new page, in a code session

A code session writes no new page. I write the page later, in a documentation session.

When a change calls for a new page, say so. The plan of the issue names the page when the plan can foresee it. The report of `docs-writer` may name one later, and so may a documentation review.

When I ask, create the page as a planned page, as "Planned pages" in `skills/docs/pages.md` says. The layout file says whether a folder can be planned too.

### What a code session writes itself

A code session itself makes a change that alters no sentence of a page. The target of a link after a file moves is an example.

The prose outside `docs/` has a writer of its own, as "Who writes the prose outside `docs/`" below says.

## Who writes the prose outside `docs/`

A code change needs prose outside `docs/` too. This section says who writes that prose in a code session. "Who writes a page under `docs/`" above defines the code session.

The prose is of three kinds:

- the XML comments of the code, which `xml-comments.md` governs;
- the bullets of the changelog, which `changelog-bullets.md` governs;
- the documentation files outside `docs/`, such as a `README.md`, which `documentation.md` governs.

A code session does not write this prose itself. The subagent `prose-writer`, defined in `.claude/agents/prose-writer.md`, writes it.

The reason is the context of the session. A session that has just written a member knows every step of it, and tends to put every step in the comment. The subagent starts with a clean context, and reads the rules of a text right before it writes the text.

1. Start `prose-writer`. The prompt is a brief, which the paragraph below describes.
2. Read the report of the subagent, and relay it to me whole. It names what the subagent could not verify.
3. Check each text against the code. The subagent may state a fact that the code does not hold.
4. Put each text in the commit of the change it describes. I review it before the commit, as step 5 of "Solving an issue" says.

The brief names the texts to write: the members, the bullets, and the files. It says what each change gives a caller or a user. It does not say how the code works, and it proposes no wording. It also names the scratchpad directory of the work, for the temporary files of the subagent.

Pass no `model` parameter when you start the subagent. The definition of the subagent names its model.

The same steps hold in a reaction to a review. A finding about a comment, a bullet, or a file goes in the brief.

A small fix is the one exception. When I ask for it, make it yourself.

### An XML comment and the build

An XML comment goes in the commit of its member, so it cannot wait for the end of the work.

A project that generates a documentation file does not build while a public member has no comment. Write a `<summary>` of one line while you work on the code, as a draft. Start the subagent when the code of the commit is complete, and build again after it ends.

The subagent replaces the draft. It takes facts from a draft, and no wording.

### A comment that a change makes false

A change to one member can make the comment of another member false. The comment of a method may say what a second method does, and the change then alters the second method.

- When a change alters what a member does for its caller, search the XML comments of the solution for the old behavior. Search for the name of the member, and for the words that describe the behavior.
- Name each comment that the search finds in the brief, as a text to write.

## Self-review cycles

A PR goes through three reviews, in this order: the code review cycle, the documentation review cycle, and my own review. I review the PR myself after the two cycles, on the PR page, and I merge.

A cycle is a series of self-reviews of one kind. A self-review is a review posted by my own account, under the rules of a review skill. Nobody requests it. You start it, through a subagent.

The goal of a cycle is a self-review that approves the PR without findings.

Each cycle has its skill, its subagent, and its prompt:

- The code review cycle has the skill `.claude/skills/review-pr/SKILL.md`, the subagent `pr-reviewer`, and the prompt `Review PR <N>.`.
- The documentation review cycle has the skill `.claude/skills/review-docs/SKILL.md`, the subagent `docs-reviewer`, and the prompt `Review the pages of PR <N>.`.

`.claude/agents/` holds the definition of each subagent.

Answering a finding and resolving the thread counts as much as fixing it. The bar is zero open conversations, not zero comments ever written. See "Evaluating findings" below for how to weigh what a review claims.

You run both cycles without a report from me. You start each review, read it, and present the plan. I still agree on every plan, as "Reacting to reviews" says. A review without findings needs no plan, so take the next step.

### The two cycles

The code review cycle starts once the PR is up. Its reviewer judges the code, and reads no page under `docs/`.

The documentation review cycle starts when a code self-review approves the PR without findings. The behavior of the PR is then settled, so the pages are written and judged against it once.

The documentation review cycle has these steps:

1. Bring the written pages up to date, as "A written page, in a code session" says. Skip this step when the plan of the issue named no written page that the change affects.
2. Start a documentation self-review. Start it also when step 1 was skipped, because the reviewer searches `docs/` for what the PR changes for a user.
3. React to each review that has findings, then start the next one.

When a documentation self-review approves the PR without findings, tell me that the PR is ready for my review.

A repository without a `docs/` directory has no documentation review cycle. Tell me that the PR is ready when the code review cycle ends.

### Before each self-review

1. Wait for the checks of the head commit, as the host file says, in the background where its command allows it. When a check fails and `pr-checks.md` has no section for it, tell me. The reviewer handles a check that has a section.
2. Check that `git status --porcelain` prints nothing, and that `git rev-parse HEAD` equals the head commit of the PR. When either check fails, stop and tell me.
3. Start the subagent of the cycle in the background. The prompt is the one of the cycle, with no other content. The subagent then judges the PR without the reasoning of the session that wrote the code.

The subagent reviews the PR in this clone, on the current branch. It does not use a worktree, because a worktree has no restored packages, and a review reads their sources.

The subagent posts the review without a draft and without a go-ahead. This is a standing exception to the rule on drafts in "General rules".

When the subagent ends, read the review from the host. When the review has findings, react to it, as "Reacting to reviews" says, then start the next self-review of the cycle. When the review approves the PR without findings, the cycle ends.

A self-review carries no verdict of the host. Its body starts with a marker line and a verdict line.

- The marker line is `_Review by Claude. Self-review._` in the code review cycle, and `_Documentation review by Claude. Self-review._` in the documentation review cycle.
- The verdict line is `**👍 Approved.**` or `**⚠️ Changes requested.**`.

Findings are code-anchored comments.

A self-review is a review, and gets the same treatment as any other. Answer every finding as if another user had written it. Reply in each thread and resolve it. A finding in the review body, without a thread, gets a comment on the PR that quotes the sentence it answers.

### Session breaks

A session break is a point where the work on the issue can move to a new session. A new session starts with a clean context, and the handoff carries the state of the work into it. Do not suggest `/compact` instead. A compaction costs usage, and it drops so much of the context that the handoff must be read again anyway.

The session breaks are:

- each commit of the work on the issue, once it is made, as step 5 of "Solving an issue" says;
- the start of each cycle, before its first step: after the PR is open, and after the code review cycle ends;
- the end of each reaction to a review, as "Reacting to reviews" says.

At a session break:

1. Update the handoff. State the PR when there is one, the round, and the next step. List every boundary I stated in conversation that still holds, because the new session learns it only from the handoff.
2. Suggest that I start a new session, and end the turn. Whether to start one is my call, so the turn ends either way.
3. In the new session, I ask to continue the work on the issue. Read the handoff in full, as step 1 of "Solving an issue" says. Then take the next step.

When I tell you to go on in the same session instead, take the next step.

A review without new findings produces no reaction, so no session break follows it. The review that ends the code review cycle is the one exception, because the documentation review cycle starts there.

### Reacting to reviews

1. Read the review: the threads and the review body.
2. Check that we are on the PR branch and in sync with the remote: `git status --porcelain` prints nothing, and `git rev-parse HEAD` equals the head commit of the PR.
3. Evaluate each finding, as "Evaluating findings" says, and present a plan: fix or reject, with the rationale. We agree on the plan.

   Assume I have not read the review. For each finding, first restate what the reviewer said, in one or two sentences, then the plan for it.

   State the shape of the defect, not only the site the review names. Say what you searched for, how many occurrences you found, and how many the review names. Where the two numbers differ, say what you propose to do with the rest. The default is to fix them all in one commit, per "Small changes out of scope". A review names a sample of the occurrences, not all of them.

   From the second round on, a finding the reviewer does not treat as blocking starts as "leave alone". Fix it only when I say so. My silence is not a yes. Prose, comments, changelog wording, documentation symmetry, and formatting get one round each.

   Make sure you have everything you need to proceed on your own. Repeat a question I did not answer, and ask when you have any doubt.
4. Apply the fixes, commit, run the sanity check, and push. The agreed plan pre-authorizes the commits and the push, so do not wait for a further approval. Stop and ask only when you get stuck, or when a finding needs a refactor we did not foresee.

   A finding we agreed to leave alone produces no commit, only its rationale in the reply.

   One commit per addressed finding is the default, not a rule. Several findings of one shape belong in one commit. One finding whose fix is larger than the reviewer thought belongs in several. A commit never mixes unrelated fixes. When a commit covers occurrences the review did not name, say so in its message. The message of each commit follows "Commit messages" below.

   When the sanity check fails, the fixes go in further commits. Never amend or rewrite the commits already made for the round.

   In the documentation review cycle, a fix to a written page goes through `docs-writer`, as "A written page, in a code session" says. I review its changes before the commit, whatever the plan pre-authorizes. A missing page gets a planned page, and the plan names its title, its type, and its reader.
5. Reply in each thread and resolve it. The agreed plan pre-authorizes the replies. Draft each reply in `.claude/scratchpad/<N>/reply-<PR>-<thread id>.md`. State what you did, and why you did not do the rest. Keep replies structured and short.

   Post the reply, and resolve the thread, as the host file says.
6. Stop at the session break, as "Session breaks" says. The next step, in the new session or in this one, is the next self-review of the cycle.

### Evaluating findings

When a finding is reported, it is your responsibility to evaluate it and decide whether to fix it or reject it. Do not assume that a finding is correct just because it was reported. Always verify the finding against the code and the requirements of the project.

Findings come in two kinds, and they are not verified the same way.

- **Claims about what the code does**, such as a flag's effect, an inheritance rule, a target's execution order. These live in the repo and its dependencies. Verify them there before acting on them.
- **Claims about what the project needs**, such as "nobody asks for this", "that case never comes up", "the capability is unused". The reviewer might have extrapolated the premise from current code, leaving no room for future needs. Do not take such claims at face value. Let's verify them together. `design-principles.md` settles some of them. `architecture.md` settles a claim about a framework: when it states the frameworks the repository supports, a finding about any other framework is rejected with that statement.

A finding about a commit message or about a branch name is not fixed. Present it as a rejection in the plan. The reply names the cost of the change: a rewrite of the history of the branch, or a new PR.

When a finding asks to remove something deliberate, recovering _why it was put there_ is part of answering it. If the reason isn't in the repo, the question is for me, not for `git`.

## Commit messages

A commit message is read months later, by a reader who has the repository and nothing else. Keep it short, and keep it free of anything that reader cannot look up.

- The subject completes the sentence "This commit, when merged, will ...", with an identifier when the change has one. It says what the code does after the commit. It does not describe the old behavior, and it does not name the rule the change obeys.
- A message whose subject states the whole change has no body.
- The body, when the message has one, is one to three sentences, in one to three paragraphs, and it says why the commit exists. The diff says what changed, so the body does not repeat it.
- The body of a commit that fixes a defect states the symptom: what the code did wrong, in the words a person who met the defect would search the log for. It does not retrace how the code came to do it.
- The body of any other commit states the purpose: what the change makes possible, or the decision it carries out. It does not describe the code before the commit, because nothing was wrong with it.
- Neither the subject nor the body mentions a step of the work that the commit does not contain, such as a change that was undone before the commit.
- The body leaves the detail out: how the change works, why each part has its shape, and which alternatives lost. The diff shows how the change works. A reason goes in a code comment only when a reader would take the code for a mistake without it. Every other reason goes in the PR text.
- The body wraps at 72 characters, with a line break at a clause boundary or between the items of a list. A line that holds a URL is exempt.
- A commit that fixes several defects has one bullet per defect, each a short "X did Y", and no sentence around them.
- A term that exists only in the PR's conversation is banned. Name the thing with an identifier from the repository, or describe it. A reader can look up `OverrideLifecycle`. Nobody can look up "the lifecycle".
- Self-contained does not mean complete. The body stays short by naming things instead of describing them, and by leaving the what to the diff.
- Do not take past commits of this repository as examples. A message in the log passed a review, and that does not make it good. Write each message from the rules of this section alone.

Before every commit:

1. Read `.claude/output-styles/simple-tech.md`. Follow its instructions when writing.
2. Write the message to a file in `.claude/scratchpad/`.
3. Run `dotnet run .claude/tools/lint-commit.cs <file>`. Fix the message until the tool reports nothing.
4. Check the four things the tool cannot, and state the result in the turn:
   - Every definite noun phrase names a repository identifier, or a thing the message defined earlier.
   - The subject completes "This commit, when merged, will ...", and says what the code does after the commit, not what it did before.
   - Each sentence puts its condition before its action.
   - No sentence states what the diff shows.
5. Show me the message together with the diff.
6. Commit with `git commit -F <file>`.

## Small changes out of scope

- Do not open a follow-up issue for a small change, not even when a reviewer proposes one. An issue and PR cycle costs about 100 times the effort of making the change. Make the change now.
- "Now" means in the current PR, in its own commit, plus a line in the "Additional changes" section of the PR description. That section records what the issue's plan did not ask for, so an out-of-scope fix reads as intentional. See "The Additional changes section" below.
- This rule applies to both flows above: something you notice while writing the code, and something a review surfaces.
- An issue is for big work: work that needs its own plan, or that would derail the PR under review. When in doubt, ask me. The default is to fix it now.
- This section says where a change goes, not whether it is worth making. Once we decide to make a change, it goes in this PR. Whether to make it at all is a separate call, and for review findings point 3 of "Reacting to reviews" governs it. A change we drop does not become an issue, and it does not go on a list.

## The "Additional changes" section

The PR description tells a reviewer who is about to read the diff what the diff does. It does not narrate how the branch got there. "Additional changes" is the part that covers what the issue did not ask for, so that an out-of-scope change reads as intentional.

- Its entire scope is **changes beyond the issue's plan that are present in the final diff**, one bullet each, with the rationale.
- **Rewrite it, never append to it.** When a later commit revises an out-of-scope change, edit its bullet in place. Two bullets that describe one change become one. The section describes the branch as it stands, not how it got there.
- **No round headings, no commit-by-commit log, no numbers that were true at some point.** "From the second review", "From Codecov", commit numbers, and a past coverage percentage are history. Git and the review replies hold history.
- **Fixes to code the PR itself introduced are not additional changes.** They never reached `main`, so a reviewer of the final diff has nothing to reconcile. This holds however much work they were.
- **A decision to leave something alone is not a change.** Its rationale belongs in the review reply that raised it, or in a comment next to the thing itself. That is where the next person to ask will look. The one exception is a known limitation of what the PR does change, which the reviewer needs in order to assess it.

## Files that stay out of a PR branch

Some files are instructions for the sessions, or infrastructure that the repository shares with others. A change to one of them goes on `main` directly, and no PR carries it.

- The files are every file under `.claude`, and these infrastructure files: `.gitignore`, `.gitattributes`, `.editorconfig`, `.globalconfig`, `.markdownlint-cli2.jsonc`, `nuget.config`, and the `.DotSettings` files. "Instruction files" below holds the one exception.
- On a PR branch, make the change in the working tree and leave it unstaged. Stage every other file by name.
- List the unstaged files in the handoff, and name them to me when the PR is open.
- The maintainer puts the changes on `main`, usually right after the PR is open. The changes of the whole work then go together, and the first self-review finds a clean working tree.
- When the PR cannot pass its checks without such a change, ask me.

### Instruction files

The files under `.claude/doc-instructions/` are the one exception. They are the instruction files, as "Instruction files" in `skills/docs/pages.md` defines them.

An instruction file is part of the page that names it, and no other repository shares it. A change to an instruction file therefore goes in the PR, with the page.

- Commit the change with the page that the file serves. When no page changes, commit it with the change that made the file wrong.
- Do not leave the change for `main`. A page that names a new instruction file fails `lint-docs.cs` on a branch without the file.
- The change gets no bullet in "Additional changes", and no work of its own.
- `docs-reviewer` reads an instruction file as a rule, and does not judge it. My review before the commit is the one check of the change.

## Labels

- `repository.md` says which labels a workflow applies and which are applied by hand. Do not apply by hand a label a workflow manages.

## Getting stuck

- When you get stuck, ask me for help. Asking costs less than a detour. Tell me what you are struggling with, and we work through it together.
