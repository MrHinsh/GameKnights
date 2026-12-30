# Architecture

How GameKnights is built. The principles behind it are in the
[constitution](../../.specify/memory/constitution.md) (V, IX, X and XI, and its Architecture Rules). The original
design and its reasoning are in [docs/archive/design.md](../archive/design.md) (Domain model and boundaries,
Extension points, Technology choices); where that design and this page differ, this page is right.

## Shape

One deployment serves one club, with its own database. No row, use case, query or domain event carries a club id.

The app is a modular monolith. Each module is a capability named after the club's work, with its own rules, data
and use cases. One deployable runs everything.

```text
Screens (Blazor)   MCP server (/mcp)
        \             /
      GameKnights.Api.Client (IClubApi)
                |
          GameKnights.Api  (HTTP, /api)
                |
  capabilities: People, Membership, Library, GameNights, Selection, Seating, Notifications, Stats
                |
  each capability's own database context and outbox  ->  SQLite file
```

## Modules

| Capability | Owns | System page |
| --- | --- | --- |
| People | Person, profile (name, BGG and BGA usernames), sign-in identities, notifications email, name-only members, each person's night presentation, app feedback | [people](people/README.md) |
| Membership | Club details, settings and theme, club defaults for new nights (venue, times, limits; the mode, schedule, strategy, points and newcomer nights are their owners'), welcome content, members and roles, system admins, newcomer marks, the club link, the club night presentation and presentation choice, the audit trail, backups, import and export screens | [membership](membership/README.md) |
| Library | Games (each loaded from BGG once and kept, plus games not on BGG), game search, members' BGG collections and want-to-play lists, the Collection page | [library](library/README.md) |
| GameNights | Game nights, series, registrations, waiting lists, the club's phase schedule, past nights | [game-nights](game-nights/README.md) |
| Selection | The club's default selection mode, phases, nominations and ballots. It scores nothing | [selection](selection/README.md) |
| Seating | Tables, seats, the draft and the published tables, the build history, table building strategies, the club's default strategy, points per rank and newcomer nights, placement rules and their data, table analyses | [seating](seating/README.md) |
| Notifications | Messages, each member's channel choices, browser subscriptions, the club's email setup | [notifications](notifications/README.md) |
| Stats | The club's and each member's stats, stored and recomputed in the background | [stats](stats/README.md) |
| SharedKernel | Ids, results and refusals, domain events, the outbox, the live-updates port, upgrade steps (`IUpgradeStep`) | [shared-kernel](shared-kernel/README.md) |

### Inside a capability

Each capability folder, `src/<Capability>/`, holds:

- `GameKnights.<Capability>`: `Domain/`, `Application/` (use cases), `Data/` and `Api/` (its endpoints).
- `GameKnights.<Capability>.Contracts`: requests, responses, events, queries and extension point interfaces. This
  is the only project other capabilities reference.
- `GameKnights.<Capability>.Razor`: its screens, where it has any. A strategy with screens of its own has its own
  `.Razor` project in its folder, referenced only by `GameKnights.Web` (for example
  `Selection/Modes/Democracy/GameKnights.Selection.Modes.Democracy.Razor`: the whole-night presentation and its sheets, the view line and the app feedback question).
- `GameKnights.<Capability>.Mcp`: its MCP tools.
- One subfolder per extension point, `<ExtensionPoint>/<Strategy>/`, with one folder per strategy.

### Boundaries the tests enforce

`tests/Architecture` fails the build when a boundary is crossed:

- `BoundaryTests`: Domain depends on no other layer; Domain, Application and Contracts stay free of frameworks;
  Contracts depend only on the SharedKernel and other capabilities' Contracts; a capability reaches another only through its Contracts, and reads only
  capabilities before it in the query order; it may handle a later capability's domain events, and uses nothing else
  from it (GameNights handles Selection's `HostNominated` and `PhaseOpenedOrReopened`). Where an earlier capability needs a fact from a later one, it declares the port in its own Contracts and the later one provides it: Selection provides GameNights' `INightPhaseState` (whether any phase is open), and the host provides GameNights' `IOfferedNightStrategies` from Selection and Seating (the strategies a night may be given and a selection mode's phases). Selection asks GameNights' `INightPlaces` whether there is a place before it takes a nomination, and handles its `HostRegistrationRefused`; it also handles Seating's `TablesPublished`, to refresh open pages. Where a check must happen in the same turn as the change, a composed screen passes it in: `WithdrawFromNightScreen` gives `IRegister.WithdrawAsync` Selection's hosting check; strategies
  reference only their capability's Contracts and the SharedKernel; only hosts reference strategies; front ends
  reference only Contracts, the SharedKernel, the API client and Screens; Screens references only the API client;
  the minute worker reaches Library only through its Contracts.
- `ArchitectureStyleTests`: the Screaming, Hexagonal and Modular Monolith checks (the source tree is the club's
  capabilities, no folder is named after a technical layer, cores use no infrastructure).
- `OptionTests`: every strategy implements one extension point interface, has a settings record with defaults and a
  README, and no capability code names a strategy.
- `StrategySnapshotTests`: Selection's and Seating's cores read the club's live defaults (by call,
  key or table) only at the listed places, each with its reason; no strategy reaches Membership or the club's defaults; no
  shared screen or host page names a strategy; no code outside a mode names a phase's id, except to read events stored
  with a phase's number. Table building is checked through Seating on the seeded night's ballots. The integration kit
  runs every registered strategy through the same checks, and `Integration/StrategySnapshotTests` proves a change to the
  defaults leaves an opened night as it was.
