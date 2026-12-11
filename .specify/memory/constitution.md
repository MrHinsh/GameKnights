# BoardGameClub Constitution

A web app that runs a board game club's game nights from end to end. It is built for South Side
Board Games (SSBG) in Glasgow and is open source: any club can deploy its own copy, and each
deployment serves exactly one club. "The sheet" means the shared Google Sheet the club uses
today.

## Core Principles

### I. No Harder Than the Sheet

Anyone can register and vote for a game night from one shared link, with just a name and no
account. An account is optional and only protects your own entries. If a change would make
taking part slower than typing a name into the sheet, it is wrong.

### II. Rules, Not AI

Registration, voting, scoring, host selection and seating follow fixed rules that an organiser
can explain to a member. AI, such as the taste model, is optional, off by default, and only
orders lists a member browses. It never decides who plays, which games run, who hosts or where
anyone sits.

### III. Organisers Have the Final Say

An organiser can change any registration, vote result, host or seat at any time, including
after deadlines and after tables are published. The app proposes and the organiser decides.
Every change is recorded in the audit trail.

### IV. Keep Data Small, Keep It Fixable

Store no more personal data than the sheet holds today: names, plus an email for those who
choose an account. Store no passwords. Every game night can run without the app, from a CSV or
printable export. The code is open source, so the club's own coders can fix it.

### V. Named After the Club's Work

The code is split into modules named for what the club does, such as GameNights, Selection and
Seating. Outside services (BGG, sign-in, email) sit behind clearly drawn boundaries, and each
fact has exactly one owning module.

## Technology and Constraints

- C# on .NET (current LTS), a modular monolith: one deployable with strict module boundaries.
- One Blazor Web App, responsive and installable as a PWA; ASP.NET Core minimal APIs.
- SQLite with EF Core everywhere, one database file per deployment; one DbContext and migrations
  per module. SQL Server as a second engine was removed by the approved 2026-12-09 decision.
- Sign-in through Auth0 (Google, Microsoft or an email code); no password storage. Accounts are
  identified by provider and subject, never by email (approved 2026-12-11, FR-027b). The separate
  optional notifications email is not an account-matching key; test-only scenario prelinks remain
  the explicit FR-038d exception.
- SMTP email through the club's own account, off until configured in the app; browser Web Push
  is also in Slice 1 (FR-056). SignalR supplies live updates. SMTP replaced Azure Communication
  Services by the approved 2026-12-08 decision.
- BGG data through a cached, throttled adapter, refreshed on a schedule, never on page load.
- .NET Aspire for local development only; Bicep under `infra/` is the single source of truth
  for Azure. Deployment secrets live in Key Vault; club secrets entered in the app are stored
  encrypted. No secret is ever in the repository.
- `Build.ps1` is the one entry point developers and CI both run; CI is GitHub Actions.
- Linux App Service B1, always on, is the chosen host (docs/design.md, Technology choices).

## Architecture Rules

- One club per deployment, with its own database: no use case, query or domain event carries a
  club id.
- The API is the only way into the app. Every use case and query is an API operation of its
  capability; sign-in, the open link, privacy and audit are enforced there. An option adds
  operations only through its capability's slot, by exception.
- The app has two front ends, both clients of the API and nothing else: the screens (UX for
  people, `.Razor`) and the MCP server (UX for AI, `.Mcp`). Each is designed around the journeys
  of the people it serves, not around API operations.
- Each capability is a folder, `src/<Capability>/`, holding its core project (rules, use cases,
  data and API endpoints), its `.Contracts` project (the only code shared across the API:
  requests, responses, events, queries and the slot interfaces options implement), and its
  `.Razor` and `.Mcp` front ends.
- Each option is a folder, `src/<Capability>/<Slot>/<Name>/`, holding
  `GameKnights.<Capability>.<Slot>.<Name>` (its rules, settings, messages, data and its journey
  list) and `.Razor` and `.Mcp` projects when it has those journeys. Every journey moment is
  served by both front ends unless marked otherwise with a reason; a parity test checks it.
- No front-end project references server code; an option references only its capability's
  `.Contracts` and the SharedKernel; only the hosts reference options. Architecture tests check
  all three.
- Hosts (API, Web, MCP, Workers and the one deployable) live under `src/Hosts/`; one deployable
  until something needs more.
- Every capability, slot and option folder has a README; the parts that describe code (settings,
  phases, messages, journeys, the slot's options) are generated from it, and a test fails if one
  is missing or out of date.
- No option is chosen in code: a game night's settings snapshot names the option for every slot.
- Options are contributed by pull request to this repository. Each must pass its slot's test kit
  and the architecture tests, and ships turned off until a club chooses it.
- Queries go one way: People ← Membership ← Games ← Library ← Play history ← Tastes ←
  GameNights ← Selection ← Seating ← Notifications. No module calls another module's use case;
  cross-module change is a chain of domain events or a screen in GameKnights.Api/Screens.
- Each use case commits to one module's DbContext, with its outbox; handlers are idempotent.
- Every outside service sits behind a driven port with an in-memory fake in `tests/Fakes`.
- Domain and Application reference no EF Core, ASP.NET Core or SignalR. Architecture tests
  enforce these rules.

## Development Workflow

- Work follows Spec Kit: specify, plan, tasks, implement. Each plan checks itself against the
  principles and architecture rules and justifies any deviation.
- Definition of done: a change is done when its rules have unit or property tests, the
  architecture tests pass, any affected journey passes end to end, migrations apply to a copy of
  production data, and `./Build.ps1 -Target E2E` passes locally and in CI, and the deployed app
  is usable for it: from a fresh deployment, a person can reach and use the change through the
  app's own screens and links, with no seed data, database edits or hand-run scripts, and Martin
  has tried it on the deployed site.
- Nothing is deployed, and nothing is done, until it has been tested and validated: its automated
  tests pass; the architecture checks pass for Screaming Architecture (folders and names say what
  the club does), Hexagonal Architecture (the core depends on no infrastructure; adapters sit
  behind ports) and the Modular Monolith (each module keeps to its own boundary and talks to others
  only through their contracts); and it has been checked by hand that it works, that it looks as
  the approved design shows on a phone and a desktop, and that it is done well. A change that fails
  any of these is not deployed.
- Parity: every journey moment any change adds or changes is an API operation, is served by the screens
  (`.Razor`) and, for anyone with an account, by the MCP server (`.Mcp`), unless the journey list
  marks it otherwise with a reason; the parity test passes. People without an account use the
  screens through the club's link; the MCP server needs an account.
- Work is ordered in vertical slices so the deployed app is usable after every slice. A slice is
  built only when everything a person needs to reach it already works on a fresh deployment,
  starting with how the first organiser gets in. Each slice is deployed and tried before the next
  starts.

## Governance

- The design doc (`docs/design.md`) and this constitution override other practice in this repository; where they
  differ, the design doc is primary and this constitution is brought into line with it.
- Changing a principle needs the organisers' agreement and a new ratification date.
- Versioning follows semantic versioning: MAJOR for removed or redefined principles or
  governance, MINOR for new principles or sections, PATCH for wording fixes.
- Every spec, plan and review checks compliance with the principles and architecture rules.

**Version**: 2.1.1 | **Ratified**: 2026-12-07 | **Last Amended**: 2026-12-11

Patch 2.1.1 reconciles technology and identity wording with the already approved design decisions;
it does not change the five core principles or waive any acceptance gate.
