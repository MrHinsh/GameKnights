# Research: First Slice

Decisions behind `plan.md`. Each one follows `docs/archive/design.md` unless it says otherwise.

## R1. Runtime and UI render modes

- **Decision**: .NET 10 LTS. Blazor Web App: static server rendering with small interactive
  islands for the club link's pages (fast first load on phones); interactive server mode for the
  organiser's Build tables screen.
- **Rationale**: The club link must load fast on a phone from WhatsApp (SC-001); WebAssembly's
  download would slow the first visit. The Build tables screen is used on a laptop by two organisers,
  where a live server circuit is simplest.
- **Alternatives**: Interactive WebAssembly everywhere (the doc's proposal for later MAUI reuse):
  kept as the direction for shared components, but not on the club link's path in this slice.

## R2. Club link identity and same-name rule (headed "Open link identity" until 2026-12-09)

- **Decision** (revised 2026-12-09): the club has one link, a Data Protection–signed token naming the
  club link's version (held in Membership's ClubSettings), so an organiser can reset it (the old token,
  and the attendee cookie holding it, stop working). It replaces a token per game night; there is no
  closing it. A name-only
  member is a People record with only a display name; display names are unique per club
  (case-insensitive, trimmed), so a duplicate is refused until an initial or nickname is added.
- **Rationale**: Meets FR-001, FR-001a, FR-004 with no account and no stored secret.
- **Alternatives**: Cookie-only identity (breaks across devices); per-person links (needs contact
  details, against principle IV).

## R3. Sign-in

- **Decision** (revised 2026-12-08): Auth0 through OIDC with email one-time passcode, Google and
  Microsoft; each deployment uses its own Auth0 tenant, given in configuration
  (`src/People/SignIn/Auth0/`). Locally, a development sign-in picks a seeded member
  (`src/People/SignIn/Development/`). Every sign-in option starts at `/sign-in` (2026-12-09).
- **Superseded decision (2026-12-07), kept as history**: Entra External ID through OIDC, with the
  development sign-in in Infrastructure/Development.
- **Rationale**: No passwords stored; free at this scale.
- **Alternatives**: ASP.NET Core Identity with magic links (we would store and secure credentials).

## R4. Table building: By hand, Borda and STV

- **Decision (2026-12-09)**: Voting only collects ballots. Seating's table building strategies
  assess them, as pure functions over the night's seating snapshot (ballots, host offers, tables),
  each returning a draft of tables and seats.
  - By hand: no count; the organiser picks the games that run and seats everyone.
  - Borda (this slice): points 3, 2, 1 by rank, 0 for 4th and lower, 0.5 for explicitly OK, 0
    unmarked; games run by points; hosts are seated, then participants in rounds by first, second
    and third choice, then OK games.
  - STV (in this slice since 2026-12-09; first planned for feature 002): real STV from the top. A game's quota is its seat limit (maximum players). A
    game reaching it is set and its surplus transfers as whole people: the host stays, those who
    ranked it higher stay, those with no other open choice stay, and remaining ties go to a seeded
    draw that is logged. Only when no game reaches its limit is the weakest dropped. It stops when
    the games left fit the tables and each has its minimum. Ballots list wanted games only; OK
    marks are ignored; a voter with no listed game left goes on the unseated list. Each host's
    offer is counted as its own table. STV is not restricted by the rank limit: at 3 ranks or
    fewer it warns the organiser.
  - Participants who don't vote: Borda places them last, by their ranking algorithm (a later
    feature, so in this slice they stay on the unseated list); By hand and STV leave them on the
    unseated list.
  - Each run publishes TablesBuilt (strategy, seed of any draw, actor) for the audit trail.
  - Democracy offers By hand and Borda, with Borda the default; STV joins them in feature 002.
    Superseded later on 2026-12-09: By hand is the default, with Borda offered, and STV is in this
    slice too, built and offered.
  - Points on the shared screen (2026-12-09): organisers look at the points and at who voted while
    seating, so the Build tables screen shows each game's points and Voters by game under every
    strategy, By hand included. The points (3, 2, 1 and 0.5 for OK, SSBG's confirmed Vote Stats
    values; the club sets the defaults and the organiser can customise them for a night, snapshotted
    with it) are a view Seating works out; they choose no game. A host sees the
    points for their own games. No free-text comment is collected.
- **Rationale**: Players must end up at tables their own votes earned, so the games that run and the
  seats are decided together. The same ballots and seed always give the same tables (FR-020), the
  rules can be explained to members (principle II), and the draw is logged like the raffle's.
- **Alternatives**: Scoring in Selection when voting closes, with seating as a second step (players
  could land at tables their votes did not earn); fractional (Gregory) surplus transfer (seats are
  whole people); the organiser settling each tie (the count would stop and wait, several times a
  night); restricting STV to nights with more than 3 ranks (a warning leaves the organiser the
  choice).
- **Superseded decision (2026-12-07), kept as history**: Two vote scoring implementations as pure
  functions over a list of ballots and offered games, in Selection. Borda: weights 3, 2, 1 by rank,
  0.5 for explicitly OK, 0 unmarked. STV: rounds; a game runs when its first-preference tally
  reaches its own minimum players (host's minimum or BGG's); surplus transfers by fractional
  (Gregory) method; if no game reaches quota, the lowest is eliminated (ties broken by lower Borda
  score, then GameId) and its ballots transfer. Ballots only rank games; OK marks count in STV as an equal last choice, split equally across the voter's OK games still running (FR-019b, decided 2026-12-14; this supersedes "ignored by
  STV"). Gregory transfers were chosen to avoid randomness in surplus selection; random surplus
  selection and Meek STV were rejected.

