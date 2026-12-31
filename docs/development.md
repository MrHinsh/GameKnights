# Developing GameKnights

How to run, test and version GameKnights on your own computer, and how a test site gets its data. To host a
club's copy, see the [self-hosting guide](guides/self-hosting.md); for how the code is laid out, see
[src/README.md](../src/README.md).

## Run it locally

Prerequisites: .NET 10 SDK, PowerShell 7, WSL Containers (WSL 3.0.4 or later) with the Aspire CLI 17 or later, and
Playwright's Chromium for the end-to-end tests.

```powershell
./Build.ps1 -Target Run      # starts the whole app with Aspire, with a dashboard
./Build.ps1 -Target Test     # restore, build and unit tests
./Build.ps1 -Target E2E      # everything up to the end-to-end tests
```

See [docs/archive/001-first-slice/quickstart.md](archive/001-first-slice/quickstart.md) for a walkthrough.

You don't need Azure or Auth0 to run it locally: a local run uses a development sign-in instead, and its database
is a local file. Under `-Target Run`, email goes to a local mail catcher in the Aspire dashboard rather than to
anyone.

### Signing in locally

Open `/dev/sign-in` (the **Sign in** link goes there). It stands in for Auth0:

- **Sample members** lists the club's account holders; click one to sign in as them. The first is an organiser
  and system admin, so you can reach Organise and Admin.
- **Someone new** signs in with any email and name, as if its one-time code had been entered, to try the app as a
  new account, which is not a member until it uses the club link.

### The club's data

A local run starts with a club already set up, so there is something to look at:

- **Sample** (the default): a small club with a couple of nights, for quick checks.
- **Sheet**: the anonymised scenario from `tests/assets/senario-democracy-01.json`, a real club's history with
  made-up names: about 50 past nights and a current night with 43 people and their votes. Start it with
  `./Build.ps1 -Target Run` after setting `SeedClub=Sheet` for the AppHost, or set `Seed__Club=Sheet` and
  `Seed__SheetFile` when running `src/Hosts/GameKnights.Host` on its own.

The club link, which members use to sign up without an account, is printed in the log at start-up:
`Development: the club link is /n/…`.

## Test accounts for a scenario (test data only)

A scenario seed (`Seed:Club` = `Sheet`) can hand scenario people to testers. The mapping lives in the git-ignored
`private/test-accounts.json`, keyed by the scenario person's name; copy
[private/test-accounts.example.json](../private/test-accounts.example.json) to start. An entry with `sub` makes that
person the tester's account at seed time; an entry with only `email` links on the tester's first sign-in whose
email Auth0 reports as verified (an unverified email never links). After linking, the account follows its sign-in
subject. `role` is a string or an array (`organiser`, `member`, `systemAdmin`). A key that is not a person in the
scenario stops the seed with an error naming the key. Locally the seed reads the file through
`Seed:TestAccountsFile`; a deployed test site reads the same JSON from the `Seed:TestAccounts` setting, a Key Vault
reference to the secret `Seed--TestAccounts` (see below). No emails or subjects go in the repository. With neither
setting, nothing is linked; it never runs for a real club, and there is no screen for it.

Scenario people's BGG usernames live in the git-ignored `private/test-bgg-usernames.json`, a map from the scenario
person's name to a BGG username: `{ "Person name": "bgg-username" }`. On every Sheet seed (a re-seed included) each
listed person gets that username and a queued collection sync, as if they had set it on My account (J30); unlisted
people get none, and a missing file gives nobody one without an error. The AppHost passes the file as
`Seed:BggUsernamesFile`. Usernames never go in `tests/assets` or anywhere tracked.

## How a test site gets its data

A deploy loads no club data and never replaces the site's database. Its data comes in through the app's own import,
on the site's existing database, with the testers' links and BGG usernames added from Key Vault:

1. Deploy (`./Build.ps1 -Target Deploy -Environment <env>`), and wait until `/health` answers 200.
2. A system admin merges the anonymised scenario, `tests/assets/senario-democracy-01.json`, on Admin › Import:
   preview, then import. The `import_club_data` MCP tool and `POST /api/import` do the same.
3. The testers' account links and the scenario people's BGG usernames. For an environment whose settings file
   (`infra/environments/<env>.json`) has `"testSite": true`, Deploy (through `Setup-Environment.ps1`) copies
   `private/test-accounts.json` and `private/test-bgg-usernames.json`, when they are in the folder it runs from,
   into the vault as `Seed--TestAccounts` and `Seed--BggUsernames`, and gives the site the settings
   `Seed__TestAccounts` and `Seed__BggUsernames` as Key Vault references. On every start the site adds them to the
   people it already has: a scenario person is set aside for their tester unless already linked or already an
   account, and gets their BGG username (and a queued collection sync) unless they have one. It only adds, so a
   restart changes nothing, and a name the club doesn't hold is skipped; the log gives counts only, never names or
   emails. Import the scenario first, then restart the site (or deploy again) so the people are there to match.

The import is a merge: it only adds what is missing (people, games, series, past nights and their tables,
nominations and ballots, every active night in the file) and never changes or removes anything already on the site. People are
matched by name ignoring case, spacing and accents, so a name the site already holds is never added twice.
Importing the same file again adds nothing.

The scenario itself comes from the club's sheets; see [tools/club-import/README.md](../tools/club-import/README.md),
which also covers going live with a club's real data.

## Versions

[GitVersion](https://gitversion.net) (a local dotnet tool in `dotnet-tools.json`, set up in `GitVersion.yml`) gives
every commit a version. The repository is trunk-based: each commit on `main` bumps the patch, so every build of
`main` has its own, higher version; a short branch gets a pre-release label. Tag a commit `vX.Y.Z` on `main` to move
the base version on.

`Build.ps1` works the version out once at the start of a run and stamps it on every `dotnet build`, `test` and
`publish` (`Version`, `AssemblyVersion`, `FileVersion`, and `InformationalVersion` as `<semver>+<short sha>`). It
shows in:

- the footer of every page, e.g. `v0.0.336 (ce8ce9f)`;
- the `X-App-Version` header on every response, `/health` included (`-Target Smoke` prints it, waiting while a
  fresh start still answers 503 as it readies the database; see `src/Hosts/README.md`);
- the MCP server's reported version;
- the packages: `artifacts/app-image-<semver>.tar.gz` (container tag `<semver>`), `artifacts/app-<semver>.zip` for
  the App Service deploy, and `version.txt` inside the published app.

A build from a `git archive` export has no `.git` folder, so give it the version, worked out first in the real
repository:

```powershell
$v = ./Build.ps1 -Target Version                         # e.g. 0.0.336+ce8ce9f
./Build.ps1 -Target Deploy -Environment myclub -Version $v   # in the export; or set $env:GAMEKNIGHTS_VERSION
```

With neither `-Version`, `GAMEKNIGHTS_VERSION` nor git, the version is `0.0.0-local`, as it is for a build from an
IDE.
