# Security policy

## Reporting a problem

Please don't report security problems in a public issue or Discussion. Report them privately through GitHub:
[report a vulnerability](https://github.com/MrHinsh/GameKnights/security/advisories/new).

Say what you found, how to reproduce it, and what it could expose. You'll get a reply within a week, and we'll tell
you when it's fixed and credit you if you'd like.

## What's in scope

- The app's code in this repository: its screens, API, MCP server and workers.
- How a deployment is set up by `Setup-Environment.ps1` and `Build.ps1`.

Each club runs its own copy. A problem in one club's hosting, rather than in this code, belongs with that club.

## Supported versions

Only the latest version on `main` is supported. Clubs should update by deploying again; the footer of every page
shows the version a site is running.