## R5. Choosing the games that run

- **Decision (2026-12-09)**: Seating decides the games that run at table building, with the seats.
  The limits stay: a host runs at most one game, a host's preferred game wins a tie between their
  own nominations, and Borda and STV run only games that can reach their minimum. Selection
  publishes no chosen games.
- **Decision (2026-12-09, capacity and the number of games)**: The organiser decides how many games
  run. Borda and STV propose a number in their draft; the organiser sets or changes it on the Build
  tables screen and builds again. The earlier fixed limit of no more games than tables is dropped: a
  club may set a table limit (none by default), which caps the number of games and never the
  players at a table (corrected later on 2026-12-09, replacing "the venue's tables are a guide"),
  and games need not run with full tables. STV stops when the games
  left are no more than that number and each has its minimum (R4's "fit the tables" reads so).
  Capacity is unlimited by default; a club may set a limit, and only then is a registration refused.
- **Rationale**: Spec FR-021 and the 2026-12-09 table building clarifications.
- **Superseded decision (2026-12-07), kept as history**: After scoring, Selection ordered games by
  score and ran each if its host had not already got a running game, there was a table free, and
  its ranked-plus-OK support could reach its minimum, then published the chosen games to Seating.

## R6. Phases and the clock

- **Decision**: Minute worker calls "Advance due phases" (idempotent) using `TimeProvider`; daily
  job creates the next occurrence from the series RRULE in Europe/London.
- **Rationale**: Survives restarts; tests move the clock, including BST changes.
- **Decision (2026-12-09)**: Each series and night chooses how nominations, voting and registration
  close: when the organiser decides (the default, and SSBG's way) or on a schedule. "Advance due
  phases" closes only phases with a scheduled close; a manual phase has no deadline, and the phase
  after it opens when the organiser closes it. No close time is fixed in code or shipped as a
  default, so the static `PhaseTiming` (host call closes 5 days before the night, voting 4) goes.
- **Rationale**: The organiser's answer of 2026-12-09: SSBG's organiser decides when each closes.

## R7. BGG access

- **Decision**: `IGameReference` adapter over the BGG XML API2 with the deployment's own
  application token (given at setup and kept in Key Vault; FR-036 asks for it to be entered in the app and stored encrypted, T087, not built); one worker with a SQL lease, at most one request every 5 s, retries on 202
  and 429 with back-off; search results and things cached in Games' tables, refreshed after 7 days.
  Local development uses a recorded stub.
- **Rationale**: BGG terms and rate limits; nominations still work from cached games when BGG is
  down (spec edge case).

## R8. Publish, the tables on the club link and exports (headed "tables link" until 2026-12-09)

- **Decision**: Seating keeps one plan per game night with a draft and a published version.
  "Publish" copies draft to published and publishes TablesPublished carrying the changed seats, so
  Notifications messages only those people. The tables show on the club link, opened on the
  night (revised 2026-12-09: there is no separate expiring tables link); they show first names. Exports: CSV (UTF-8 with BOM, for
  Excel) and a print stylesheet page, composed in App/Screens from GameNights, Selection and
  Seating queries.
- **Rationale**: Clarification 5 (explicit Publish, no timed undo); FR-026, FR-030.

## R9. Hosting (TODO in the constitution)

- **Decision**: Not decided here. Bicep is written with a parameter that selects App Service B1 or
  Container Apps; the slice runs locally under Aspire until the organisers choose.
- **Rationale**: Hosting does not change any spec behaviour; deferring keeps the constitution TODO
  honest.
- **Decided since** (docs/archive/design.md, Technology choices; as built by 2026-12-09): App Service B1.
  `infra/main.bicep` defines it directly, with no parameter to switch, and the club's database is a
  SQLite file in the web app's home folder, with no Azure SQL.

## R10. Drag and drop with buttons

- **Decision**: Native HTML5 drag events on the Build tables screen and ranking list, each item also
  offering "Move to table…" / "Up" / "Down" buttons and keyboard support.
- **Rationale**: WCAG 2.2 AA (2.5.7 Dragging Movements) and FR-033; no third-party component.

## R11. Local containers and integration tests

- **Decision**: The AppHost declares Azure SQL with `AddAzureSqlServer("sql").RunAsContainer()`, so
  locally it is a SQL Server container. Containers run on WSL Containers
  (`ASPIRE_CONTAINER_RUNTIME=wslc`), not Docker Desktop. Integration tests start the AppHost's SQL
  resource through `Aspire.Hosting.Testing` and run the app in process against it. End-to-end tests
  run the app on SQLite and need no container.
- **Noted 2026-12-09**: the deploy no longer creates Azure SQL (the deployed database is a SQLite
  file), so the rationale below no longer holds: local runs and the integration tests use SQL
  Server while the deployment uses SQLite. Whether local runs move to SQLite is for Martin to decide.
- **Rationale**: Local runs and tests use the same resource the deploy creates. WSL Containers is
  built into Windows (WSL 3.0.4 or later) and Aspire 17 supports it directly.
- **Alternatives considered**: Testcontainers (a second, separate way to start SQL Server); Docker
  Desktop or Podman as the runtime.
