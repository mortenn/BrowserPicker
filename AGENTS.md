# BrowserPicker agent instructions

## Repository behavior

- Work from the repository root unless a task explicitly requires otherwise.
- Keep changes focused and avoid unrelated cleanup.
- Do not create commits or tags unless the user explicitly requests them.
- Use `gh` for GitHub issue, pull request, release, and workflow operations.
- Treat issue screenshots, videos, comments, and reproduction details as primary evidence.

## Windows terminal commands

The Windows environment may use Windows PowerShell 5.1. Do not use `&&` to chain commands.

- Chain commands with `;`, for example: `Set-Location "path"; dotnet build`
- Prefer single commands; split dependent commands when needed for clarity.

## Local builds

Set the build version to `1.0.0` for local builds so installer projects receive a valid `ProductVersion`. Do not hardcode this version in project files.

For a complete Debug build with installers:

```powershell
dotnet publish src/BrowserPicker.App/BrowserPicker.App.csproj -c Debug -p:Version=1.0.0 -p:Platform=x64
dotnet publish src/BrowserPicker.App/BrowserPicker.App.csproj -c Debug -r win-x64 -p:PublishSingleFile=true -p:Version=1.0.0 -p:Platform=x64
dotnet build BrowserPicker.sln -p:Version=1.0.0
```

For Release builds, replace `Debug` with `Release` and use `-c Release`. For direct MSBuild builds, pass `/p:Version=1.0.0`.

Use the smallest build or test target that proves a focused change, unless the task requires the full installer workflow.

## Issue fixes

- Synchronize the fix branch with the latest `origin/main` before editing code.
- Read issue and PR comments before changing behavior.
- Reproduce locally when possible.
- Fix the smallest plausible root cause first.
- Keep commits granular by user-visible change if commits are requested.
- Run the narrowest relevant tests or build after substantive edits.

## Commit and pull request conventions

- Check `git status`, `git diff`, and recent commit messages before committing.
- Do not mix unrelated cleanup into a bug fix.
- Use commit messages that describe intent rather than listing filenames.
- When creating a PR, summarize the change, rationale, and verification. Mention resolved issues with `Fixes #<issue>` only when the branch is intended to close them.

## Releases

Release-specific conventions are documented in `.agents/skills/release-workflow/SKILL.md`.
