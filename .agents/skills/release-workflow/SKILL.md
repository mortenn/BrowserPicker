---
name: release-workflow
description: Prepare and finalize BrowserPicker releases using the repository release process.
---

# Release workflow

## Use this workflow when

- Creating a new BrowserPicker version tag.
- Monitoring a release build.
- Writing release notes or summarizing changes since a tag.
- Updating a GitHub draft release.

## Core expectations

- Cut releases from `main`, not from feature or fix branches.
- Refresh local refs from `origin` before deciding what `main` points to.
- Never publish a BrowserPicker release unless the user explicitly asks; normally stop after updating the draft.
- Use `gh` for release, pull request, issue, and workflow operations.
- Base release notes on actual commits and diffs since the previous tag.
- Mention resolved issues only when merged PR metadata explicitly closes them.
- Do not describe a new feature as "improved" when it did not exist previously.

## Standard flow

1. Confirm the version number and switch to `main`.
2. Run `git fetch origin`.
3. Fast-forward local `main` to `origin/main`.
4. Verify local `main` matches `origin/main`.
5. Check whether `vX.Y.Z` exists locally and remotely.
6. Create and push an annotated or lightweight tag only if it does not exist and `main` is in the intended state.
7. Monitor the workflow triggered by the tag with `gh`.
8. Review commits and diffs against the previous released tag.
9. Review merged PR metadata and collect explicitly closed issue numbers.
10. Write release notes.
11. Update the existing GitHub draft release and leave it unpublished.

## Changelog collection

Use the previous release tag as the baseline:

```powershell
git log --oneline v3.0.0..v3.0.1
git diff --stat v3.0.0..v3.0.1
```

Collect notable fixes, new features, configuration or packaging changes, documentation or schema changes, and verified resolved issue numbers.

## Release notes style

Prefer grouped sections such as Highlights, Resolved issues, and Included pull requests.

- Use concrete wording: `Fixed theme colors in the defaults grid`.
- Do not use vague wording such as `Improved defaults UI`.
- Split one PR containing several visible fixes into separate bullets.
- Distinguish added, fixed, changed, and polished behavior.
- Keep bullets short and front-loaded.
- Keep the compare link at the bottom when helpful.

## GitHub release update

- Use `gh release view` to inspect an existing draft.
- Use `gh release edit` to replace or refine the body.
- Do not publish the draft, mark it latest, or create duplicates.
- Keep a checked-in release-notes document aligned only when the user requests it.

## Output expectations

- Be concrete about what shipped.
- Mention resolved issues by verified number.
- If build or wording evidence is uncertain, say so rather than guessing.
