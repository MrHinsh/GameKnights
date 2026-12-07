# Research: First Slice

Decisions behind `plan.md`. Each one follows `docs/design.md` unless it says otherwise.

## R1. Runtime and UI render modes

- **Decision**: .NET 10 LTS. Blazor Web App: static server rendering with small interactive
  islands for the open-link pages (fast first load on phones); interactive server mode for the
  organiser seating screen.
- **Rationale**: The open link must load fast on a phone from WhatsApp (SC-001); WebAssembly's
  download would slow the first visit. The seating screen is used on a laptop by two organisers,
  where a live server circuit is simplest.
- **Alternatives**: Interactive WebAssembly everywhere (the doc's proposal for later MAUI reuse):
  kept as the direction for shared components, but not on the open-link path in this slice.

## R2. Open link identity and same-name rule

- **Decision**: The open link is a Data Protection–signed token naming the game night, with a
  version number so an organiser can replace it (old token stops working) or close it. A name-only
  member is a People record with only a display name; display names are unique per club
  (case-insensitive, trimmed), so a duplicate is refused until an initial or nickname is added.
- **Rationale**: Meets FR-001, FR-001a, FR-004 with no account and no stored secret.
- **Alternatives**: Cookie-only identity (breaks across devices); per-person links (needs contact
  details, against principle IV).

## R3. Sign-in

- **Decision**: Entra External ID through OIDC with email one-time passcode, Google and Microsoft.
  Locally, a development sign-in picks a seeded member (Infrastructure/Development).
- **Rationale**: No passwords stored; free at this scale.
- **Alternatives**: ASP.NET Core Identity with magic links (we would store and secure credentials).

## R4. Borda and STV

- **Decision**: Two `VoteScoringPolicy` implementations as pure functions over a list of ballots
  and offered games. Borda: weights 3, 2, 1 by rank, 0.5 for explicitly OK, 0 unmarked.
  STV: rounds; a game runs when its first-preference tally reaches its own minimum players
  (host's minimum or BGG's); surplus transfers by fractional (Gregory) method; if no game reaches
  quota, the lowest is eliminated (ties broken by lower Borda score, then GameId) and its ballots
  transfer. Ballots only rank games; OK marks are ignored by STV.
- **Rationale**: Deterministic and order-independent (FR-020), explainable to members
  (principle II); Gregory transfers avoid randomness in surplus selection.
- **Alternatives**: Random surplus selection (not repeatable); Meek STV (too hard to explain).

## R5. Choosing the games that run

- **Decision**: After scoring, Selection orders games by score and runs each if its host has not
  already got a running game, there is a table free, and its ranked-plus-OK support can reach its
  minimum. A host's preferred game wins a tie between their own nominations. Publishes
  GamesChosen.
- **Rationale**: Spec FR-021 and clarification 1.

## R6. Phases and the clock

- **Decision**: Minute worker calls "Advance due phases" (idempotent) using `TimeProvider`; daily
  job creates the next occurrence from the series RRULE in Europe/London.
- **Rationale**: Survives restarts; tests move the clock, including BST changes.

## R7. BGG access

- **Decision**: `IGameReference` adapter over the BGG XML API2 with the deployment's own
  application token; one worker with a SQL lease, at most one request every 5 s, retries on 202
  and 429 with back-off; search results and things cached in Games' tables, refreshed after 7 days.
  Local development uses a recorded stub.
- **Rationale**: BGG terms and rate limits; nominations still work from cached games when BGG is
  down (spec edge case).

## R8. Publish, tables link and exports

- **Decision**: Seating keeps one plan per game night with a draft and a published version.
  "Publish" copies draft to published and publishes TablesPublished carrying the changed seats, so
  Notifications messages only those people. The read-only tables link is a signed token expiring
  when the game night closes plus 7 days; it shows first names. Exports: CSV (UTF-8 with BOM, for
  Excel) and a print stylesheet page, composed in App/Screens from GameNights, Selection and
  Seating queries.
- **Rationale**: Clarification 5 (explicit Publish, no timed undo); FR-026, FR-030.

## R9. Hosting (TODO in the constitution)

- **Decision**: Not decided here. Bicep is written with a parameter that selects App Service B1 or
  Container Apps; the slice runs locally under Aspire until the organisers choose.
- **Rationale**: Hosting does not change any spec behaviour; deferring keeps the constitution TODO
  honest.

## R10. Drag and drop with buttons

- **Decision**: Native HTML5 drag events on the seating screen and ranking list, each item also
  offering "Move to table…" / "Up" / "Down" buttons and keyboard support.
- **Rationale**: WCAG 2.2 AA (2.5.7 Dragging Movements) and FR-033; no third-party component.

## R11. Local containers and integration tests

- **Decision**: The AppHost declares Azure SQL with `AddAzureSqlServer("sql").RunAsContainer()`, so
  locally it is a SQL Server container. Containers run on WSL Containers
  (`ASPIRE_CONTAINER_RUNTIME=wslc`), not Docker Desktop. Integration tests start the AppHost's SQL
  resource through `Aspire.Hosting.Testing` and run the app in process against it. End-to-end tests
  run the app on SQLite and need no container.
- **Rationale**: Local runs and tests use the same resource the deploy creates. WSL Containers is
  built into Windows (WSL 3.0.4 or later) and Aspire 17 supports it directly.
- **Alternatives considered**: Testcontainers (a second, separate way to start SQL Server); Docker
  Desktop or Podman as the runtime.
