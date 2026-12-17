# infra

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `infra/`, with `Setup-Environment.ps1` and `Build.ps1` in the repository root. Steps for a club are in
[docs/environment-setup.md](../../environment-setup.md) and the [self-hosting guide](../../guides/self-hosting.md).

## What it owns today

Everything that creates and updates a deployment: one club's Azure resources and its Auth0 tenant settings.

| File | What it does |
| --- | --- |
| `infra/vault.bicep` | The deployment's Key Vault, created first, and the deployer's right to write secrets |
| `infra/main.bicep` | Log Analytics workspace, Application Insights, the storage account with its `backups` container, the App Service plan (B1) and web app, diagnostics, and the web app's rights to read the vault's secrets and write backups |
| `infra/Auth0.ps1` | The Auth0 application, its sign-in and sign-out addresses, the sign-in methods and the sign-in page's branding |
| `infra/environments/<name>.json` | One deployment's public names only: name, resource group, Key Vault, region, application name. `example.json` is the starting point |
| `Setup-Environment.ps1` | Creates, updates or checks all of the above for one environment |
| `Build.ps1` | The one script developers and CI run. Targets: Setup, Restore, Build, Test, IntegrationTest, E2E, Package, Plan, Deploy, Smoke, Run, Perf, Version |

## Behaviour

- **One command.** `./Setup-Environment.ps1 -Environment <name>` creates or updates; `-WhatIf` shows what would
  change; `-Validate` fails if anything is wrong. `./Build.ps1 -Target Deploy -Environment <name>` runs setup and
  then deploys; `-Target Plan` runs it with `-WhatIf`; `-Target Smoke` validates and checks health.
- **Order:** Key Vault, then keys (any missing are asked for and stored in the vault), then Azure, then Auth0,
  then app settings, then the first-organiser link.
- **No SQL server.** The club's database is a SQLite file in the web app's persistent home folder,
  `/home/data/club.db`.
- **Secrets stay out of the repository.** Environment files hold public names only. Domains, client ids and keys
  live in the deployment's Key Vault; setup asks for each one missing or reads it from the git-ignored
  `private/<name>.secrets.json`. The Azure subscription is never stored.
- **Sign-in methods:** emailed one-time code, Google and Microsoft on; passwords off. Setup also matches the
  sign-in page's colours and logo to the club's theme.
- **Backups** go to the `backups` blob container through the web app's managed identity; no key or connection
  string is stored. Without blob settings (local runs, tests) they go to a folder beside the database.
- **The first-organiser link:** a one-time setup token is made when there is none, kept in the vault, and the link
  is printed.
- **A deploy loads no club data** and never replaces the site's database.
- **Non-interactive runs** (CI) never ask; a missing key is reported and setup carries on.
- **Versions:** GitVersion gives every commit a version, stamped on every build.
- **CI:** `.github/workflows/ci.yml`.
- **Containers** run through WSL Containers, never Docker Desktop.

## Related

- [Architecture](../architecture.md): Technology.
- Design history: [docs/archive/design.md](../../archive/design.md) (Running a deployment; Technology choices:
  Infrastructure as code, Deploying a club).
