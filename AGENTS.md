# KilnParty development

## Testing

- Enshrouded cannot run in the development VM. Do not launch the game or run live client or multiplayer tests in this environment.
- Run available offline checks for compilation, the manifest, automated tests, assets, packaging, and Git diffs.
- Report game behavior as "Pending manual in-game testing." The user tests outside the VM. Offline-validated development and publication can proceed.

## Versioning

- Current development baseline is the official live Kiln 0.2.0-dev.33.11 SDK and mod API 0.2.66. Matching local API and skill documentation lives under .kilnparty-tools/mdk-0.2.0-dev.33.11/reference. Read bundled assets through Context.Files so .kiln packages and folder installs work.

- Check the local version and published releases before incrementing the version for each completed change batch. Use a patch increment by default and preserve the pinned Kiln runtime and mod API.
- Synchronize the project, generated assembly and manifest, F9 display, package name, release metadata, and documentation. Record the update under Unreleased in CHANGELOG.md, build, and package it.
- Never reuse a published version or increment a version solely to publish it.

## GitHub

- Keep changes local unless the user approves publication. After validation, ask "Would you like me to commit, push, and publish version X.X.X to GitHub?"
- When approved, commit and push to the existing repository. Use gh to create a new prerelease, attach the ZIP, SHA-256 checksum, and kiln-release.json, then verify the uploaded assets and provide the download link.
- Never overwrite an existing release. Summarize the versions, changes, offline validation, known limitations, package location, and publication status.
