# GitHub

This file is the same in every repository that copies `.claude`. `rules/common/git-host.md` lists the operations, and this file maps each one to the commands of GitHub. The client is `gh`. Pass the repository as `--repo <owner>/<repo>` in every command that takes it, and never rely on a default.

## Identify the repository

```bash
gh repo view --json nameWithOwner,defaultBranchRef
```

`nameWithOwner` is the full name. `defaultBranchRef.name` is the default branch. The command resolves the repository from the remotes of the clone, and the result may differ from the repository you expect.

## Read the login

```bash
gh api user --jq .login
```

## Read a PR

```bash
gh pr view <n> --repo <owner>/<repo> \
  --json number,title,url,author,body,isDraft,baseRefName,headRefName,headRefOid,labels,files
```

`author.login` is the author login. `isDraft` is the draft flag. `baseRefName` and `headRefName` are the branches. `headRefOid` is the head commit. `labels[].name` are the label names. `files[].path` are the changed files.

## Find the PR of a branch

```bash
gh pr view --json number,title,url,headRefName
```

Without a number, the command reads the PR of the current branch, and fails when there is none.

## Read the checks

```bash
gh pr checks <n> --repo <owner>/<repo> --json name,bucket
```

`bucket` holds `pass`, `fail`, `pending`, `skipping`, or `cancel`. When the repository reports no checks at all, the command prints `no checks reported` and exits 1. That output means the checks have not started yet.

## Wait for the checks

```bash
gh pr checks <n> --repo <owner>/<repo> --watch
```

The command returns when every check has ended. Run it in the background.

## Read the log of a check

```bash
gh pr checks <n> --repo <owner>/<repo> --json name,link
gh run view --repo <owner>/<repo> --job <job id> --log > <file>
```

`link` of a check that a workflow job posts ends in `/job/<job id>`. A check that a service posts, such as Codecov, links to the service, and has no log on GitHub.

Each line of the log holds the name of the job, the name of the step, and the text, separated by tabs. A log holds thousands of lines, so search the file with Grep, and do not read it whole. `--log-failed` in place of `--log` keeps the failed steps alone.

## Check out the head commit

```bash
gh pr checkout <n> --repo <owner>/<repo> --branch pr-<n> --force
```

`--force` resets an existing `pr-<n>` branch to the head commit.

## Read the reviews

```bash
gh pr view <n> --repo <owner>/<repo> --json reviews
```

`reviews[].author.login`, `reviews[].body`, and `reviews[].state` hold the fields. The round count filters on the login and the body. `<kind>` is the kind of the review, as `skills/review-pr/procedure.md` names it:

```bash
gh pr view <n> --repo <owner>/<repo> --json reviews \
  --jq '[.reviews[] | select(.author.login == "<login>" and (.body | startswith("_<kind> by Claude")))] | length'
```

## Read the threads

```bash
gh api graphql -f query='query { repository(owner: "<owner>", name: "<repo>") { pullRequest(number: <n>) { reviewThreads(first: 100) { nodes { id isResolved comments(first: 100) { nodes { databaseId author { login } body path line } } } } } } }'
```

`id` is the thread id, which "Resolve a thread" takes. `databaseId` is the comment id, which "Reply in a thread" takes. The comments of every thread, with the replies of the author, are also one list:

```bash
gh api repos/<owner>/<repo>/pulls/<n>/comments --paginate
```

## Read another PR

```bash
gh pr view <other-n> --repo <other-owner>/<other-repo> --json title,body,files
gh pr diff <other-n> --repo <other-owner>/<other-repo>
```

## Post a review

The review file of `skills/review-pr/procedure.md` is the request body as it stands.

```bash
gh api repos/<owner>/<repo>/pulls/<n>/reviews --method POST --input <file>
```

`event` takes `APPROVE`, `REQUEST_CHANGES`, or `COMMENT`. The response holds `id` and `html_url`.

## Create a PR

```bash
gh pr create --repo <owner>/<repo> --base <base> --title "<title>" --body-file <file> --label <name>
```

