# Buildvana

Buildvana is an MSBuild-based build system.
See `.claude/rules/` for project instructions.

## What a copy of `.claude` keeps

The `.claude` directory is meant to be copied whole into other projects. This section says what survives the copy unchanged and what has to be rewritten on arrival. Each Markdown file under `.claude` says the same of itself in its first paragraph, so that the information survives a copy without this section.

### Rule files

`rules/common/` holds the portable rule files, and `rules/project/` the project-specific ones. A file name is unique across both directories, so the rule files refer to each other by bare name.

In `rules/project/pr-checks.md`, the Codecov section applies to any repository whose CI uploads to Codecov.

### Host files

Every file under `hosts/` is portable. "Host files" in `rules/common/git-host.md` says what they hold, and which one a session reads.

### Portable: copy verbatim

- `skills/review-pr/SKILL.md`: what a code review of a PR reads and reports. Run it with `/review-pr <N>`. Nothing repo-specific in it.
- `skills/review-pr/procedure.md`: the rules that a review of either kind follows, from the first command to the posted review. It names `inspect.cs`, and takes the CI from `rules/project/repository.md`, the checks to tolerate from `rules/project/pr-checks.md`, and every command on the host from the host file. Nothing repo-specific in it.
- `skills/review-docs/SKILL.md`: what a documentation review of a PR reads and reports, about the pages under `docs/`. Run it with `/review-docs <N>`. It reads `skills/docs/pages.md` and the layout file of the repository. Nothing repo-specific in it.
- `agents/pr-reviewer.md` and `agents/docs-reviewer.md`: the subagents that run the two review skills, for the self-review cycles of `rules/common/workflow.md`. Nothing repo-specific in them.
- `skills/docs/SKILL.md`: how a page under `docs/` is designed, written, and changed. Run it with `/docs`. `skills/docs/pages.md`, next to it, holds the rules that a page follows in every repository. Nothing repo-specific in either.
- `agents/docs-writer.md`: the subagent that brings the written pages up to date, for a session that changes code. Nothing repo-specific in it.
- `agents/prose-writer.md`: the subagent that writes the XML comments, the changelog bullets, and the documentation files outside `docs/`, for a session that changes code. It starts without `CLAUDE.md` and the rule files. Nothing repo-specific in it.
- `agents/docs-reader.md`: the subagent that reads a page as its reader, for the acceptance test of `skills/docs/SKILL.md`. It starts without `CLAUDE.md` and the rule files. Nothing repo-specific in it.
- `doc-layouts/`: the two layout files, `site.md` and `no-site.md`. "Layout files" in `rules/common/documentation.md` says which one a repository follows.
- `output-styles/simple-tech.md`: the register for every kind of prose, from chat to commit messages. Select it with `/output-style`.
- `output-styles/informal-tech.md`: the register of an informal document, as "Register" in `rules/common/documentation.md` defines it. `settings.json` does not select it, so a session reads it before it writes such a document.
- `tools/Common.props`: build options for the tools, and the `Compile` item that puts `tools/ProjectFacts.cs` into every tool. The `.editorconfig` next to it turns off the StyleCop rules that a single-file app cannot follow, SA1636 included, so that a tool keeps its header whatever copyright text the repository sets.
- `tools/inspect.cs`: the sanity-check gate. It finds the solution file in the home directory by itself, and runs the generator of the documentation site when the home directory holds `docgen.json`. With `--docs`, it runs `lint-docs.cs` and the generator alone, without a build.
- `tools/lint-commit.cs`: commit-message check, run on the draft before every commit. Its `bannedWords` and `announcingVerbs` arrays come from past commits of the repository the tool was written in. They apply anywhere, and `tools/ProjectFacts.cs` extends them.
- `tools/lint-docs.cs`: documentation check, the first phase of `inspect.cs`. Its `fenceTags` array is the list in `rules/common/documentation.md`, and its `pageTypes` array is the list in `skills/docs/pages.md`. The URL of the documentation site and the platform of the Git host come from `tools/ProjectFacts.cs`. With `--design`, it prints the design of `docs/`.
- `tools/lint-docs-ids.cs`: check of a reference page against the code, for the ids of the items the page lists, such as diagnostic ids. Its arguments give the form of an id, the page, and the source directories. An instruction file of the page holds the command, and `inspect.cs` does not run the tool.
- `tools/fixtures/`: the fixtures of `lint-docs.cs` and `lint-docs-ids.cs`. A fixture is a small directory tree on which a tool reports known findings. `README.md` there gives the command and the count of findings of each.
- `scratchpad/`: scratch directory for temporary files, commit messages included. Its `Common.props` turns StyleCop and code style enforcement off for scratch code, and states every property it relies on. Its `Common.targets` removes the package references without a version that the home directory adds to every project. Everything else in the directory is gitignored.
- `settings.json`: the output style and the tool permissions that apply before the classifier. Nothing repo-specific in it.
- `.gitignore`: keeps `settings.local.json`, `worktrees/`, `agent-memory-local/`, `handoff/`, and the contents of `scratchpad/` out of git. It keeps the `obj` directory of a fixture in git, against the `.gitignore` of the home directory. Nothing repo-specific in it.

### Project-specific: rewrite when copied

- `tools/ProjectFacts.cs`: the facts the tools read. The platform of the Git host sits at the top. `Documentation` holds the URL of the documentation site, for `lint-docs.cs`. `CommitMessages` holds the words `lint-commit.cs` rejects on top of its own lists. Entirely about this repo.
- `doc-instructions/`: the instruction files that the front matter of a page names, as "Instruction files" in `skills/docs/pages.md` says. The directory exists once a page needs one. Entirely about this repo.
- `working-notes/`: the working notes. A working note describes a problem of the work in this repository, and lists the actions taken on it. Entirely about this repo. Delete the directory from a copy.
- this file.
