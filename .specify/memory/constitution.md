# BoardGameClub Constitution

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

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

### VI. Help on Every Screen

Every screen has plain-language help: what it is for, what to do next and what each choice means.
No technical skill is assumed, and no account is needed to read it.

### VII. Login Required Is Shown, Not Hidden

A feature that needs an account is visible, locked and marked "Login required". Nothing in the
weekly cycle (register, nominate, vote, see your table) is ever locked.

### VIII. Open Votes, Private Reasons

Picks are open, shown with each person's "Your name". Teach
answers, keep-apart pairs and the reasons behind a seat are seen only by those who need them.

### IX. Parity

Every journey moment any change adds or changes is an API operation, is served by the screens
(`.Razor`) and, for anyone with an account, by the MCP server (`.Mcp`), unless the journey list
marks it otherwise with a reason; the parity test passes on every commit. People without an
account use the screens through the club's link; the MCP server needs an account.

### X. Two Working Options at Every Extension Point

Every extension point has at least two working options, chosen by a club's settings, never by
code: a game night's settings snapshot names the option for every slot.

### XI. One Club per Deployment

Each deployment serves one club with its own database; no use case, query or domain event carries
a club id. Another club runs its own copy, configured, not changed.

### XII. Accessible on Phone and Desktop

WCAG 2.2 AA. Every drag has a button that does the same. Phone and desktop are the same pages. No
page names a colour or font; every page uses the shared layout and theme roles.

### XIII. No Design, No Page

No page is built until Martin has approved its design at phone and desktop, and an approved design
is reconciled into the spec before the next design is shown.

### XIV. The App Carries the Workflow, Not the Conversation

Conversation stays in the club's own channels, such as WhatsApp. The app has no free-text comments
and takes no payments.

### XV. Free and Open Source

MIT licensed, with no fees or ads. Each club pays its own hosting and uses its own BGG token.

## Technology and Constraints

- C# on .NET (current LTS), a modular monolith: one deployable with strict module boundaries.
- One Blazor Web App, responsive and installable as a PWA; ASP.NET Core minimal APIs.
- SQLite with EF Core, one database file per deployment, everywhere: local development, tests and Azure;
  one DbContext and migrations per module. No other database engine is supported.
- Sign-in through Auth0 (Google, Microsoft or an email code); no password storage. Accounts are
  identified by provider and subject, never by email (approved 2026-12-11, FR-027b). The separate
  optional notifications email is not an account-matching key; test-only scenario prelinks remain
  the explicit FR-038d exception.
- SMTP email through the club's own account, off until configured in the app; browser Web Push
  is also in Slice 1 (FR-056). SignalR supplies live updates. SMTP replaced Azure Communication
  Services by the approved 2026-12-08 decision.
- BGG data through a throttled adapter: each game loaded once and kept permanently, members' collections read on a schedule, and never on page load.
- .NET Aspire for local development only; Bicep under `infra/` is the single source of truth
  for Azure. Deployment secrets live in Key Vault; club secrets entered in the app are stored
  encrypted. No secret is ever in the repository.
- `Build.ps1` is the one entry point developers and CI both run; CI is GitHub Actions.
- Linux App Service B1, always on, is the chosen host (docs/archive/design.md, Technology choices).

## Architecture Rules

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

- Work follows the Definition of Workflow in `.specify/memory/workflow.json`; each item is checked
  against these principles when it is refined and again when it is specified, and each plan runs
  the Constitution Check and justifies any deviation. Each item reconciles the docs, the guides and every README it affects before it merges.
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
- Work is ordered in vertical slices so the deployed app is usable after every slice. A slice is
  built only when everything a person needs to reach it already works on a fresh deployment,
  starting with how the first organiser gets in. Each slice is deployed and tried before the next
  starts.

## Governance

- This constitution overrides other practice in this repository. `docs/specs/` describes the
  approved product, and the code must agree with it.
- Changing a principle needs the organisers' agreement and a new ratification date.
- Versioning follows semantic versioning: MAJOR for removed or redefined principles or
  governance, MINOR for new principles or sections, PATCH for wording fixes.
- Every spec, plan and review checks compliance with the principles and architecture rules.

**Version**: 3.0.2 | **Ratified**: 2026-12-07 | **Last Amended**: 2026-12-27

3.0.0 adds principles VI to XV (each now stated once, replacing the matching architecture and
workflow bullets), makes this constitution primary over the design doc, and checks every item
against the principles in the Definition of Workflow. Agreed by Martin as organiser, 2026-12-15.
