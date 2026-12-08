# Setting up a club's environment (Azure and Auth0)

Each club that hosts its own copy of the app has its own Azure resources and its own Auth0 tenant.
One command creates, updates or checks both:

```powershell
./Setup-Environment.ps1 -Environment ssbg             # create or update
./Setup-Environment.ps1 -Environment ssbg -WhatIf     # show what would change
./Setup-Environment.ps1 -Environment ssbg -Validate   # fail if anything is wrong
```

`./Build.ps1 -Target Deploy -Environment ssbg` runs it and then deploys the app;
`-Target Plan` runs it with `-WhatIf`; `-Target Smoke` runs it with `-Validate` and checks health.

## What it does, in order

1. **Key Vault** first, so keys have somewhere to go.
2. **Keys**: any that are missing are asked for and stored in the vault (the database password
   is generated). Nothing secret is ever written to the repository.
3. **Azure**: the web app on App Service B1, Azure SQL (free offer), storage, Application Insights.
4. **Auth0**: the application, its sign-in and sign-out addresses, and the sign-in methods
   (FR-005): emailed one-time code, Google and Microsoft on; passwords off.
5. **App settings**: the Auth0 application's keys and the database connection go into the vault,
   where the web app reads them.

## Settings

`infra/environments/<name>.json` holds the club's settings: Azure subscription, resource group and
region, optional custom domain, and the Auth0 tenant. Email is off until the club's organiser sets
up SMTP in the app. Blank values are asked
for on the first run and saved. For a new club, copy `ssbg.json` and change the name.

## Names (approved by Martin, 2026-12-08)

Two deployments, in one subscription:

| Deployment | Resource group | Web address |
|---|---|---|
| `ssbg` | `ssbg` | ssbg.azurewebsites.net |
| `ssbg-sandbox` | `ssbg-sandbox` | ssbg-sandbox.azurewebsites.net |

Inside each group, `<name>` is the deployment and `<x>` is `uniqueString(resourceGroup().id)`:
web app `<name>`, plan `<name>-plan`, SQL server `<name>-sql-<x>`, database `club`, SQL login
`clubadmin`, firewall rule `AllowAzureServices`, Key Vault and storage `<name without dashes>kv<x>`
and `<name without dashes>st<x>` (cut to 24 characters), `<name>-logs`, `<name>-insights`,
deployment records `<name>-vault` and `<name>-main`, tags `app=board-game-club` and
`deployment=<name>`. Vault secrets: `Sql--AdminPassword`, `Auth0--ManagementClientSecret`,
`Bgg--Token`, `Auth0--ClientId`, `Auth0--ClientSecret`,
`ConnectionStrings--club`. Auth0 application `South Side Board Games`, with `/signin-oidc` and
`/signout-callback-oidc`. Any new or changed name needs Martin's approval first.

## The steps that stay manual, once per club

1. **An Azure subscription**, and `az login` with an account that can create resources in it.
2. **An Auth0 tenant** on the Free plan ([auth0.com](https://auth0.com)), in the region nearest
   the members (EU for UK clubs).
3. **Management access for the script**, in that tenant: **Applications → Applications → Create
   Application → Machine to Machine**, authorise it for the **Auth0 Management API** with these
   permissions: `read:clients`, `create:clients`, `update:clients`, `read:client_keys`,
   `read:connections`, `create:connections`, `update:connections`.
   The script asks for its client id (saved in the settings file) and client secret (stored in
   the vault).
4. **Before members sign in**: your own Google and Microsoft keys (Auth0's development keys are for
   testing only), and **Branding → Email Provider → SMTP** in Auth0, using the club's SMTP account,
   so one-time codes are sent reliably.
