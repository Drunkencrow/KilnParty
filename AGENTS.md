# KilnParty development

## Testing

- Enshrouded cannot run in the development VM. Do not launch the game or run live client or multiplayer tests in this environment.
- Run available offline checks for compilation, the manifest, automated tests, assets, packaging, and Git diffs.
- Report game behavior as "Pending manual in-game testing." The user tests outside the VM. Offline-validated development and publication can proceed.

## Versioning

- Current development baseline is the official live Kiln 0.2.0-dev.33.11 SDK and mod API 0.2.66. Shared API and skill documentation lives under ../.agents/skills/kiln-modding/references (filter by version and verify against .kilnparty-tools/packages/kiln.api/0.2.0-dev.33.11). Read bundled assets through Context.Files so .kiln packages and folder installs work.

- Check the local version and published releases before incrementing the version for each completed change batch. Use a patch increment by default and preserve the pinned Kiln runtime and mod API.
- Synchronize the project, generated assembly and manifest, F9 display, package name, release metadata, and documentation. Record the update under Unreleased in CHANGELOG.md, build, and package it.
- Never reuse a published version or increment a version solely to publish it.

## GitHub

- Keep changes local unless the user approves publication. After validation, ask "Would you like me to commit, push, and publish version X.X.X to GitHub?"
- When approved, commit and push to the existing repository. Use gh to create a new prerelease, attach the ZIP, SHA-256 checksum, and kiln-release.json, then verify the uploaded assets and provide the download link.
- Never overwrite an existing release. Summarize the versions, changes, offline validation, known limitations, package location, and publication status.

## Local layout

- Read ../AGENTS.md first. Load kiln-modding and use ponytail@ponytail for reviews. Report missing instructions or skills.
- KilnParty.csproj lives at the repository root. Verify repository boundaries before Git operations. Preserve local files, dedicated servers, player settings and gameplay. Validate authority on the server.
- Increment for every implemented mod batch including unpublished work. Skip read-only reviews and workspace-only configuration. Never commit, push, tag or publish without explicit authorization for that action.
- Run Build.ps1 for isolated packaging and offline tests. Preserve Outputs and all .kilnparty-tools snapshots. Do not deploy to the empty server placeholder.
