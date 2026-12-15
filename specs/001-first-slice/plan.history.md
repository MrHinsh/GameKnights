# plan.md history

Superseded versions of plan.md, kept whole so nothing is lost. Newest first.

## 2026-12-09: plan.md as it stood before the journey-moment plan (dated 2026-12-07, reconciled 2026-12-09)

# Implementation Plan: First Slice — Run the Weekly Game Night Without the Sheet

**Branch**: `001-first-slice` | **Date**: 2026-12-07 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/001-first-slice/spec.md`; architecture from
`docs/archive/design.md` (primary) and `.specify/memory/constitution.md` v2.0.0.

## Summary

Reconciled with the code and the decisions of 2026-12-09: "the open link" is now the one club link;
sign-in is Auth0, email is SMTP, and the deployed database is a SQLite file on App Service B1.
Where this plan first said otherwise, the change is noted in place.

Run SSBG's weekly Democracy cycle in the app: registration and ranked voting through the club link with no
account, email-code sign-in for organisers and for members who want an account (hosts need none,
decided 2026-12-09: they nominate through the club link), nominations with cached BGG lookup, a
tutorial link and a teaching choice per game, the newcomer flag, placement rules chosen by the
organiser and applied on top of any table building strategy (Keep-apart pairs, Newcomers off heavy
games, Newcomers at teaching tables, Players who need a teach at teaching tables; decided 2026-12-09),
a voter's optional "Needs a teach" or "Knows the game" for each game they list, plain-language help on every screen, phases that close
when the organiser decides or on a schedule, table
building By hand or with Borda on a Build tables screen (each game's points and Voters by game under every strategy, drag and drop plus buttons)
with an explicit Publish, the tables on the club link, email phase reminders plus a copyable
WhatsApp reminder, and CSV and printable exports. Voting only collects ballots; the games that run
and the seats are decided together at table building, in Seating. Built as the design doc's .NET
modular monolith, but only the seven modules this slice needs; STV table building, Sortition,
reserves, library and tastes wait for later features.

## Technical Context

**Language/Version**: C# 14 on .NET 10 (current LTS)

**Primary Dependencies**: ASP.NET Core minimal APIs; Blazor Web App (interactive server render
mode for the organiser's Build tables screen, static SSR plus small interactive islands for the club link's
pages); EF Core 10 (SQLite and SQL Server providers); SignalR (live vote counts only); .NET Aspire (local);
Auth0 (OIDC, email one-time code, Google, Microsoft; it replaced Entra External ID on 2026-12-08,
research R3); email by SMTP (it replaced Azure Communication Services Email on 2026-12-08);
ASP.NET Core Data Protection (signed links)

**Storage**: SQLite in Azure (one file per deployment), SQL Server locally; one DbContext, outbox and inbox per module (schemas on SQL Server only)

**Testing**: xUnit, FsCheck (property tests), NetArchTest (architecture tests),
Aspire.Hosting.Testing starting the AppHost's Azure SQL resource on WSL Containers (integration), Playwright for .NET (end to end), `TimeProvider` fakes

**Target Platform**: Linux container on Azure; browsers on phones (iOS Safari 16.4+, Android
Chrome) and laptops; installable PWA

**Project Type**: Web application, single deployable (modular monolith)

**Performance Goals**: Club link register-and-vote under 60 s for a first-time phone user
(SC-001); vote-close spike of ~50 members in 10 minutes with page responses under 1 s

**Constraints**: No passwords; no club id on rows; one use case writes one DbContext; Domain and
Application free of EF Core, ASP.NET Core and SignalR; BGG calls throttled through one leased
worker; WCAG 2.2 AA; every drag has buttons

**Scale/Scope**: One club, ~50 participants a week, ~15 offered games, ~12 tables; ~10 screens

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Rule | How this plan meets it | Status |
|---|---|---|
| I. No harder than the sheet | Club link: name (or pick from list) → Register → rank; no sign-in screen on that path | Pass |
| II. Rules, not AI | Table building strategies are pure domain functions that give the same tables for the same ballots and seed; By hand is the organiser's own choice; no AI anywhere | Pass |
| III. Organisers have the final say | Organiser use cases override registrations, votes, hosts and seats at any time; all auditable events go to Membership's audit trail | Pass |
| IV. Keep data small, keep it fixable | Name-only = name; account = name + email; no passwords; CSV and print exports | Pass |
| V. Named after the club's work | Modules People, Membership, GameNights, Selection, Seating, Games, Notifications; BGG, sign-in, email behind driven ports | Pass |
| Architecture: one club per deployment | No ClubId column or parameter anywhere | Pass |
| Architecture: dependency direction | Only the left-to-right query order from the constitution; cross-module change by domain events | Pass |
| Architecture: one DbContext per use case, outbox | Each module's Adapters owns its DbContext with Outbox and Inbox tables | Pass |
| Architecture: fakes for every driven port | `tests/Fakes` holds IGameReference, IIdentifyMembers, INotificationChannel, IClubLinks (in place of IGameNightLinks and ITableLinks since the one club link, 2026-12-09), ILiveVotes, IOutbox fakes | Pass |
| Definition of done | Build.ps1 targets Test, IntegrationTest, E2E planned from the first task | Pass |
| TODO(HOSTING) | Not needed to build this slice; Bicep targets Container Apps by default and can swap (research R9). Decided since: App Service B1, with no switch in the Bicep (docs/archive/design.md, Technology choices) | Decided |

Post-design re-check (after Phase 1): still passes; no violations, so Complexity Tracking is empty.

## Project Structure

### Documentation (this feature)

```text
specs/001-first-slice/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── http-api.md
│   └── domain-events.md
└── tasks.md             # next: /speckit-tasks
```

### Source Code (repository root)

```text
Build.ps1
infra/                       main.bicep, vault.bicep, Auth0.ps1, environments/<name>.json (public names only)
Setup-Environment.ps1
src/
  README.md                         capabilities in one line each; how a request flows
  SharedKernel/
    GameKnights.SharedKernel/       PersonId, GameId, GameNightId, Result, ApiResult and its HTTP mapping
                                    (Api/), current-member port, events, outbox (Data/ for the EF base),
                                    live-updates port (LiveUpdates/)
    LiveUpdates/SignalR/            GameKnights.SharedKernel.LiveUpdates.SignalR (hub at /hubs/votes)
  People/                           GameKnights.People (Domain/, Application/, Data/; Api/ where a
                                    capability has operations of its own), GameKnights.People.Contracts
    SignIn/Auth0/  SignIn/Development/   GameKnights.People.SignIn.Auth0, .Development
  Membership/                       … (club settings and look, roles, audit trail); .Razor: members page
  Library/                          … (BGG cache, playing-time fit; the design's Games); .Razor: game card
    Reference/Bgg/  Reference/Recorded/   GameKnights.Games.Reference.* (names kept for the Games split)
  GameNights/                       … (series, game night, registration); .Razor: the club link's game night page
    Links/DataProtection/
  Selection/                        … (phases, nominations, ballots, games that run; resolves each slot's option by name);
                                    .Razor: phase banner
    Modes/Democracy/                GameKnights.Selection.Modes.Democracy (preset naming each stage's option)
    HostSelection/Volunteer/        GameKnights.Selection.HostSelection.Volunteer, .Razor (host call page)
    GameOffering/HostPicks/         GameKnights.Selection.GameOffering.HostPicks, .Razor (nominate area)
    ParticipantChoice/RankedChoice/ GameKnights.Selection.ParticipantChoice.RankedChoice, .Razor (edit picks area)
    VoteScoring/Borda/  VoteScoring/Stv/   GameKnights.Selection.VoteScoring.*
  Seating/                          … (tables, seats, draft vs published plan); .Razor: Build tables
    Approaches/AllocatorWithReview/ GameKnights.Seating.Approaches.AllocatorWithReview
    Allocators/Manual/              GameKnights.Seating.Allocators.Manual
    Analyses/                       slot only (ITableAnalysis); no analysis built yet
    PlacementRules/                 planned, not created yet (tasks T157 to T164): one folder per rule,
                                    KeepApart/, NewcomersOffHeavyGames/, NewcomersAtTeachingTables/
  Notifications/                    … (messages, channel preferences); .Razor: my emails
    Channels/Email/
  Hosts/
    GameKnights.Api/                Maps each capability's Api/ and the screens composed across
                                    capabilities (Screens/, Endpoints/); club cookie sign-in with the
                                    sign-in strategies (one /sign-in), the club link, notices, privacy;
                                    /openapi/v1.json
    GameKnights.Api.Client/         IClubApi and HttpClubApi; views of cross-capability screens (Screens/);
                                    each capability's responses are in its Contracts
    GameKnights.Web/                Screen host: App, Routes, layout, Home, Notice, NotFound, Error, dashboard;
                                    wwwroot/app.css, themes/<theme>/, fonts/; serves every .Razor
    GameKnights.Workers/            Outbox dispatcher, minute worker, message worker
    GameKnights.Host/               The deployable: composes Api, Web and Workers, the database and strategies
    GameKnights.AppHost/            Aspire
    GameKnights.ServiceDefaults/
tests/
  Unit/ Property/ Architecture/ Integration/ E2E/ Perf/ Fakes/
```

**Structure Decision**: The design doc's layout, limited to the seven modules this slice needs.
Tastes and PlayHistory projects are not created until a feature needs them; Games and Library stay one project, GameKnights.Library, until a feature needs them apart.

## Complexity Tracking

No constitution violations to justify.