- `ParityTests`: every journey moment is an API operation, a page and an MCP tool, or says why not.
- `HelpTests`: every page has plain-language help.

## Hosts

All under `src/Hosts/` ([hosts](hosts/README.md)):

| Project | Role |
| --- | --- |
| `GameKnights.Api` | The HTTP API: maps each capability's endpoints and the screens composed across capabilities (`Screens/`). Owns cookie sign-in, making someone signed in who uses the club link a member, `/sign-in`, the first-organiser link and the OpenAPI description at `/openapi/v1.json` |
| `GameKnights.Api.Client` | `IClubApi` and its HTTP implementation: the only way either front end reaches the app; and the words the API and the screens share, such as how any game reads (`AnyGameWords`) |
| `GameKnights.Screens` | The shared screen parts every front end may use, such as the sheet (`BottomSheet`), the save bar (`SaveBar`), the compact list (`CompactList`), loading, late and failed content (`LoadingContent`) and `RememberedChoice`; references only the API client, styled only by the theme roles in `app.css`. [src/Hosts/README.md](../../src/Hosts/README.md) lists them all |
| `GameKnights.Web` | The screen host: layout, theme, Home, notices, Organise, Club settings, My account, and every `.Razor` project's pages |
| `GameKnights.Mcp` | The MCP server at `/mcp` (Streamable HTTP), for account holders. Serves every `.Mcp` project's tools |
| `GameKnights.Workers` | Background work: the minute worker, message worker, stats worker, backup worker and the outbox dispatcher |
| `GameKnights.Host` | The one deployable: runs the API, screens, MCP server and workers together and wires each extension point's strategy |
| `GameKnights.AppHost` | Local orchestration with .NET Aspire |
| `GameKnights.ServiceDefaults` | Shared telemetry and health settings, and the standard retries on every HTTP client the client factory makes except BGG's, whose calls all go through the one gate in its Game reference strategy |

## API, screens and MCP

- **The API is the only way in.** Sign-in, the club link, privacy and audit are enforced there. Refusals are RFC
  9457 problem details with a `code`.
- **Two front ends**, both clients of the API through `IClubApi` and nothing else: the screens for people and the
  MCP server for AI assistants.
- **No answer from the API.** A lost connection or a request that takes too long is a failed `ApiResult`
  (`http-503`, `http-504`), not an exception. There are two exceptions to that: `ImportClubDataAsync` waits for the
  import's result, which goes on without the connection, and `GetClubLookAsync`, which has no result to put a failure
  in, throws.
- **Parity.** Each journey moment is one entry in `tests/Architecture/ParityTests.cs`, naming its API operation,
  its page route and its tool. Where a front end cannot serve a moment, the entry gives the reason (for example,
  name-only members have no account, so no MCP).
- **Composed screens.** A screen or journey that spans capabilities (Night control, Organise, Club settings,
  the club import and export, the whole Democracy night, night presentation, app feedback, the waiting list, withdrawing from a night, Home and the page frame) is composed in
  `GameKnights.Api/Screens/` from each capability's Contracts. No
  capability writes another's tables.