Repeat `--label` for each label. The command prints the URL of the PR. The PR branch is on the fork, so `gh` asks where to push when the branch is not pushed yet. Push first.

## Update the body of a PR

```bash
gh pr edit <n> --repo <owner>/<repo> --body-file <file>
gh pr view <n> --repo <owner>/<repo> --json body
```

## Update the labels of a PR

```bash
gh pr edit <n> --repo <owner>/<repo> --add-label <name> --remove-label <name>
gh pr view <n> --repo <owner>/<repo> --json labels
```

`gh pr edit` has no option that replaces every label, so remove the labels that go and add the labels that come. Repeat each option for each label.

## Read the closing link

```bash
gh api graphql -f query='query { repository(owner: "<owner>", name: "<repo>") { pullRequest(number: <n>) { closingIssuesReferences(first: 10) { nodes { number } } } } }'
```

GitHub derives the link only when the base branch is the default branch.

## Reply in a thread

```bash
gh api --method POST repos/<owner>/<repo>/pulls/<n>/comments/<comment id>/replies -F body=@<file>
```

## Resolve a thread

```bash
gh api graphql -f query='mutation { resolveReviewThread(input: { threadId: "<thread id>" }) { thread { isResolved } } }'
```

## Read an issue

```bash
gh issue view <n> --repo <owner>/<repo> --json number,title,body,state,labels
```

## Create an issue

```bash
gh issue create --repo <owner>/<repo> --title "<title>" --body-file <file> --label <name>
```

Repeat `--label` for each label. The command prints the URL of the issue, and the number is its last path segment.

## Update an issue

```bash
gh issue edit <n> --repo <owner>/<repo> --title "<title>" --body-file <file> --add-label <name> --remove-label <name>
gh issue close <n> --repo <owner>/<repo>
gh issue reopen <n> --repo <owner>/<repo>
gh issue view <n> --repo <owner>/<repo> --json number,title,body,state,labels
```

Pass the options of the parts that change. `gh issue edit` has no option that replaces every label, so remove the labels that go and add the labels that come.

## Read the parent and the sub-issues of an issue

```bash
gh issue view <n> --repo <owner>/<repo> --json parent,subIssues,subIssuesSummary
```

`parent.number` is the parent, and `parent` is `null` when the issue has none. `subIssues[].number` are the sub-issues.

## Set the parent of an issue

```bash
gh issue edit <n> --repo <owner>/<repo> --parent <parent>
gh issue edit <n> --repo <owner>/<repo> --remove-parent
gh issue create --repo <owner>/<repo> --title "<title>" --body-file <file> --label <name> --parent <parent>
```

`--parent` takes a number or a URL. A parent in another repository of the same owner is passed as a URL. An issue has one parent, and `--parent` replaces it. A parent holds at most 100 sub-issues, and the hierarchy goes eight levels deep. The flags exist in `gh` 2.103.

## Read the blocking issues

```bash
gh issue view <n> --repo <owner>/<repo> --json blockedBy,blocking
```

`blockedBy[].number` are the issues that block the issue, and `blocking[].number` the issues it blocks.

## Set a blocking issue

```bash
gh issue edit <n> --repo <owner>/<repo> --add-blocked-by <other>
gh issue edit <n> --repo <owner>/<repo> --remove-blocked-by <other>
gh issue edit <n> --repo <owner>/<repo> --add-blocking <other>
gh issue edit <n> --repo <owner>/<repo> --remove-blocking <other>
```

Each flag takes a number or a URL, and an issue in another repository is passed as a URL. GitHub shows the block on both issues, and closes a blocked issue without a warning. The flags exist in `gh` 2.103.

## Labels

GitHub has no scoped labels. A prefix such as `area:` is a naming convention, and nothing keeps two labels of one prefix apart on an issue or PR. Labels belong to a repository, and an organization can set the default labels of its new repositories.

```bash
gh label create <name> --color <hex> --description <text> --repo <owner>/<repo>
```
