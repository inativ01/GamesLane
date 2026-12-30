---
name: pr-merged
description: After a pull request is merged, pull the latest main and merge it into every open pull request, testing each before pushing it.
argument-hint: "[number of the merged pull request]"
disable-model-invocation: true
---

# After a pull request is merged

Bring every open pull request up to date with `main`. Merged pull request, if given: $ARGUMENTS

Running this skill is the approval to merge `main` into the open pull requests' branches and push them; do not ask again. Never merge a pull request, delete a branch, rebase or force-push.

## 1. Get the latest state

- `git fetch origin --prune`.
- If a pull request number was given, check it with `gh pr view <number> --json state,mergeCommit,baseRefName`. If it is not merged into `main`, say so and stop.
- Fast-forward the local `main`: `git fetch origin main:main`, or `git pull --ff-only` if `main` is checked out. If it cannot be fast-forwarded, leave it and report it; the steps below use `origin/main`.

## 2. List the open pull requests

`gh pr list --state open --limit 100 --json number,title,headRefName,baseRefName,isDraft,isCrossRepository`

- Include drafts.
- Skip, and report, those from forks and those whose base is not `main`.
- One whose branch already contains `origin/main` (`git merge-base --is-ancestor origin/main origin/<branch>`) is already current: nothing to do.

## 3. Update each one, one at a time

Work in a temporary worktree outside the repository, so the user's checkout and uncommitted changes stay as they are:

```
git worktree add --detach <temporary folder>/pr-<number> origin/<branch>
```

In it:

1. **Merge:** `git merge --no-ff origin/main -m "Merge main: <what main brings, in a few words>"`, ending the message with the usual attribution lines.
2. **Conflicts:** read both sides and resolve a conflict only when what each side wants is clear, keeping both. Otherwise `git merge --abort`, note the files and why, and go on to the next pull request.
3. **Problems git does not see:** compare what the branch changes (`git diff origin/main...HEAD`) with what `main` brings.
   - Migrations, if both sides add one: the branch's must come after `main`'s, and its designer file and the model snapshot must include `main`'s changes. Check with `dotnet ef migrations has-pending-model-changes --project GamesLane.Server`.
   - Code on one side that uses something the other side renamed, moved or removed.
   - Guidebook rule numbers (such as PAGE-15) given to two different rules.
4. **Test:** run `dotnet test` and the page tests (commands in `CLAUDE.md`), and the Apple TV tests if the branch or what `main` brings changes `GamesLane.tvOS/`. If a test fails, run it on the branch before the merge too, to tell whether the merge caused it. Fix what the merge broke when the fix is clear, in the merge commit; keep to that, with no other changes. Otherwise do not push; note the failure.
5. **Push:** `git push origin HEAD:<branch>`. If it is refused because the branch has moved, fetch and start this pull request again.
6. **Clean up:** `git worktree remove --force <folder>`, whatever the result.

Never run the server or `dotnet ef database update` with the user's connection string: the server applies migrations when it starts. For `dotnet ef`, set `ASPNETCORE_ENVIRONMENT=Review` and a `ConnectionStrings__GamesLane` that leads nowhere, such as `Host=127.0.0.1;Port=1;Database=none;Username=x;Password=x`.

## 4. Report

- A table with each open pull request and its result: updated (with the new commit), already current, skipped, or needs the user.
- For each conflict resolved or test fixed, what was done. For each one that needs the user, the files or tests and the decision to make.
- Which tests ran. A local branch that is now behind GitHub, if the user has it checked out.
