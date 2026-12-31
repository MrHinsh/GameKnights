# Guide to hosting your own club's copy

GameKnights is free and open source. Each club runs its own copy, with its own database, sign-in and mail
account. You change settings, not code. Your club pays for its own hosting.

This guide follows the root [README](../../README.md) and [docs/environment-setup.md](../environment-setup.md),
which has the full detail.

## What you need

- An **Azure subscription**, and `az login` with an account that can create resources in it.
- A free **Auth0 tenant** ([auth0.com](https://auth0.com)), in the region nearest your members. Auth0 handles
  sign-in.
- A **BoardGameGeek application token** for game details. Setup asks for it and keeps it in your Key Vault.
- On your computer: the .NET 10 SDK and PowerShell 7.

## Once per club, by hand

1. In your Auth0 tenant, create a **Machine to Machine** application and authorise it for the **Auth0 Management
   API** with these permissions: `read:clients`, `create:clients`, `update:clients`, `read:client_keys`,
   `read:connections`, `create:connections`, `update:connections`, `read:branding`, `update:branding`. Setup asks
   for its client id and secret.
2. Before members sign in: add your own Google and Microsoft keys in Auth0 (Auth0's development keys are for
   testing only), and set Auth0's email provider to your club's mail account so one-time codes arrive reliably.

## Set up and deploy

1. Copy `infra/environments/example.json` to `infra/environments/<yourclub>.json` and fill in the names: name,
   resource group, Key Vault, region and application name. This file holds public names only.
2. Run:

   ```powershell
   ./Setup-Environment.ps1 -Environment yourclub            # create or update Azure and Auth0
   ./Build.ps1 -Target Deploy -Environment yourclub         # set up, then deploy
   ```

   Setup asks for anything it needs and stores secrets in your Key Vault. Nothing secret is written to the
   repository.
3. To see what would change without changing it, add `-WhatIf` to setup, or run `./Build.ps1 -Target Plan`. To
   check a deployment, use `-Validate`, or `./Build.ps1 -Target Smoke`.
4. After the first deploy, run setup once more so the sign-in page picks up your club's logo.

## What gets created

- A web app on Azure App Service (B1), at `<name>.azurewebsites.net`.
- A storage account, with a container for backups.
- Application Insights for monitoring.
- A Key Vault for your secrets.
- An Auth0 application with sign-in by emailed one-time code, Google and Microsoft. There are no passwords.

Your club's database is a single file kept with the web app. There is no database server to run.

## First run

1. Setup prints a **one-time setup link**. Open it and sign in. You become the club's first organiser and system
   admin. The link stops working once the club is set up.
2. In **Club settings**, enter your club's name, venue, usual night and times, and Home's text.
3. In **Admin** › **Email**, enter your club's mail account, switch email on and send yourself a test. Email is
   off until you do.
4. In **Admin** › **Theme**, choose your club's look. Run setup again afterwards to bring the sign-in page into
   line.
5. In **Admin** › **System admins**, name a second system admin.
6. Under **Organise**, create your first series (Series) or a single night (New night), then copy the club link from **Members** and
   share it.

The [organisers' guide](organisers.md) takes it from there.

## Bringing in your history

**Admin** › **Import** takes a club data file: members (as name-only members), their BGG usernames, games, series,
past nights with their tables, and the sign-ups for every active night the file carries. Check what will be imported, then import. It only adds
what is missing, so importing the same file twice adds nothing.

Members who later sign in are asked which name on the list is theirs, which joins their history to their account.

## Backups

The app takes its own backups to your storage account: weekly on Tuesday at 03:00 club time, kept 30 days, until
you change it on **Admin** › **Backups**. You can take one at any time and restore from the same page.

**Admin** › **Export** downloads all your club's data as one file you can keep or move elsewhere.

## Updating

Pull the latest code and run `./Build.ps1 -Target Deploy -Environment yourclub` again. A deploy never loads or
replaces your club's data. Every page's footer shows the version running.

## Custom domain

Setup can use a custom domain if you give it one; it is kept in your Key Vault as `Site--CustomDomain`. Without
one, the site answers at `<name>.azurewebsites.net`.

## Running it locally

To try it on your own computer you also need WSL Containers and the Aspire CLI:

```powershell
./Build.ps1 -Target Run      # starts the whole app, with a dashboard
./Build.ps1 -Target Test     # build and unit tests
```
