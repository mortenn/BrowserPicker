---
name: issue-fix-workflow
description: Investigate and fix BrowserPicker GitHub issues using the repository workflow.
---

# Issue fix workflow

## Use this workflow when

- Working on a numbered GitHub issue or pull request comment.
- Inspecting screenshots or videos from an issue.
- Verifying a bug fix.
- Creating granular commits or a PR linked to an issue.

## Investigation

1. Ensure the working branch is based on the latest `origin/main`.
2. Read the issue and comments with `gh`, extracting:
   - Expected behavior.
   - Actual behavior.
   - Reproduction notes.
   - Linked media or maintainer context.
3. Inspect the relevant code paths.
4. Reproduce the issue locally when possible.
5. Prefer precise reproduction data already supplied by the user over assumptions.
6. Fix the smallest plausible root cause first.

## Verification

- Build touched application code with `-p:Version=1.0.0` unless a narrower project build is more appropriate.
- Prefer the smallest build or test that proves the change.
- Treat successful verification in Visual Studio or debug mode as meaningful evidence.
- Lint or format touched files after substantive edits.

## Commit workflow

When commits are explicitly requested:

1. Check `git status`, `git diff`, and recent commit messages.
2. Group changes by user-visible fix rather than by file.
3. Keep commits narrow:
   - One bug fix.
   - One UI polish follow-up.
   - One documentation or configuration update.
4. Do not include unrelated or ad hoc files.
5. Use commit messages that explain intent, not file lists.
6. Run csharpier and xamlstyler to ensure the commit is ready to merge.
7. Do not change csharpier or xamlstyler settings to make validation pass.

## Pull request workflow

When a PR is explicitly requested:

1. Push the current branch.
2. Create or update the PR with `gh`.
3. Use `Fixes #<issue>` in the PR body when the branch should close the issue.
4. Summarize what changed, why it changed, and how it was verified.

## BrowserPicker conventions

- Local application builds use `-p:Version=1.0.0`.
- Prefer granular history over oversized commits.
- Separate designer-only changes from runtime changes mentally, and where practical in commits.
- Compare against the last known-good commit range when a refactor appears to introduce a regression.

## Output expectations

- Be concise.
- Lead with findings or the fix.
- State exactly what evidence is missing if a result remains uncertain.