- **Who is calling.** A screen's call to the API carries the signed-in person in a short-lived cookie, and which
  browser it is for in a sealed header (`X-GameKnights-Caller`): for a member with no account, who they are and the
  club link they used. The browser itself remembers both in the club link's attendee cookie. The MCP server needs an
  access token and forwards the caller's account to the API. Tools that act for someone else take `confirm` and
  refuse without it.
- **Using the club link.** Someone signed in who is not a member becomes one on the request that uses the link, after
  sign-in is checked and before access is, so that request is already answered as a member's. Membership's
  `IClubLink` checks the link and saves the membership.
- **Access.** Every `/organiser/*` page needs the organiser role and every `/admin/*` page the system admin role;
  the API answers 403 without it.

### Request flow

1. A person opens a page (or an assistant calls a tool at `/mcp`).
2. The page or tool calls `IClubApi`, which sends an HTTP request to the API.
3. The API checks sign-in, makes someone signed in who is using the club link a member, and checks access. Then a
   capability's own endpoint or a composed screen handles it.
4. The endpoint calls the capability's use cases and queries. Each use case commits to its own module's database
   context, with its outbox.
5. Domain events go from the outbox to other capabilities. Changes reach open pages through the live-updates
   port. The port sends a message to everyone watching (`PublishAsync`: listeners outside the
   app and open pages) or to pages inside the app alone (`PublishToPagesAsync`). Listeners outside the app get ranked
   counts only, because anyone can listen.

### How pages load

- A page, API call or MCP tool makes DB calls only for facts it uses. A query gives one kind of fact; a caller that
  needs another asks for it. The club's settings are one small answer (the club defaults), read whole wherever any of
  them is needed.
