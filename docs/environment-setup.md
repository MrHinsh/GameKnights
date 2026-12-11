# Setting up a club's environment (Azure and Auth0)

Each club that hosts its own copy of the app has its own Azure resources and its own Auth0 tenant.
One command creates, updates or checks both:

```powershell
./Setup-Environment.ps1 -Environment myclub             # create or update
./Setup-Environment.ps1 -Environment myclub -WhatIf     # show what would change
./Setup-Environment.ps1 -Environment myclub -Validate   # fail if anything is wrong
```

`./Build.ps1 -Target Deploy -Environment myclub` runs it and then deploys the app;
`-Target Plan` runs it with `-WhatIf`; `-Target Smoke` runs it with `-Validate` and checks health.

## What it does, in order

1. **Key Vault** first, so keys have somewhere to go.
2. **Keys**: any that are missing are asked for and stored in the vault. Nothing secret is ever
   written to the repository.
3. **Azure**: the web app on App Service B1, storage, Application Insights. The club's database is
   a SQLite file in the web app's persistent home folder, `/home/data/club.db`.
4. **Auth0**: the application, its sign-in and sign-out addresses, and the sign-in methods
   (FR-005): emailed one-time code, Google and Microsoft on; passwords off.
   It also checks the sign-in page's **branding** against the club's theme: it reads which theme
   the live site uses (`/api/club/look`), takes that theme's colours and logo from its
   `theme.json` (`src/Hosts/GameKnights.Web/wwwroot/themes/<theme>/`), and sets the sign-in page's
   primary colour, page background and logo to match. The logo is set only once the site serves
   it, so on a first deployment: deploy, then run setup again. When the organiser changes the
   club's theme, run setup again to bring the sign-in page into line.
5. **App settings**: the Auth0 application's keys go into the vault,
   where the web app reads them.
6. **The first-organiser link**: a one-time setup token is made when there is none, kept in the
   vault, and the link is printed.

With `-NonInteractive` (as CI runs it) setup never asks. A key that someone must give and that is
not there yet, such as the optional `Site--CustomDomain`, is reported as missing and setup carries
on, instead of stopping.

## Settings

`infra/environments/<name>.json` holds one deployment's public names only: its name, resource
group, Key Vault, region and application name. It is committed, so nothing private goes in it.
Everything else (the custom domain, the Auth0 tenant and client ids, keys) lives in the
deployment's Key Vault: setup asks for each one that is missing, or reads it from the git-ignored
`private/<name>.secrets.json` (or `-SecretsFile`). Copy `infra/environments/example.json` to
start. Blank names are asked for on the first run and saved. (Corrected 2026-12-09 from
`Setup-Environment.ps1` and the committed files: this said the file was ignored by git and held
the custom domain and the Auth0 tenant.) The Azure subscription is never stored: setup uses the one `az` is signed
in to (or `-Subscription`) and asks you to confirm it. Email is off until the club's organiser sets
up SMTP in the app.

## Backups

The site keeps the club's backups (T195, T213) in the `backups` container, named by the app setting `Database__BackupContainer` on the storage account at `Storage__BlobEndpoint`; `infra/main.bicep` sets both (public names, not secrets) and gives the site's managed identity Storage Blob Data Contributor on that container, so no key or connection string is stored anywhere and Key Vault needs no new secret. Without those two settings (local runs, tests) backups go to a folder next to the SQLite file, `club.db.backups`, or to `Backups__Folder`.

## Names

Inside each resource group, `<name>` is the deployment and `<x>` is `uniqueString(resourceGroup().id)`:
web app `<name>` (so `<name>.azurewebsites.net`), plan `<name>-plan`, blob container `backups`, Key Vault and storage
`<name without dashes>kv<x>` and `<name without dashes>st<x>` (cut to 24 characters),
`<name>-logs`, `<name>-insights`, deployment records `<name>-vault` and `<name>-main`, tags
`app=board-game-club` and `deployment=<name>`. Vault secrets: `Site--CustomDomain`,
`Auth0--Domain`, `Auth0--ManagementClientId`, `Auth0--ManagementClientSecret`, `Bgg--Token`,
`Auth0--ClientId`, `Auth0--ClientSecret` and `Organiser--SetupToken` (corrected 2026-12-09 from
`Setup-Environment.ps1`: `Sql--AdminPassword` and `ConnectionStrings--club` were listed here from
before the database became a SQLite file, and setup no longer makes them). The Auth0 application is named in the settings, with `/signin-oidc` and
`/signout-callback-oidc`.

## The steps that stay manual, once per club

1. **An Azure subscription**, and `az login` with an account that can create resources in it.
2. **An Auth0 tenant** on the Free plan ([auth0.com](https://auth0.com)), in the region nearest
   the members (EU for UK clubs).
3. **Management access for the script**, in that tenant: **Applications → Applications → Create
   Application → Machine to Machine**, authorise it for the **Auth0 Management API** with these
   permissions: `read:clients`, `create:clients`, `update:clients`, `read:client_keys`,
   `read:connections`, `create:connections`, `update:connections`, `read:branding`,
   `update:branding` (the last two are for the sign-in page's branding; without them setup reports
   the branding as unknown and changes nothing).
   The script asks for its client id (saved in the settings file) and client secret (stored in
   the vault).
4. **Before members sign in**: your own Google and Microsoft keys (Auth0's development keys are for
   testing only), and **Branding → Email Provider → SMTP** in Auth0, using the club's SMTP account,
   so one-time codes are sent reliably.
