# GameKnights

A web app that runs a board game club's game nights from end to end. Built first for South Side Board Games (SSBG) in Glasgow, about 50 people a week, and open source so any club can run its own copy.

## Scope and status

- **Built:** described by system in [docs/specs/](docs/specs/README.md), with guides for each audience in [docs/guides/](docs/guides/README.md).
- **Not built yet:** [Feature issues](https://github.com/MrHinsh/GameKnights/issues?q=type%3AFeature), with [Bugs](https://github.com/MrHinsh/GameKnights/issues?q=type%3ABug) and [Product Backlog Items](https://github.com/MrHinsh/GameKnights/issues?q=type%3A%22Product%20Backlog%20Item%22) for what is built but wrong or still to finish. Features are sliced into work when they are pulled.
- **How work is done:** every change is an item that moves through the workflow in `.specify/memory/workflow.json`, checked against the [constitution's principles](.specify/memory/constitution.md#core-principles); no page is built until its design is approved, and nothing merges until its tests pass and its features have been checked on phone and desktop.
- **History:** the first slice's spec, plan, tasks and decisions are kept in [docs/archive/](docs/archive/README.md).

## Why

Today the club runs each week from a shared Google Sheet: members type their name to register, hosts add the games they'll bring, everyone votes, and an organiser spends Thursday evening seating about 50 people by hand from vote columns and comments.

GameKnights keeps what works about the sheet (anyone can take part from one link with just a name, no account) and takes away the hard part. The aim: everyone gets a seat at a game they chose, and the organiser spends minutes on it, not an evening.

It follows fifteen principles, set in the [constitution](.specify/memory/constitution.md#core-principles), led by: no harder than the sheet; fixed rules, not AI, decide who plays and where; organisers always have the final say; keep personal data small; name the code after the club's work.

## Documentation

- [docs/specs/](docs/specs/README.md): how the built product works, by system.
- [docs/guides/](docs/guides/README.md): guides for members, hosts, organisers and clubs running their own copy.
- [Feature issues](https://github.com/MrHinsh/GameKnights/issues?q=type%3AFeature): what is not built yet. Work moves through the workflow in `.specify/memory/workflow.json`.
- [docs/archive/design.md](docs/archive/design.md): the original design, kept for reference; it is no longer maintained.

## What it does

The [Slice 1 reconciliation](docs/archive/001-first-slice/reconciliation.md) records the latest approved
baseline, outstanding decisions and the distinction between implementation and acceptance.

- **Game nights**: one-off or recurring, with an optional capacity limit, reserves and cancellations. A club can turn on a Maybe answer, so people say Going, Maybe or Can't make it (off by default), and a night can have a standing open table, with no host or game, for drop-ins *(both later)*.
- **Selection**: hosts are chosen, they offer games, and players vote, using a selection mode such as Democracy or, later, Sortition.
- **Table building**: the organiser builds the tables by hand or from a draft (Borda, STV), seeing every game's points and everyone who voted for it, then publishes them.
- **Placement rules**: the organiser chooses rules about who may or should sit where, such as keeping two people apart or keeping newcomers off heavy games. They apply however the tables are built, and the organiser can override any of them on any seat. Decided 2026-12-10: they are renamed **Policies**, set on one page grouped by feature, as Club policies and Night and series policies that take the club's default but may differ (Policies is the current screen name). Decided 2026-12-10 (board 18): the club, series and night policies screens are all built now; a series or night inherits until changed, freezes when a night opens, and turns policies on or off and changes their settings in the club's order; tools `get_policies` and `set_policies` (scope club, series or night) and `set_table_teach` for a host's table.
- **Teaching**: each host says how their game is learned: "Watch a video" (the default), "Willing to teach" or "Must watch a video". It is a suggestion and is never enforced. When voting, a player can say "Needs a teach" or "Knows the game" for each game they list; it is optional and always their own choice, and hosts see how many of their likely players need a teach.
- **Games**: details from BoardGameGeek (BGG), a club library built by syncing members' BGG collections, with search, filters and each game's owners, made to cope with thousands of games, game requests and host suggestions.
- **For sale** *(later)*: anyone in the club can list a game they want to sell, with a price or "offers", its condition and a note. Members with a BGG username also get a link to their listings on BGG's marketplace. Buyers and sellers deal directly; the app takes no payment.
- **The club's look**: every page uses one layout and the club's theme (colours, fonts and logo), and the sign-in page is set to match.
- **Players**: a ranking of the offered games that suits each member, ratings and notes, and play history.
- **History**: club night history (every past night with its tables, and each table's game, host and players) and a yearly summary for the club and for each member, which the organiser publishes.
- **Messages**: email and web push at each step, plus ready-to-paste WhatsApp reminders.
- **No lock-in**: every night can be exported as CSV or a printable list and run on paper.
- **Audit trail**: organisers see who did what, when and how.
- **System admin** *(decided 2026-12-09 and 2026-12-10)*: an area separate from the organiser screens, holding Theme, Email setup, Import (the club's history, for example from its sign-up sheet), Export (the whole club's data) and Backup (see backups, take one now, restore). Built 2026-12-10 to boards 25 to 30: Theme, Email setup, Import, Export, Backups and System admins, each with its API operation and MCP tool. Import and Export require the system-admin role, whether or not the person is also an organiser (NM-38, approved 2026-12-11). Decided 2026-12-10: only system admins use it (whoever ran first run, plus people they name), through an "Admin" link in the header; the whole area is slice 1: Theme (`/admin/theme`), Email setup (`/admin/email`), System admins (`/admin/people`, where a system admin names or removes system admins; there is always at least one), and Import, Export and Backup (`/admin/import`, `/admin/export`, `/admin/backups`), so end-to-end test scenarios can be run. How often backups run and how long they are kept is a setting on the Backups page (SSBG: weekly on Tuesday, kept 30 days). Export is one JSON file in the club import file's shape; a restore is confirmed by typing the club's name and takes a backup first; backups are kept in blob storage (a folder locally), taken by a scheduled worker that also removes those past the kept period; the current implementation starts daily and keeps 30 days, but Q04 now requires weekly Tuesday03:00 in club time zone/30days; current daily behaviour remains a delivery gap. See [docs/archive/design.md](docs/archive/design.md#system-admin-area).
- **Navigation** *(layout C approved 2026-12-10, implemented; deployed acceptance tracked separately)*: a short header with Nights (the club's nights list, `/n/{link}`; for a signed-in member the app resolves the one club's current link, nothing stored on the account), Organise for organisers, Admin for system admins, and the person's name as a Me menu; a side menu inside Organise (Dashboard, Nights and series, Build tables, Members, Policies, Club settings, Audit trail) and inside Admin (Theme, Email, Import, Export, Backups, System admins); on a phone at most three bottom tabs (Nights, Organise, Me), with Admin under Me. People without a role don't see its items. The header's content sits in the page column, not at the window edges, and every page ends with a footer crediting BGG ("Powered by BGG", linked to boardgamegeek.com) and linking to the GameKnights repository. Like the sheet, the club link, Home (once the club link is known) and Nights open the current night directly when exactly one night is active, and the nights list when two or more are (a night is active from its Host call opening until it has happened; with none active, the list shows the next night first and when it opens). "Use with your AI assistant" is in no menu: it is reached only from the person's own account page, `/me` (decided 2026-12-10: `/me/ai-assistant`; Notifications at `/me/notifications`, was `/me/emails` and `/me/channels`; Past nights under Nights). See [docs/archive/design.md](docs/archive/design.md#information-architecture) and the [design board](docs/design-canvas/navigation/project/OptionC.dc.html).
- **Design boards**: every screen is built to its approved visual design board in [docs/design-canvas](docs/design-canvas/README.md), with the menus of [navigation layout C](docs/design-canvas/navigation/project/OptionC.dc.html); the later decisions listed in that README override the boards. [docs/archive/001-first-slice/plan.md](docs/archive/001-first-slice/plan.md) section 5 names each page's board; a page with no board is not built until Martin approves its design.

No account is needed to register, vote or host: the club has one link, the same every week until an organiser resets it, and anyone who has it can do all of that. Features that need one are shown but locked and marked "Login required". With an account, you can also use the club from an AI assistant: its MCP server at `https://<your site>/mcp` lets the assistant see nights, register, nominate, vote and find your table for you ("Use with your AI assistant" in your pages says how to connect). Organisers can change night entries to help members, but cannot open or change another member's personal settings, and every change is recorded.

## How it works

Each week a game night moves through four stages:

1. **Host selection**: who hosts (for example, volunteers).
2. **Game offering**: which games are put up (for example, each host offers up to 3).
3. **Participant choice**: players vote. Voting only collects ballots; nothing is counted yet.
4. **Table building**: the ballots are assessed to decide which games run and who sits where, together. The organiser adjusts the draft and clicks Publish, and everyone is told their table.

Each stage is an extension point with interchangeable strategies, listed below, so a club can run its nights its own way without code changes. Each deployment serves one club, with its own database.

It is a .NET 10 app (Blazor web front end, an MCP server for AI assistants, ASP.NET Core API, background workers) split into modules named after the club's work: Membership, GameNights, Selection, Seating, Library, Notifications and more. See [docs/archive/design.md](docs/archive/design.md) for the full design and [specs/](specs/) for the feature specifications.

## How to install

**Run it locally**

Prerequisites: .NET 10 SDK, PowerShell 7, WSL Containers (WSL 3.0.4 or later) with the Aspire CLI 17 or later, and Playwright's Chromium for the end-to-end tests.

```powershell
./Build.ps1 -Target Run      # starts the whole app with Aspire, with a dashboard
./Build.ps1 -Target Test     # restore, build and unit tests
./Build.ps1 -Target E2E      # everything up to the end-to-end tests
```

See [docs/archive/001-first-slice/quickstart.md](docs/archive/001-first-slice/quickstart.md) for a walkthrough.

**Test accounts for a scenario (test data only)**

A scenario seed (`Seed:Club` = `Sheet`) can hand scenario people to testers. The mapping lives in the
git-ignored `private/test-accounts.json`, keyed by the scenario person's name; copy
[private/test-accounts.example.json](private/test-accounts.example.json) to start. An entry with `sub` makes
that person the tester's account at seed time; an entry with only `email` links on the tester's first
sign-in whose email Auth0 reports as verified (an unverified email never links). After linking, the
account follows its sign-in subject. `role` is a string or an array (`organiser`, `member`,
`systemAdmin`). A key that is not a person in the scenario stops the seed with an error naming the key.
Locally the seed reads the file through `Seed:TestAccountsFile`; a deployed test site reads the same JSON
from the `Seed:TestAccounts` setting, a Key Vault reference to the secret `Seed--TestAccounts` (see How a
test site gets its data, below). No emails or subjects go in the repository. With neither setting, nothing is
linked; it never runs for a real club, and there is no screen for it.

Scenario people's BGG usernames live in the git-ignored `private/test-bgg-usernames.json`, a map from the
scenario person's name to a BGG username: `{ "Person name": "bgg-username" }`. On every Sheet seed (a re-seed
included) each listed person gets that username and a queued collection sync, as if they had set it on My
account (J30); unlisted people get none, and a missing file gives nobody one without an error. The AppHost
passes the file as `Seed:BggUsernamesFile`. Usernames never go in `tests/assets` or anywhere tracked.

**How a test site gets its data**

A deploy loads no club data and never replaces the site's database. Its data comes in through the app's own
import, on the site's existing database, with the testers' links and BGG usernames added from Key Vault:

1. Deploy (`./Build.ps1 -Target Deploy -Environment <env>`), and wait until `/health` answers 200.
2. A system admin merges the anonymised scenario, `tests/assets/senario-democracy-01.json`, on
   Admin › Import: preview, then import. The `import_club_data` MCP tool and `POST /api/import` do the same.
3. The testers' account links and the scenario people's BGG usernames. For an environment whose settings
   file (`infra/environments/<env>.json`) has `"testSite": true`, Deploy (through `Setup-Environment.ps1`)
   copies `private/test-accounts.json` and `private/test-bgg-usernames.json`, when they are in the folder it
   runs from, into the vault as `Seed--TestAccounts` and `Seed--BggUsernames`, and gives the site the settings
   `Seed__TestAccounts` and `Seed__BggUsernames` as Key Vault references. On every start the site adds them to
   the people it already has: a scenario person is set aside for their tester unless already linked or already
   an account, and gets their BGG username (and a queued collection sync) unless they have one. It only adds,
   so a restart changes nothing, and a name the club doesn't hold is skipped; the log gives counts only, never names or emails. Import
   the scenario first, then restart the site (or deploy again) so the people are there to match.

The import is a merge: it only adds what is missing (people, games, series, past nights and their tables,
nominations and ballots, this week's night) and never changes or removes anything already on the site.
People are matched by name ignoring case, spacing and accents, so a name the site already holds is never
added twice. Importing the same file again adds nothing.

The scenario itself comes from the club's sheets: `tools/club-import/Update-ClubData.ps1` exports them,
rebuilds the real-names file `private/ssbg-import-current.json` and then the scenario from it, and everyone
keeps their made-up name (see [tools/club-import/README.md](tools/club-import/README.md)). Past nights also carry
their nominations and ballots from the weekly sign-up snapshots (`tools/club-import/Save-WeeklySignUp.ps1`,
one per club night under `private/club-import/weekly/`), which the rebuild merges into history.

**Going live**

1. Refresh the club's file: `./tools/club-import/Update-ClubData.ps1`. Rehearse first with
   `./tools/club-import/Test-GoLive.ps1`, which imports it into a fresh local database and prints counts only.
2. Back up the site's database, then clear it: stop the site, remove `/home/data/club.db`, start it. The first
   person to open the setup link (`Organiser:SetupToken`) signs in, sets the club up, and is its organiser and
   system admin.
3. Import the real file on Admin → Import: preview, then import. It brings in the members (as name-only
   members), their BGG usernames (each queuing a collection sync; never shown back), the games, the weekly
   series, past nights with their tables (and, where a weekly snapshot was kept, their nominations and ballots,
   which the stats count), one-off nights and this week's nominations, registrations and
   ballots. The file never goes in the repository.
4. Organisers give the other organisers and hosts their roles on the Members page.
5. Members sign in and answer "Is this you?" with their name from the list, which joins their history and
   BGG username to their account.
6. Sign out and check what an anonymous visitor sees: the club link's pages, and no names or usernames where
   none should show.

**Host your club's own copy**

You need an Azure subscription and a free Auth0 tenant. Then:

```powershell
./Setup-Environment.ps1 -Environment myclub            # create or update Azure and Auth0
./Build.ps1 -Target Deploy -Environment myclub         # set up, then deploy
```

Your deployment's settings stay out of this public repository, and secrets go to Key Vault. See [docs/environment-setup.md](docs/environment-setup.md) for the full steps, including the few that stay manual.

**Versions**

[GitVersion](https://gitversion.net) (a local dotnet tool in `dotnet-tools.json`, set up in `GitVersion.yml`)
gives every commit a version. The repository is trunk-based: each commit on `main` bumps the patch, so every
build of `main` has its own, higher version; a short branch gets a pre-release label. Tag a commit `vX.Y.Z` on
`main` to move the base version on.

`Build.ps1` works the version out once at the start of a run and stamps it on every `dotnet build`, `test` and
`publish` (`Version`, `AssemblyVersion`, `FileVersion`, and `InformationalVersion` as `<semver>+<short sha>`).
It shows in:

- the footer of every page, e.g. `v0.0.336 (ce8ce9f)`;
- the `X-App-Version` header on every response, `/health` included (`-Target Smoke` prints it, waiting while a
  fresh start still answers 503 as it readies the database; see `src/Hosts/README.md`);
- the MCP server's reported version;
- the packages: `artifacts/app-image-<semver>.tar.gz` (container tag `<semver>`), `artifacts/app-<semver>.zip`
  for the App Service deploy, and `version.txt` inside the published app.

A build from a `git archive` export has no `.git` folder, so give it the version, worked out first in the real
repository:

```powershell
$v = ./Build.ps1 -Target Version                         # e.g. 0.0.336+ce8ce9f
./Build.ps1 -Target Deploy -Environment myclub -Version $v   # in the export; or set $env:GAMEKNIGHTS_VERSION
```

With neither `-Version`, `GAMEKNIGHTS_VERSION` nor git, the version is `0.0.0-local`, as it is for a build
from an IDE.

## Extension points and strategies

An **extension point** is a place where the app can work in more than one way. A **strategy** is one named way of doing it, chosen in settings. Items marked *(later)* are planned but not built.

Every extension point offers at least two working strategies (decided 2026-12-11). Where the first slice has only one, such as host selection (Open host call; Raffle is later) and game offering (Host picks; Curated is later), feature 002 closes the gap; [docs/archive/design.md](docs/archive/design.md#two-options-at-every-extension-point-decided-by-martin-2026-12-11) lists each point and what is built.

1. **Selection mode**: the whole recipe for a night, made from points 2 to 5.
   - Democracy: hosts volunteer, each offers up to X games, players vote, and the organiser builds the tables (By hand by default).
   - Sortition *(later)*: hosts are drawn by raffle, each brings 1 game, there's no vote, and players claim seats.
   - Custom: the club's own saved mix of stage strategies.
   - Electoral College *(later)*: players vote for hosts, and the elected hosts pick the games.
   - Curated *(later)*: the organiser or a theme curator picks every game, and players vote.
   - Rota *(later)*: hosts take turns from a fixed rota.
   - Auction *(later)*: players bid points on games, and unspent points carry over.
   - Take turns *(later)*: players pick seats in turn, those who missed out recently first.
   - Matchmaking *(later)*: no hosts; tables form from tastes, then an owner is asked to bring each game.
2. **Host selection**: who hosts.
   - Open host call (`open-host-call`; named Volunteer until 2026-12-10, and renamed in the code too, task T219): members put themselves forward.
   - Raffle *(later)*: X hosts are drawn at random, weighted by tickets earned by attending. It adds a "Volunteer as Table Host" switch to every member's profile, the opt-in to the draw, only when the club uses it; a member without an account opts in on the club link, or an organiser sets it for them. Each member sees their own ticket count, the night page explains how hosts are drawn, and everyone's counts show once the draw is done.
   - Elected *(later)*: players vote for hosts, and the votes are counted when the host vote closes.
   - Rota *(later)*: hosts take turns in a fixed order.
   - None *(later)*: the night has no hosts.
3. **Game offering**: which games are put up.
   - Host picks: each host offers up to X games (exactly 1 in Sortition).
   - Curated: the organiser sets the list.
   - From requests *(later)*: the games come from members' requests.
4. **Participant choice**: how players vote. Voting only collects ballots; they are assessed at table building.
   - Ranked choice: players list the games they want, in order. OK marks are available on every night; "Not for me" is hidden on nights that start as STV. For each game listed, a player can say "Needs a teach" or "Knows the game" (optional).
   - None: no vote.
   - Approval *(later)*: players tick every game they'd play.
   - Points bidding *(later)*: players spend points on games.
5. **Table building**: decides the games that run and who sits where, together. The organiser always has the final say and publishes.
   - By hand: the organiser picks the games and seats everyone. Works with any ballot.
   - Borda: points by rank decide the games, then players are seated 1st choices first, then 2nd, and so on. Stack-ranked ballots only.
   - STV: fills the most-wanted games first and passes their surplus on; when no game is full, drops the weakest. OK marks count as an equal last choice, a vote split equally across the OK games still running once all ranked games are out; warns when players can rank 3 or fewer games.
   - Players claim seats *(later)*: players pick a seat at a host's table; anyone unclaimed goes to the unseated list.
   - Take turns *(later)*: players pick seats in turn.
   - Optimiser *(later)*: finds the best overall fit.
6. **Placement rules**: where a person may or should sit, on top of whichever table building strategy runs. Core: they change where people sit. Each rule is hard (must not be broken) or soft (a preference). The organiser chooses which rules apply and their order, and can override any rule on any seat. Renamed Policies (decided 2026-12-10).
   - Keep-apart pairs (hard): two people the organiser has listed are not seated at the same table.
   - Newcomers off heavy games (hard): a newcomer isn't seated at a game above the weight limit unless they ranked it.
   - Newcomers at teaching tables (soft): prefers tables whose host is "Willing to teach".
   - Players who need a teach at teaching tables (soft): prefers seating a player who said "Needs a teach" for a game where its host is "Willing to teach".
   - Fairness (soft): people who missed their top choices recently get priority.
   - Sit-with *(later)* (soft): members ask to sit with someone, and organisers see the requests.
   - Mixing *(later)* (soft): prefers people who have rarely played together.
7. **Table analyses**: reports that help build tables. Visual only.
   - Demand vs seats: votes and requests for each game against its player limits.
   - Forecast tables: what the tables would look like on the votes so far.
   - Choice satisfaction *(later)*: how many players got each of their choices.
   - At risk *(later)*: tables likely to fall below their minimum.
   - Mixing *(later)*: how often people at a table have played together.
   - Fairness *(later)*: who has missed their top choices recently.
   - What-if *(later)*: previews the effect of a change.
8. **Host suggestions**: games suggested to a host to bring. Visual only.
   - Requests: games members have asked for.
   - Most popular: games the club most wants to play.
   - Shelf of shame *(later)*: owned games never played.
   - Fits tonight *(later)*: games that fit the expected numbers and time.
   - Not seen lately *(later)*: games the club hasn't played for a while.
   - Right size *(later)*: games whose best player count fits.
   - Newcomer-friendly *(later)*: light games that are easy to teach.
   - New on the shelf *(later)*: games recently added to collections.
9. **Ranking algorithms**: how games are ordered for each member. Visual only.
   - BGG community: by BGG's average rating.
   - My ratings: by the member's own ratings.
   - Similar to my favourites: by how alike they are to games the member rates highly.
   - Friends' ratings *(later)*: by ratings from people the member plays with.
   - Taste model *(later)*: an optional AI prediction.
   - Not played yet *(later)*: games the member hasn't played first.
10. **Notification channels**: how messages reach members.
   - Email.
   - Web push.
   - Native app push *(later)*.
11. **Game reference**: where game details come from.
    - BGG XML API.
    - Board Game Arena *(later)*, if it has an API.
12. **Collection import**: where a member's games come from.
    - BGG collection: owned games, want-to-play games and ratings.
13. **Sale listing sources** *(later)*: where the games in the For sale section come from.
    - In-app listings: what members list themselves.
    - BGG GeekMarket: what a member with a BGG username has for sale or trade on BGG, as far as BGG allows, with a link to it.

Voters by game (open a game and see everyone who voted for it) is always on the Build tables screen; it is not an extension point.

## Where each extension point lives in the code

The app is built from **capabilities** (People, Membership, Library, GameNights, Selection, Seating, Notifications). Each capability has **extension points**: a decision a club makes (how hosts are chosen, how tables are built) or an outside service it uses (sign-in, game data, email). A **strategy** is one way to fill an extension point, in its own folder `src/<Capability>/<ExtensionPoint>/<Name>/` with its code, its settings record with defaults, and its own screens (and, later, MCP tools). The strategy used is chosen by name in settings, never in code, and anyone can contribute a new one by pull request. Each extension point's README lists its strategies. Folders marked "being replaced" move to `Seating/TableBuilding/` in the Phase 13 rework.

### People

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [SignIn](src/People/SignIn/README.md) | How someone proves who they are | The deployment | [Auth0](src/People/SignIn/Auth0/README.md), [Development](src/People/SignIn/Development/README.md) |

### Membership

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [Backups](src/Membership/Backups/README.md) | Where the club's backups are kept | The deployment | [AzureBlob](src/Membership/Backups/AzureBlob/README.md) (a folder when it is not set up) |

### Library

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [Reference](src/Library/Reference/README.md) | Where game details come from | The deployment | [Bgg](src/Library/Reference/Bgg/README.md), [Recorded](src/Library/Reference/Recorded/README.md), Board Game Arena (not built) |
| Collection import | Where a member's games come from | The member | BGG collection (not built) |
| Sale listing sources | Where games for sale come from | The club; a member for their own BGG listings | In-app listings, BGG GeekMarket (neither built) |

### GameNights

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [Links](src/GameNights/Links/README.md) | How signed links are made and read | The deployment | [DataProtection](src/GameNights/Links/DataProtection/README.md) |

### Selection

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [Modes](src/Selection/Modes/README.md) | The preset naming each stage's strategy | The club (`SelectionMode`) | [Democracy](src/Selection/Modes/Democracy/README.md), Sortition (not built), Custom (not built) |
| [HostSelection](src/Selection/HostSelection/README.md) | Who hosts | The selection mode | [Open host call](src/Selection/HostSelection/Volunteer/README.md) (built as Volunteer; renamed at every layer 2026-12-10, moving to `src/Selection/HostSelection/OpenHostCall/`, task T219), Raffle (not built) |
| [GameOffering](src/Selection/GameOffering/README.md) | Which games are offered | The selection mode | [HostPicks](src/Selection/GameOffering/HostPicks/README.md), Curated (not built) |
| [ParticipantChoice](src/Selection/ParticipantChoice/README.md) | How players say what they want | The selection mode | [RankedChoice](src/Selection/ParticipantChoice/RankedChoice/README.md), NoChoice (not built) |
| Host suggestions | Games suggested to a host | The club | Requests (not built), Most popular (not built) |

### Seating

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [TableBuilding](src/Seating/TableBuilding/README.md) | Which games run and the first draft of seats | The organiser, on Build tables | [ByHand](src/Seating/TableBuilding/ByHand/README.md) (default), [Borda](src/Seating/TableBuilding/Borda/README.md), [Stv](src/Seating/TableBuilding/Stv/README.md) |
| [Analyses](src/Seating/Analyses/README.md) | What is shown beside a draft | The organiser | [DemandVsSeats](src/Seating/Analyses/DemandVsSeats/README.md), [ForecastTables](src/Seating/Analyses/ForecastTables/README.md) (API and MCP `get_table_analyses`; screen held until its board is approved) |
| [PlacementRules](src/Seating/PlacementRules/README.md) (shown as Policies since 2026-12-10) | Where a person may or should sit, on top of whichever table building strategy runs | The organiser: which policies are on, their order, and an override on any seat; club, series and night levels | [KeepApart](src/Seating/PlacementRules/KeepApart/README.md), [NewcomersOffHeavyGames](src/Seating/PlacementRules/NewcomersOffHeavyGames/README.md), [NewcomersAtTeachingTables](src/Seating/PlacementRules/NewcomersAtTeachingTables/README.md), [NeedsATeachAtTeachingTables](src/Seating/PlacementRules/NeedsATeachAtTeachingTables/README.md), Fairness (not built) |

### Notifications

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [Channels](src/Notifications/Channels/README.md) | How a message reaches a member | Each member; the deployment configures | [Email](src/Notifications/Channels/Email/README.md), [WebPush](src/Notifications/Channels/WebPush/README.md) |

### SharedKernel

| Extension point | What it decides | Who chooses | Strategies |
| --- | --- | --- | --- |
| [LiveUpdates](src/SharedKernel/LiveUpdates/README.md) | How live changes reach open pages | The deployment | [SignalR](src/SharedKernel/LiveUpdates/SignalR/README.md) |