- One API request reads a fact once. A second read of the same rows in that request gives those already read
  (`RequestReads`, in SharedKernel's `Data` folder), until something is saved, or a turn begins or ends. Only the capabilities'
  repositories read through it, each its own rows, so none sees another's. It ends with the request, and background work
  doesn't use it.
- A field that only some callers use is given when asked for, by a parameter that starts with `include`, and is left out of
  the answer otherwise. Each system's README lists its own. A change that answers with the same fields takes the same
  parameters. A tool asks for all its answer gives, except that `get_collection` gives the mechanism and owner choices when
  the assistant asks. Two parameters are separate: the audit trail's `expand` shows the details of restricted entries, and
  the Night page's `openAs` says how the night opens.
- A list is read with one query for each kind of data, however long the list is. The query for one item uses the query
  for many. The club import, which an organiser runs rarely, reads each game and night in turn.
- A list that grows with the club's history or its games (Collection, want to play, past nights, the audit trail) is
  filtered, counted, ordered and paged in the database. A search that matches names from several modules is matched in
  the API, over a list already narrowed in the database, and so are the audit trail's exact times. A Past nights search
  with no year chosen has nothing to narrow by, so it reads every past night's tables, with one query for each kind of data.
- Upcoming nights, series and one night's offered games are short lists, filtered, ordered and paged in the API once read.
- The frame around every page makes one API call (`GET /api/me/club`), and so does Home's own content (`GET /api/home`),
  which is not asked for when someone signed in is not a member.
  For a member with no account, whose browser remembers a club link, Home first asks whether the link is current.
- The sign-in check makes two DB calls, or three when a sign-in finds nobody and the person is found by their id, and
  does not run for the site's static files.
- A saved pick is sent to open pages inside the app (`BallotSaved`), which show it without reading the night again. A
  page reads again after a pick only for a person it doesn't have, or, on the Night page, for the host's points while
  Host games is showing. Any other change (`NightOutOfDate`) makes an open page read its night again.
- Sheet view reads its night at the times [selection](selection/behaviour.md) lists, and not each time the Night page draws it again.
- The Night page reads the whole night only when it opens guided. When it opens in Sheet view it reads the night's heading, and
  Sheet view reads the rest. It reads how many tables are published, never the tables, and a host's nominations only while
  Host games is open.
- The Night page asks the browser for its width, the filters and the remembered presentation in one round trip.
- A live page loads its data for the first draw and again when it goes live. What the first draw showed stays on screen
  until the second load is in. The Tables page keeps the night from its first draw.
- A page that shows what another capability does about a change waits 1.5 seconds, then reads once: Members after a
  merge is undone, and Night control when a new night has no phases yet.
- No page's data is cached from one visit to the next. Stats' stored sheets and the remembered BGG searches are the only
  answers kept.
- Every page can be read within 1 second on the live site, on a phone and a desktop, and used within 1 second on a
  desktop. A phone's first visit is measured and reported, with no limit promised. Each page has a highest number of
  DB calls that a test keeps it to.
- `DatabaseCommandsDoNotGrowTests`: no API read makes more DB calls because the club holds more.
- `ReadsDoNotRepeatTests`: no API read runs the same query with the same values twice.
- `PeopleLookingDoNotAddCommandsTests`: saving a pick makes the same number of DB calls however many people have the night
  open, unless a Night page has Host games showing or a page doesn't have the person who picked.

## Data

- **Database:** one SQLite file per deployment (`/home/data/club.db` on Azure), through EF Core. Each capability
  has its own database context and migrations and reads no other capability's tables.
- **Outbox:** each capability saves its domain events in the same transaction as its change
  (`OutboxDbContextBase`); the outbox dispatcher delivers them to handlers in other capabilities. It runs every
  half second, so what other capabilities do about a change is done moments after the answer.
- **SQLite writers wait their turn:** a busy timeout, short transactions and retries, so the workers and requests
  do not fail each other.
- **Start-up:** in production the app answers at once and readies the database in the background (migrations,
  then each capability's upgrade steps, then seeding). Until then the API, `/mcp` and `/hubs` answer 503 with `Retry-After`, screens show a "Starting up" page,
  `/health` reports unhealthy and `/alive` stays up.
- **Upgrade steps:** a capability fills values its older data lacks with an `IUpgradeStep` (SharedKernel), run once
  per start after the database is made and before seeding, each in its own scope, before the workers start. A step
  only fills empty values, so a second run changes nothing, and it writes only its own capability's data, reading
  others through their query contracts: `FillNightTableBuilding` and `FreezeOpenNightPolicies` (Seating), and the
  copy-first steps (`CopyClubTableBuildingDefaults` in Seating, `CopyClubSelectionDefaults` in Selection,
  `CopyClubPhaseSchedule` in GameNights), which copy each value from Membership's club settings once. Selection's
  internal step adds `HostNominated` to its own outbox for each pending `GamesOffered` that
  has none, so its host is still signed up.
- **Restore keeps pending messages:** a restored backup's pending outbox messages stay pending, and the upgrade
  steps run while they are, so every handler that changes the club's data still runs after the restore. Only handlers
  marked `IMessagesPeople` (SharedKernel: their effect leaves the app, such as the Notifications emails and pushes)
  are recorded in their own inbox as having handled them, since the site told people after the backup was taken.
- **Club defaults have owners:** Seating holds the club's points per rank, default table building strategy
  and newcomer nights (`ClubTableBuildingDefaults`); Selection the default selection mode (`ClubSelectionDefaults`);
  GameNights the phase schedule (`ClubPhaseSchedule`). Each owner has a query and a set use case; Club defaults
  (`ClubDefaultsScreen`) checks every value, then writes each owner, then Membership's
  own copy. No module but the owner reads these values from `ClubSettingsDto`;
  a boundary test checks it. Saving Seating's defaults first fixes, in the same save, every open night and every
  cancelled night dated today or later (`IGameNightQueries.GetOpenOrRestorableAsync`) that Seating has not fixed,
  with the values still in force. Before the club's selection mode changes, Selection fixes the
  same nights' own settings, in the same save as the new mode. Each of these two saves is one turn: a night that
  opens meanwhile waits, then takes the new default.
- **A night runs from its own settings:** its table building strategy and policy list are fixed when it opens, and
  each kept draft stores the rule data it was built with. Seating fixes a night's strategy and points when it opens
  (`GameNightOpened`): the night's own, else Seating's default then; GameNights stores only a strategy an organiser chose.
- **Backups:** copies of the database in Azure Blob Storage (a folder locally), on a schedule and on demand.
- **Stats:** stored sheets, recomputed by a worker when something they count changes; never computed per visit.
- **Remembered searches:** Library keeps BGG's answers to game searches in memory until the site restarts
  (`IRememberedBggSearches`), at most 1,000.
- **Secrets:** in the deployment's Key Vault. The club's mail password is stored encrypted in the database with
  Data Protection.

## Background work

| Worker | What it does |
| --- | --- |
| Minute worker | Opens each active series' next night; opens and closes phases on their schedule, announces each opening and sends "closes soon" reminders; tells organisers when a night's tables out by time passes with no tables published; loads from BGG the details of imported games and of the games in members' collections, and re-reads members' collections; one BGG caller at a time; deletes app feedback 365 days after it was given |
| Message worker | Sends queued messages through each person's channels |
| Outbox dispatcher | Delivers each capability's domain events to their handlers |
| Stats worker | Recomputes the stats periods marked out of date |
| Backup worker | Takes the backup that is due and removes those past the kept period, always keeping the newest |

## Extension points and strategies

An extension point is a place where the app takes one of several named strategies. Strategies are chosen in
settings, never by code. Only hosts reference strategy projects. Principle X of the constitution asks for two
working strategies at each point.

| Extension point | Owner | Strategies | Folder |
| --- | --- | --- | --- |
| Selection mode (declares the night's phases, in order, the stage that runs each and its purpose, and whether My picks fills places in order) | Selection | Democracy | `src/Selection/Modes/` |
| Host selection | Selection | Open host call (code name `Volunteer`) | `src/Selection/HostSelection/` |
| Game offering | Selection | Host picks | `src/Selection/GameOffering/` |
| Participant choice | Selection | Ranked choice | `src/Selection/ParticipantChoice/` |
| Table building | Seating | By hand (default), Borda, STV | `src/Seating/TableBuilding/` |
| Placement rules | Seating | Keep-apart pairs, Newcomers off heavy games, Prefer tables of at least N | `src/Seating/PlacementRules/` |
| Table analyses | Seating | Demand vs seats, Forecast tables (API and MCP only; no screen) | `src/Seating/Analyses/` |
| Game reference | Library | BGG XML API; Recorded (a stand-in for development and tests) | `src/Library/Reference/` |
| Collection import | Library | BGG collection (in the BGG reference strategy); a recorded stand-in | `src/Library/Reference/` |
| Sign-in | People | Auth0; Development (local and tests only) | `src/People/SignIn/` |
| Notification channels | Notifications | Email, Web Push | `src/Notifications/Channels/` |
| Signed links | GameNights | Data Protection | `src/GameNights/Links/` |
| Backups | Membership | Azure Blob; a local folder when no blob storage is set | `src/Membership/Backups/` |
| Live updates | SharedKernel | SignalR | `src/SharedKernel/LiveUpdates/` |

A Game reference or Collection import strategy reports BGG not answering, a timeout included, as
`BggUnavailableException` (Library's Contracts), so no HTTP type reaches Library's core.

A night's phases come from its selection mode (`ISelectionMode.Phases`), and each stage strategy declares the member messages for the phase it runs (`PhaseMessage`); Selection and Notifications keep no phase list, so a new mode or strategy is a folder. Each strategy folder has its own README with its settings and journeys.

## Look and layout

Every page uses the shared layout in `GameKnights.Web` and the theme roles in
`src/Hosts/GameKnights.Web/wwwroot/app.css`. No page names a colour or font. Each theme is a folder,
`wwwroot/themes/<theme>/`, with a `theme.json` and its logo; two ship with the app, `neutral` and `ssbg`. A unit test
checks every theme against WCAG AA contrast. Screens are built to the approved boards in `docs/design-canvas/`.

## Technology

| Concern | Choice |
| --- | --- |
| Runtime | .NET 10 |
| Screens | Blazor, one responsive web app for phone and desktop, with a web manifest and a push service worker |
| API | ASP.NET Core minimal APIs, OpenAPI |
| AI front end | Model Context Protocol server (`ModelContextProtocol.AspNetCore`) |
| Data | EF Core with SQLite |
| Sign-in | Auth0 over OpenID Connect: Google, Microsoft or an emailed one-time code; no passwords. MCP uses bearer tokens |
| Live updates | SignalR (`/hubs/votes`) |
| Email | The club's own SMTP account, set up in the app |
| Browser notifications | Web Push |
| Game data | BoardGameGeek XML API; each game is loaded once and kept permanently |
| Telemetry | OpenTelemetry, Application Insights |
| Hosting | Azure App Service (B1), Storage, Key Vault, Application Insights, defined in Bicep ([infra](infra/README.md)) |
| Local development | .NET Aspire AppHost; containers through WSL Containers |
| Build | `Build.ps1`, the one script developers and CI run; GitVersion stamps every build |
| Tests | xUnit v3; unit, property (FsCheck), API, integration, architecture (NetArchTest), end-to-end (Playwright with axe accessibility checks) and a performance spike, under `tests/` |
