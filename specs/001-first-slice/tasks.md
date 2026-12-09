# Tasks: First Slice — Run the Weekly Game Night Without the Sheet

**Input**: `specs/001-first-slice/` — plan.md, spec.md, research.md, data-model.md, contracts/,
quickstart.md; architecture rules in `.specify/memory/constitution.md` and `docs/design.md`.

**Tests**: Included. The constitution's Definition of done requires unit or property tests for
every rule, architecture tests, and end-to-end journeys.

**Format**: `- [ ] [ID] [P?] [Story?] Description with file path`. `[P]` = can run in parallel.
Module paths in tasks ticked before Phase 12 are `src/Club/<Module>/<Module>.<Layer>/` (Layer =
Domain, Application, Contracts, Adapters), `src/App`, `src/Web` and `src/Infrastructure`: they
record where the code was first written. Since Phase 12 (T113 to T128) the code is in
`src/<Capability>/GameKnights.<Capability>/` (Domain/, Application/, Data/, Api/), its `.Contracts`
and `.Razor` projects, strategies in `src/<Capability>/<ExtensionPoint>/<Name>/`, and the hosts in
`src/Hosts/GameKnights.Api`, `.Web`, `.Workers` and `.Host`; unticked tasks are read in that layout.

**What is built (reconciled on 2026-12-09 with the code as committed at 9e42d87; work not yet
committed then, such as series and scheduling, table building strategies and the MCP host, is not
counted)**: a task is ticked only when the code meets all of it. Where code meets part of an unticked task, a "Partial" line under it says what
exists and what is missing. `compliance.md` in this folder lists each requirement's status.
Reconciled again on 2026-12-09 with the code as committed at 94597c4, for the work that was not
counted above: series, one-off nights, phases that close by hand and their screens (a408d79,
94597c4), Build tables with By hand, Borda and STV (43eab9c, 1e6ff4d) and the MCP server with the
parity test (087565e, 4401d93, 19cee80). `compliance.md` was written against 9e42d87: what it says of
FR-008 to FR-011, T019 and T020 describes the code before a408d79.
The words "open link", "invite link" and "tables link" in ticked tasks record what was built
before the one club link (T174, 2026-12-09) replaced all three.

**Vocabulary (2026-12-09)**: extension points have strategies, and stage 4 is Table building, owned
by the Seating module. Ticked tasks keep the words they were built under, as a record: where one
says "policy" or "option" it means a strategy, and where one says scoring, scores or "games that
run" in Selection it describes what Phase 13 reworks.

## Phase 1: Setup

- [X] T001 Create solution `BoardGameClub.sln` and folders `src/Club`, `src/Infrastructure`, `src/Web`, `src/App`, `src/AppHost`, `src/ServiceDefaults`, `tests`, `infra` per plan.md
- [X] T002 Add `global.json` (.NET 10 SDK), `Directory.Build.props` (nullable, warnings as errors, analyzers) and `Directory.Packages.props` (central package versions) at repo root
- [X] T003 [P] Create `src/Club/SharedKernel/SharedKernel.csproj` with `PersonId`, `GameId`, `GameNightId` strongly typed ids
- [X] T004 [P] Create Domain, Application, Contracts and Adapters projects for People, Membership, Games, GameNights, Selection, Seating and Notifications under `src/Club/`, with references allowed by the constitution's dependency direction only
- [X] T005 [P] Create `src/App/App.csproj` (ASP.NET Core host), `src/Web/Web.csproj` (Razor class library), `src/ServiceDefaults`, `src/AppHost` (Aspire with SQL Server, SMTP catcher containers)
- [X] T006 [P] Create test projects `tests/Unit`, `tests/Property` (FsCheck), `tests/Architecture` (NetArchTest), `tests/Integration` (Aspire.Hosting.Testing), `tests/E2E` (Playwright), `tests/Fakes`
- [X] T007 Write `Build.ps1` with targets Restore, Build, Test, IntegrationTest, E2E, Package, Plan, Deploy, Smoke, Run, Perf per docs/design.md "Build.ps1"
- [X] T008 [P] Add `.github/workflows/ci.yml` calling `./Build.ps1 -Target E2E`
- [X] T009 [P] Add `.editorconfig` and `.gitignore` for .NET at repo root

## Phase 2: Foundational (blocks every story)

- [X] T010 Write architecture tests in `tests/Architecture/BoundaryTests.cs`: Domain/Application free of EF Core, ASP.NET Core, SignalR; modules reference only others' Contracts; Contracts reference only SharedKernel; query direction People ← Membership ← Games ← GameNights ← Selection ← Seating ← Notifications; only App references Adapters/Infrastructure
- [X] T011 [P] Define `IOutbox`, `IDomainEvent`, `IAuditableEvent` (actor, channel) in `src/Club/SharedKernel/Events/`
- [X] T012 Implement per-module outbox and inbox tables plus base DbContext helper in `src/Club/SharedKernel.Adapters/OutboxDbContextBase.cs`
- [X] T013 Implement the outbox dispatcher (commit order per module, idempotent inbox) in `src/App/Dispatch/OutboxDispatcher.cs`
- [X] T014 [P] Integration test for outbox/inbox delivery-at-least-once in `tests/Integration/OutboxTests.cs`
- [X] T015 [P] Register `TimeProvider` and a controllable fake in `tests/Fakes/FakeTimeProvider.cs`
- [X] T016 Implement `Person` (data-model.md Person.DisplayName, Person.Kind, Person.Email) and PeopleDbContext in `src/Club/People/`
- [X] T017 Implement `ClubSettings` (data-model.md ClubSettings.*) and `Membership` (Membership.Role, Membership.Status) with MembershipDbContext in `src/Club/Membership/`
- [X] T018 Implement `AuditEntry` (data-model.md AuditEntry.Channel) and the handler writing every `IAuditableEvent` in `src/Club/Membership/Membership.Application/Audit/`
  - The audit trail viewer (FR-031) has no task of its own; it is built (2026-12-09; 25e3582): `GET /api/audit?night=&person=&kind=&from=&to=&page=&pageSize=`, organisers only (`AuditEndpoints.cs`, `AuditScreen.cs`, `FindAuditAsync` in Membership), the screen `/organiser/audit` in the organiser menu, and the MCP tool `get_audit_log`; E2E `tests/E2E/AuditJourneyTests.cs` (filter by person, kind and date; a member refused). Missing: a test that club link votes, proxy changes and seat overrides each reach the trail with their actor and channel (SC-006); only role changes are checked against the audit trail today (`RoleChangeTests`).
- [X] T019 Implement `GameNight` (data-model.md GameNight.Status, GameNight.Capacity as an optional attendee limit, none by default) and GameNightsDbContext in `src/GameNights/GameKnights.GameNights/`; organiser use case "Schedule a game night" (`IScheduleGameNight`), which the seed data uses, with the one-off night as its way in from the app (T070)
  - Reworded 2026-12-09 to what is built at 94597c4; not a gap. As first written: "Implement `GameNight` (data-model.md GameNight.Status, GameNight.Capacity, GameNight.OpenLinkVersion) and GameNightsDbContext in `src/Club/GameNights/`; organiser use case "Create a game night" by hand". What changed: `OpenLinkVersion` went with the one club link (728759d, T174; migration `OneClubLink`); `Capacity` was a default of tables × average table size that refused registrations, and is now optional, refusing only at a limit the club set (a408d79, FR-011, T144; migration `SeriesAndOptionalCapacity` keeps stored capacities); a night is made by hand through `POST /api/game-nights` and the One-off night screen (94597c4), and by a series.
- [X] T020 Implement `Phase` (data-model.md Phase.Kind, Phase.State) and set up a night's phases on GameNightOpened from the phase times the event carries (`SetUpPhases`): none unless the club, the series or the night has a phase schedule, so by default each phase closes when the organiser closes it and the next opens then, in `src/Selection/GameKnights.Selection/Domain/Phases/Phase.cs` and `Application/SelectionApplication.cs`
  - Reworded 2026-12-09 to what is built at 94597c4; not a gap. As first written: "Implement `Phase` (data-model.md Phase.Kind, Phase.State) and phase deadlines set on GameNightOpened in `src/Club/Selection/Selection.Domain/Phases/`". What changed: the deadlines were fixed in code (`PhaseTiming`: host call closes 5 days before the night, voting 4), which contradicted FR-009; a408d79 removed `PhaseTiming`, made `Phase.ClosesAt` optional (empty means closed by hand) and kept stored deadlines as scheduled closes (migration `PhasesCloseByHand`); tests in `tests/Unit/Selection/PhaseTests.cs`. The rest of the rework is T148.
- [X] T021 [P] Implement `Game` (data-model.md Game.*) with GamesDbContext and "Find a game" against cache in `src/Club/Games/`
- [X] T022 [P] Define driven ports `IGameReference`, `IIdentifyMembers`, `INotificationChannel`, `IGameNightLinks`, `ITableLinks`, `ILiveVotes` in each owning module's Application and fakes in `tests/Fakes/`
- [X] T023 Implement development sign-in and the recorded BGG stub in `src/Infrastructure/Development/`
- [X] T024 Wire modules, ports and adapters in `src/App/Program.cs`; seed a sample club, two organisers, ten members and one game night with offered games in `src/App/Seed/SampleClub.cs`
- [X] T025 [P] Shared layout, phone-first styles and accessible components (buttons for every drag) in `src/Web/Shared/`

**Checkpoint**: `./Build.ps1 -Target Test` passes; the app runs under Aspire with a seeded night.

## Phase 3: User Story 1 — Register and vote from one link, no account (P1) 🎯 MVP

**Goal**: anyone registers and ranks games from the club link with no account (worded "the open link", one per night, until T174).
**Independent test**: open the club link signed out, choose the seeded night, register and rank 3 games;
the organiser sees them (quickstart 1–3).

- [X] T026 [P] [US1] Unit tests for the same-name rule (data-model.md Person.DisplayName; FR-001a) in `tests/Unit/People/DisplayNameTests.cs` — *Usable from slice 2*
- [X] T027 [P] [US1] Unit tests for ballots: one state per game, rank limit, editable until voting closes (data-model.md Ballot.Ranks, Ballot.Ok, Ballot.No) in `tests/Unit/Selection/BallotTests.cs` — *Usable from slice 2*
- [X] T028 [P] [US1] Unit tests: open link refused for Account persons, replaced or closed links (FR-003, FR-004) in `tests/Unit/GameNights/OpenLinkTests.cs` — *Usable from slice 2*
- [X] T029 [US1] Implement "Add a name-only member" publishing NameOnlyMemberAdded in `src/Club/People/People.Application/AddNameOnlyMember.cs` — *Usable from slice 2*
- [X] T030 [US1] Implement `Registration` (data-model.md Registration.Channel, Registration.Withdrawn) and Register/Withdraw use cases with capacity refusal in `src/Club/GameNights/GameNights.Application/Registration/` — *Usable from slice 2*
- [X] T031 [US1] Implement Data Protection open-link tokens with version (research R2) in `src/Infrastructure/DataProtection/GameNightLinks.cs` — *Usable from slice 2*
  - Changed by T174 (728759d): the token is now the club link's, naming the club link's version, in `src/GameNights/Links/DataProtection/`; there is no token per night.
- [X] T032 [US1] Implement `Ballot` and "Rank offered games" publishing VotesChanged (actor, channel) in `src/Club/Selection/Selection.Application/Voting/` — *Usable from slice 2*
- [X] T033 [US1] Implement open-link endpoints per contracts/http-api.md "Open link" in `src/App/Endpoints/OpenLinkEndpoints.cs` — *Usable from slice 2*
- [X] T034 [US1] Implement ranked-count query and SignalR `RankedCounts` (counts only, FR-018) in `src/Infrastructure/SignalR/VotesHub.cs` — *Usable from slice 2*
- [X] T035 [US1] Build the open-link page: name picker/new name, Register, rank with drag and Up/Down buttons, OK/no marks in `src/Web/Pages/OpenLink/GameNightPage.razor` — *Usable from slice 2*
- [X] T036 [US1] E2E journey "register and vote in under 60 s" in `tests/E2E/OpenLinkJourneyTests.cs` — *Usable from slice 2*

## Phase 4: User Story 2 — Organiser builds tables and publishes them (P1)

**Reworked by Phase 13 (2026-12-09)**: scoring at voting time and Selection's games that run give way to table building in Seating. The lines below record what was built.

**Goal**: scores, games that run, manual seating, explicit Publish, and the published tables seen without signing in (first built as a read-only tables link; on the club link since T174).
**Independent test**: with seeded ballots, score, seat by hand, publish, open the club link on the
night signed out (quickstart 6–9).

- [X] T037 [P] [US2] Unit tests for Borda with weights 3, 2, 1, OK 0.5, unmarked 0 (FR-019) in `tests/Unit/Selection/BordaTests.cs` — *Usable from slice 4*
- [X] T038 [P] [US2] Unit tests for STV: per-game quota from minimum players, Gregory surplus transfer, elimination ties (research R4) in `tests/Unit/Selection/StvTests.cs` — *Usable from slice 4*
- [X] T039 [P] [US2] Property tests: Borda and STV order-independent (FR-020) in `tests/Property/ScoringProperties.cs` — *Usable from slice 4*
- [X] T040 [P] [US2] Unit tests for games that run: one game per host, preferred wins, minimum reachable (FR-021) in `tests/Unit/Selection/GamesThatRunTests.cs` — *Usable from slice 4*
- [X] T041 [P] [US2] Unit tests for seating: host at own table, seats ≤ max, one seat per person, publish warnings not blocking (data-model.md Table.Seats, Table.MaxPlayers) in `tests/Unit/Seating/SeatingPlanTests.cs` — *Usable from slice 4*
- [X] T042 [US2] Implement `VoteScoringPolicy` Borda and STV in `src/Club/Selection/Selection.Domain/VoteScoring/` — *Usable from slice 4*
- [X] T043 [US2] Implement "Choose the games that run" publishing GamesChosen and `ScoreResult` (data-model.md ScoreResult.GamesThatRun) in `src/Club/Selection/Selection.Application/GamesThatRun.cs` — *Usable from slice 4*
- [X] T044 [US2] Implement `SeatingPlan` draft/published (data-model.md SeatingPlan.Draft, SeatingPlan.Published) and SeatingDbContext in `src/Club/Seating/` — *Usable from slice 4*
- [X] T045 [US2] Implement Seating use cases: seat, move, unseat, override, Publish (TablesPublished with changed people) in `src/Club/Seating/Seating.Application/` — *Usable from slice 4*
- [X] T046 [US2] Implement organiser endpoints for scores, draft seating and publish per contracts/http-api.md in `src/App/Endpoints/SeatingEndpoints.cs` — *Usable from slice 4*
- [X] T047 [US2] Implement signed tables-link tokens and `/t/{tables}` page with first names only in `src/Infrastructure/DataProtection/TableLinks.cs` and `src/Web/Pages/Tables/ReadOnlyTables.razor` — *Usable from slice 4*
  - Removed by T174 (728759d): `/t/{tables}`, `ITableLinks` and `ReadOnlyTables` are gone; the published tables show on the club link, opened on the night, first names only. The tick records what was built.
- [X] T048 [US2] Build the organiser seating screen: scores, unseated list, drag and "Move to table…" buttons, preview, Publish with warnings in `src/Web/Pages/Organiser/Seating.razor` — *Usable from slice 4*
- [X] T049 [US2] Implement organiser override of registrations and ballots (proxy, audited; FR-027) in `src/App/Screens/OrganiserOverrides.cs` — *Usable from slice 4*
- [X] T050 [US2] E2E journey "seat, publish, re-publish notifies only changed" in `tests/E2E/SeatingJourneyTests.cs` — *Usable from slice 4*

## Phase 5: User Story 3 — Host nominates games with BGG lookup (P1)

**Goal**: signed-in members nominate up to 3 games found through BGG (name-only members too, through the club link, since T149).
**Independent test**: sign in, nominate 3 games, 4th refused (quickstart 4).

- [X] T051 [P] [US3] Unit tests for nominations: limit N, one preferred, min/max within BGG range, withdrawal moves votes up (data-model.md Nomination.Preferred, Nomination.MinPlayers, Nomination.MaxPlayers) in `tests/Unit/Selection/NominationTests.cs` — *Usable from slice 3*
- [X] T052 [P] [US3] Unit tests for playing-time fit warning (FR-014) in `tests/Unit/Games/PlayingTimeFitTests.cs` — *Usable from slice 3*
- [X] T053 [US3] Implement BGG XML API2 adapter with lease, 5 s throttle, 202/429 retry (research R7) in `src/Infrastructure/Bgg/BggGameReference.cs` — *Usable from slice 3*
- [X] T054 [US3] Implement "Refresh a game" on the minute worker with `ILease` in `src/Club/Games/Games.Application/RefreshGame.cs` — *Usable from slice 3*
- [X] T055 [US3] Implement `Nomination` and Nominate/Withdraw publishing GamesOffered/NominationWithdrawn in `src/Club/Selection/Selection.Application/Nominations/` — *Usable from slice 3*
- [X] T056 [US3] Implement member nomination endpoints and game search per contracts/http-api.md in `src/App/Endpoints/NominationEndpoints.cs` — *Usable from slice 3*
- [X] T057 [US3] Build the host call page with search by name or BGG link and game cards in `src/Web/Pages/HostCall.razor` — *Usable from slice 3*
- [X] T058 [US3] Integration test for the BGG adapter against recorded responses in `tests/Integration/BggAdapterTests.cs` — *Usable from slice 3*

## Phase 6: User Story 4 — Sign in and join the club (P2)

**Goal**: joining from the club link (first built as a separate invite link; the club link since T174), email-code sign-in, merge name-only members.
**Independent test**: open the club link and join by name; or choose "Sign in instead", sign in with an email code, join.

- [X] T059 [P] [US4] Unit tests for merge (PeopleMerged repoints ids) and the two-organiser rule (data-model.md Membership.Role) in `tests/Unit/People/MergeTests.cs` — *Usable from slice 3*
- [X] T060 [US4] Implement sign-in through the deployment's own Auth0 tenant (email OTP, Google, Microsoft; set up by `Setup-Environment.ps1`) with ASP.NET Core OpenID Connect in `src/App/Auth/Auth0SignIn.cs`; not yet tried against a live tenant
- [X] T061 [US4] Implement Sign in, Join the club, invite links in `src/Club/Membership/Membership.Application/Joining/` — *Usable from slice 3*
- [X] T062 [US4] Implement "Merge a name-only member" and PeopleMerged handlers in each module's Application — *Usable from slice 3*
- [X] T063 [US4] Implement open-link replace/close endpoints and organiser member screens in `src/App/Endpoints/MemberEndpoints.cs` and `src/Web/Pages/Organiser/Members.razor` — *Usable from slice 3*
  - Replaced by T174 (728759d): the per-night replace and close endpoints are gone; `GET /api/club-link` and `POST /api/club-link/reset` take their place, and there is no close. T061's invite links became the club link in the same commit.

## Phase 7: User Story 5 — Reminders that carry the link (P2)

**Goal**: phase emails for account holders; copyable WhatsApp reminder.
**Independent test**: "voting closes soon" email arrives in the SMTP catcher; reminder text holds the club link.

- [X] T064 [P] [US5] Unit tests for message selection by channel preference (data-model.md ChannelPreference) in `tests/Unit/Notifications/MessageRulesTests.cs` — *Usable from slice 5*
- [X] T065 [US5] Implement Notifications handlers for PhaseOpened, PhaseClosingSoon, TablesPublished, SeatChanged in `src/Club/Notifications/Notifications.Application/` — *Usable from slice 5*
- [X] T066 [US5] Implement Azure Communication Services email channel (SMTP locally) in `src/Infrastructure/Email/EmailChannel.cs` — *Usable from slice 5*
- [X] T067 [US5] Implement WhatsApp reminder text and copy button in `src/App/Screens/WhatsAppReminder.cs` and `src/Web/Pages/Organiser/Dashboard.razor` — *Usable from slice 5*
- [X] T068 [US5] Build "my messages" channel settings page in `src/Web/Pages/Me/Channels.razor` — *Usable from slice 5*
- [X] T090 [US3] Host player range and expansions on a nomination: domain and BGG expansion lookup, host-call editing, shown on the night's page and used by seating (FR-037; data-model.md Nomination.MinPlayers, Nomination.MaxPlayers, Nomination.Expansions) in `src/Club/Selection`, `src/Infrastructure/Bgg` and `src/Web/Pages/HostCall.razor` — *Usable from slice 3*
- [X] T089 [US1] Open votes: show everyone's ranked picks (first names) and, per game, who ranked it at what position, live over SignalR `RankedPicks` (FR-018, FR-032) in `src/App/Screens/OpenLinkScreen.cs`, `src/Infrastructure/SignalR/VotesHub.cs` and `src/Web/Pages/OpenLink/GameNightPage.razor` — *Usable from slice 2*

## Phase 8: User Story 6 — Game night series and one-off nights on the sheet's cycle (P2)

**Goal**: several series and one-off nights, each with its own selection mode; phases advance on time.
**Independent test**: time-travel test runs a full week of two series with different settings, including a BST change.

- [ ] T069 [P] [US6] Time-travel tests: two series each create their next night with their own settings snapshot, phases with a scheduled close open/close within a minute, idempotent, BST change; phases that close when the organiser decides (the default, T148) stay open however far the clock moves, in `tests/Unit/GameNights/WeeklyCycleTests.cs`
  - Partial (2026-12-09; a408d79): `tests/Unit/GameNights/WeeklyCycleTests.cs` covers two series each opening their own next night with their own venue, attendee limit and phase schedule, opening twice doing nothing more, every other week, skipped dates, an ended series, a one-off night moved and cancelled, nothing closing by itself with no schedule, a schedule counted back from the night, and the clocks going forward (30 March 2026); `tests/Unit/Selection/PhaseTests.cs` covers a scheduled close closing within a minute and announcing once, "closes soon" only for a scheduled close, and a phase closed by hand staying open however far the clock moves. Missing: the settings snapshot (T101), so no test that a night keeps its selection mode and settings after the series changes; the scheduled-close tests are in `PhaseTests.cs`, not the file named here.
- [ ] T070 [US6] Implement several `GameNightSeries` (data-model.md GameNightSeries.RRule, GameNightSeries.Venue, GameNightSeries.SelectionMode), one-off nights (data-model.md GameNight.SeriesId) and "Create the next occurrence" per series on the daily job in `src/GameNights/GameKnights.GameNights/Application/`
  - Partial (2026-12-09; a408d79, 94597c4): `GameNightSeries` (`Domain/GameNightSeries.cs`: every 1 to 8 weeks on a weekday, kept as a weekly RRULE, first and last night, skipped dates, its own venue, attendee limit and phase schedule or the club's) and one-off nights (`GameNight.SeriesId` empty), with create, edit, end, skip, unskip, cancel and move in `Application/Scheduling.cs`, all organiser-only and audited; `OpenNextNights` opens each active series' next night once it has no open night from today on, safe to run twice, on the minute worker (there is no daily job). API `/api/series` and `/api/game-nights`, screens and MCP tools in 94597c4. Missing: a selection mode per series and per night (T100) and the settings snapshot (T101); a table limit per series (the club's is used, T145); recurrences other than weekly. This replaces the "Not built" note of the same day, written against 9e42d87.
- [X] T071 [US6] Implement "Advance due phases" and the minute worker, closing only phases and registration whose close is scheduled and never a manual one (T148), in `src/Selection/GameKnights.Selection/Application/SelectionApplication.cs` and `src/Hosts/GameKnights.Workers/MinuteWorker.cs`
  - Done (2026-12-09; a408d79): a phase's state follows from its times (`Phase.StateAt`), so `AdvanceDuePhases` announces only a scheduled open or close and a phase with no close time stays open until the organiser closes it; registration closes at `GameNight.RegistrationClosesAt` when one is scheduled (`IsRegistrationOpen`) and otherwise by hand; `MinuteWorker` opens each series' next night, advances due phases and refreshes BGG games, each safe to run twice. Tests: `PhaseTests.By_default_the_host_call_opens_now_and_stays_open_however_far_the_clock_moves`, `A_scheduled_close_closes_within_a_minute_and_announces_once`, `WeeklyCycleTests.With_no_schedule_nothing_closes_by_itself`, `A_series_schedule_is_counted_back_from_the_night`. The earlier "Partial" note (fixed `PhaseTiming` close times, no manual close, registration not handled) described the code at 9e42d87.
- [ ] T072 [US6] Implement phase close/extend/reopen (close is how a phase ends by default, T148), registration close/reopen, and cancel/move game night with notices in `src/Hosts/GameKnights.Api/Endpoints/PhaseEndpoints.cs`
  - Partial (2026-12-09; a408d79, 94597c4): close, open now, extend and reopen for the host call, voting and registration through `POST /api/game-nights/{id}/phases/{kind}/close|open|reopen|extend` (`src/Hosts/GameKnights.Api/Endpoints/NightControlEndpoints.cs`; there is no `PhaseEndpoints.cs`), registration also at `/registration/close|reopen|extend`, and cancel and move at `/cancel` and `/move` (`src/GameNights/GameKnights.GameNights/Api/GameNightsApi.cs`); organiser-only, audited (PhaseChanged, RegistrationWindowChanged, GameNightCancelled, GameNightMoved), with host call and voting changes refused once tables are published; on the Nights screen (`/organiser/nights`) and as MCP tools; E2E in `tests/E2E/SchedulingJourneyTests.cs` (closing voting by hand; a phase extended, closed and reopened; cancel and move are unit-tested in `WeeklyCycleTests.cs`, not in the browser). Missing: the notices. Nothing in Notifications handles GameNightCancelled or GameNightMoved, so nobody is told when a night is cancelled or moved. The earlier note's other gaps (no API route or screen, no registration close and reopen) are closed.
- [ ] T073 [US6] Build the club defaults, series list and editor, one-off night and selection-mode picker screens from the approved design boards in `src/Web/Pages/Organiser/`
  - Partial (2026-12-09; 94597c4): design boards 11 to 15 are built: Club settings (`/organiser/club`, `src/Hosts/GameKnights.Web/Pages/Organiser/ClubSettings.razor`: name, venue, usual day, times, table limit, attendee limit and phase schedule), Series list and editor (`/organiser/series`), One-off night (`/organiser/nights/new`) and Nights with night control (`/organiser/nights`), the last three in `src/GameNights/GameKnights.GameNights.Razor/Pages/Organiser/` with the shared `PhaseScheduleEditor.razor`. Not built: board 11's selection mode, table building, points and placement sections, and so the selection-mode picker on any of the screens (T100, T136, T158).

## Phase 9: User Story 7 — The night runs without the app (P3)

**Goal**: CSV and printable exports.
**Independent test**: export a published night and run it from paper.

- [X] T074 [P] [US7] Unit tests for CSV content and escaping in `tests/Unit/Exports/CsvExportTests.cs`
  - Done (2026-12-09; 07a603c): quoting only when needed, a field a spreadsheet would run as a formula kept as text, rows ending CRLF with comma-separated fields, and UTF-8 with a byte order mark, against `Csv` in SharedKernel. The columns and rows of the two exports themselves (the header, a person's picks) are asserted in the browser, in `tests/E2E/ExportJourneyTests.cs`, not in this unit file.
- [X] T075 [US7] Implement registrations and tables CSV exports (UTF-8 with BOM) in `src/App/Screens/Exports.cs`
  - Done (2026-12-09; 07a603c): `GET /api/game-nights/{id}/exports/registrations.csv` and `/tables.csv`, organisers only, in `src/Hosts/GameKnights.Api/Screens/ExportsScreen.cs` and `Endpoints/ExportEndpoints.cs` (the path above is the old layout), with `GET /api/game-nights/{id}/exports` for the night's sheet; `ExportRegistrationsCsvAsync`, `ExportTablesCsvAsync` and `GetNightSheetAsync` in `ClubApi.Exports.cs`; links under "On paper" on Build tables and Night control; MCP tools `export_registrations_csv` and `export_tables_csv`; E2E `An_organiser_downloads_the_CSV_exports_and_prints_the_night` and `A_member_cannot_export_a_night`.
- [X] T076 [US7] Build print view with print stylesheet in `src/Web/Pages/Organiser/Print.razor`
  - Done (2026-12-09; 07a603c): `/organiser/nights/{id}/print` in `src/Seating/GameKnights.Seating.Razor/Pages/Organiser/PrintNight.razor` (the path above is the old layout): the published tables and everyone registered with their picks, with print rules in `app.css` that leave out the top bar and buttons; the E2E journey checks both under print media. It has no MCP tool, by a recorded parity exemption (a print stylesheet is web-only).

## Phase 10: Polish & Cross-Cutting

- [ ] T077 [P] Privacy test matrix: everyone's picks visible on the club link with first names only, account holders' entries unchangeable through it, first names on the published tables on the club link (FR-032) in `tests/Integration/PrivacyTests.cs`
- [ ] T078 [P] Accessibility checks (axe) on every page in `tests/E2E/AccessibilityTests.cs`
- [ ] T079 [P] Golden master: replay anonymised past sheet weeks; Borda's points match Vote Stats (SC-005) in `tests/Integration/GoldenMasterTests.cs`
- [X] T080 [P] Bicep for the web app on App Service B1, Storage (a `backups` container), Log Analytics, Application Insights and Key Vault in `infra/main.bicep` and `infra/vault.bicep`; the club's database is a SQLite file in the web app's home folder, so there is no SQL resource; email is SMTP, so there is no Communication Services; App Service B1 only, with no hosting switch
  - Reworded and ticked 2026-12-09 on Martin's decision, to what is built (1690688, 476e10a, 120586c). It read: "Bicep for SQL, Storage, Communication Services, App Insights, Key Vault and a hosting switch (research R9) in `infra/main.bicep`".
- [ ] T081 Vote-close spike test in `tests/Perf/VoteCloseSpike.cs`
  - Not built (2026-12-09): `tests/Perf` holds only the project file, and `-Target Perf` runs no test.
- [X] T083 Add `-Target Setup` to `Build.ps1`: check .NET SDK, WSL Containers, Azure CLI and `az login`, with fix instructions (FR-034)
  - Ticked 2026-12-09 from the code: `Invoke-Setup` in `Build.ps1` checks the .NET 10 SDK, WSL Containers (Docker off Windows), the Azure CLI and `az login`, each with its fix (e084929, 1690688).
- [X] T084 Make `-Target Deploy` run `Setup-Environment.ps1` and ask only for what a deployment is missing: its names are saved in `infra/environments/<name>.json` and its values and keys in Key Vault (or read from a git-ignored file in `private/`), so re-runs prompt for nothing beyond confirming the subscription and the deploy; no `.bicepparam` files (FR-034)
  - Reworded and ticked 2026-12-09 on Martin's decision, to what is built (1690688, 595a581, 9a5fcfc, cb16cf2). It read: "... prompt only for subscription, region, deployment name, environment and optional custom domain, saving answers to `infra/<name>.bicepparam` so re-runs prompt for nothing". One point differs from the decision as given: `infra/environments/<name>.json` is committed, not git-ignored (`ssbg.json`, `ssbg-sandbox.json` and `example.json` are in the repository); it holds public names only, and the private values are what stay out, in Key Vault and `private/`.
- [ ] T085 Generate and print a one-time setup token on first deploy in `src/App/Setup/SetupLink.cs` (FR-035)
  - Partial (2026-12-09): `Setup-Environment.ps1` makes the token when it is missing, keeps it in Key Vault (`Organiser--SetupToken`) and prints the link; `/setup/{token}` is in `src/Hosts/GameKnights.Api/Auth/FirstOrganiserLink.cs`. The link stops working once the club is set up (it shows the "already set up" notice). No `SetupLink.cs`; no test (T088).
- [ ] T086 Build the first-run setup flow: sign in, become first organiser, enter club details and BGG token, then expire the link, in `src/Membership/GameKnights.Membership/Application/` and `src/Hosts/GameKnights.Web/Pages/Setup/FirstRun.razor` (FR-035, FR-036)
  - Partial (2026-12-09): opening the link signs the person in, makes them the first organiser and sends them to the dashboard, and the link then does nothing more. Missing: entering the club's details and BGG token in the app (the club's name comes from configuration, `Club:Name`), and the first-run page.
- [ ] T087 Store the BGG token encrypted (Data Protection) and read it at runtime in `src/Library/Reference/Bgg/`; remove it from configuration and Key Vault (FR-036)
  - Not built (2026-12-09): the token is configuration, from Key Vault (`Bgg--Token`), and setup asks for it. This contradicts FR-036.
- [X] T088 E2E test: fresh deployment, setup link, first organiser, link refused on second use, in `tests/E2E/FirstRunTests.cs`
- [x] T091 Add EF Core migrations to Membership for SQLite, with a baseline for databases made before them, in `src/Club/Membership/Membership.Adapters/Migrations/` and `src/App/Persistence/Database.cs`; test in `tests/Integration/MembershipMigrationTests.cs`
- [x] T092 Club theme setting (neutral, ssbg), read by every page's layout and chosen by organisers on the dashboard, in `src/App/Screens/ClubLookScreen.cs` (FR-038)
- [x] T093 Theme roles and the two themes in `src/Web/wwwroot/app.css`; restyle the layout and every page to the design canvas (FR-038)
- [X] T184 The SSBG theme dark as in the design canvas, with the club's logo (FR-038): black page, white text, yellow and blue accents, headings at 800; roles `--head-weight`, `--logo`, `--logo-display`, `--mark-ink` and `--mark-size`; theme folders `src/Hosts/GameKnights.Web/wwwroot/themes/<theme>/` (`theme.json`; `logo.png` for SSBG); the logo in place of the initials in the header; Outfit and Inter served from `wwwroot/fonts/` (60c14b7, 8803bf1, 9e42d87). Recorded 2026-12-09 from the code; it had no task
- [X] T185 Public home page, notices, Page not found, the error page, "Sign in first" and one `/sign-in` (FR-001d, FR-038a, FR-038b): `Home.razor`, `Notice.razor`, `NotFound.razor`, `Error.razor` and `Routes.razor` in `src/Hosts/GameKnights.Web/`, `Notice.cs` and `/sign-in` in `src/Hosts/GameKnights.Api/Auth/`; refusals of `/join/{link}` and `/setup/{token}` redirect to `/notice/{code}`; unknown `/api` paths answer problem details 404 (47727a3, cd25a9b, 1bea865). Recorded 2026-12-09 from the code; it had no task. No test covers the notice, not found or error pages
- [X] T186 Auth0 sign-in page in the club's theme (docs/environment-setup.md): `Get-Auth0BrandingFinding` in `infra/Auth0.ps1` reads the theme from the live site and its `theme.json`, and sets the sign-in page's colours and, once the site serves it, logo; `Setup-Environment.ps1 -NonInteractive` leaves a key someone must give as missing instead of stopping (8803bf1, cb16cf2). Recorded 2026-12-09 from the code; it had no task
- [ ] T180 Status colours on dark themes (FR-038; decided 2026-12-09): the hues for OK, warnings and errors are the same in every theme, and a dark theme may use lighter tints. The SSBG theme already does (`app.css`, 60c14b7); remaining: correct the `app.css` comment "Fixed for every theme", and a contrast test that each theme's OK, warning and error colours meet AA on its own backgrounds (with T078 and T099)
- [ ] T094 Edit picks as its own screen with 1st/2nd/3rd buttons per game, OK and no marks (hidden on a night that starts as STV, T142), and a ranked list with button reordering (design canvas: Edit picks; FR-033, FR-016)
- [ ] T095 Search, filters (complexity, host, mechanisms, several of each) and sort on the game night page and the vote screen, with a "no games match" message (FR-018a)
- [ ] T096 Cache BGG mechanisms and description with each game; show them on hover, focus or tap, with the BGG link (FR-013)
- [ ] T097 A host's picks default to their own nominations, count as their ballot and show as defaults until changed (FR-016a)
- [ ] T098 Game night page people table: the viewer's row first, hosts marked, searchable (FR-018)
- [ ] T099 Organiser: choose the club theme in a settings screen that checks contrast (docs/design.md, Layout and club theme), replacing the dashboard control

## Phase 11: Selection modes and strategy seams (FR-039, FR-040, FR-041)

**Goal**: every extension point takes a strategy chosen by name from the night's settings snapshot; Democracy is one preset.
**Independent test**: two nights with different modes and table building strategies run side by side; an architecture test finds no strategy chosen outside a registry.

- [ ] T100 Strategy registry per owning module and `SelectionMode` with presets Democracy (table building: By hand and Borda offered, By hand the default, decided 2026-12-09 in place of the same day's Borda default; STV joins them in feature 002) and Sortition listed as unavailable (Sortition is feature 002 and is not built in this slice, confirmed 2026-12-09), compatibility check (a ballot type rules out only the table building strategies that need a different ballot), club default, per series and per night (data-model.md SelectionMode, ClubSettings.DefaultSelectionMode) in `src/Selection/GameKnights.Selection/` and `src/Selection/Modes/`
  - Partial (2026-12-09): `ISelectionMode` and an `OptionRegistry` per slot, resolved by name from `ClubSettings.SelectionMode`; Democracy built in `src/Selection/Modes/Democracy/`. Remaining: Sortition, the compatibility check, per-series and per-night choice.
- [ ] T101 Snapshot each module's settings on GameNightOpened (data-model.md GameNight.SelectionMode) and read only the snapshot afterwards, replacing live club-settings reads in `src/Selection/` and `src/Seating/`
  - Remaining: no per-night settings snapshot exists yet; options are read from the club's live settings (`ClubSettings.SelectionMode`, `ScoringMethod`, `SeatingApproach`, `Allocator`).
- [ ] T102 Phases contributed by stage strategies with timings from the snapshot, replacing the fixed HostCall/Voting pair, `PhaseKind` enum and static `PhaseTiming` (data-model.md Phase.Kind; no close time stays in code or as a default, T148) in `src/Selection/GameKnights.Selection/Application/`
  - Remaining: options describe their phases (Volunteer: Host call; RankedChoice: Voting), but Selection still creates the fixed pair. The static `PhaseTiming` is gone (a408d79): `SetUpPhases` takes each phase's times from GameNightOpened, and no close time is in code or a default; the `PhaseKind` enum and the fixed pair remain.
- [ ] T103 `HostSelectionStrategy`: Volunteer built; Raffle listed as unavailable, in `src/Selection/HostSelection/`
  - Partial (2026-12-09): `IHostSelectionPolicy` with Volunteer in `src/Selection/HostSelection/Volunteer/`. Remaining: Raffle listed as unavailable.
- [ ] T104 `GameOfferingStrategy`: Host picks built; Curated listed as unavailable, in `src/Selection/GameOffering/`
  - Partial (2026-12-09): `IGameOfferingPolicy` with Host picks in `src/Selection/GameOffering/HostPicks/` (nominate area in its .Razor). Remaining: Curated listed as unavailable.
- [ ] T105 `ParticipantChoiceStrategy`: Ranked choice and None; voting only collects ballots, in `src/Selection/ParticipantChoice/`
  - Partial (2026-12-09): `IParticipantChoicePolicy` with Ranked choice in `src/Selection/ParticipantChoice/RankedChoice/` (edit picks in its .Razor). Remaining: None.
- [ ] T106 Void (2026-12-09): nothing is scored at voting time, so there is no extension point to choose a scoring method from. The ternary it was to replace in `src/Selection/GameKnights.Selection/Application/SelectionApplication.cs` is removed by T135
- [ ] T107 Merged into T108 (2026-12-09): stage 4 is Table building, one extension point
- [ ] T108 Seating snapshot (docs/design.md, Seating snapshot) and `TableBuildingStrategy` resolved by name from the night's snapshot, which names the strategies offered and their default: By hand and Borda built (T131 to T134), STV and Players claim seats listed as unavailable; the organiser runs any the ballots allow, compares the proposals and adopts one (FR-019, FR-019a, FR-041) in `src/Seating/TableBuilding/`
  - Partial (2026-12-09): today's seating is `ISeatingApproach` AllocatorWithReview with `IAllocator` Manual (`src/Seating/Approaches/`, `src/Seating/Allocators/`), and vote scoring Borda and Stv are options in `src/Selection/VoteScoring/`. Remaining: the snapshot, offering several strategies and comparing proposals.
  - Since 43eab9c (2026-12-09): `ITableBuildingStrategy` is a slot in `SeatingSlots.cs`, resolved by name through its registry, with ByHand (default), Borda and Stv built in `src/Seating/TableBuilding/` and all three offered on Build tables; STV is offered in slice 1 (Martin, 2026-12-09, see T143), so it is not listed as unavailable, and where this task and T100 say otherwise they record the earlier decision. The approach and allocator above are still used for seating by hand and publishing. Still remaining: the seating snapshot (the strategies offered are every built one, not the night's), Players claim seats listed as unavailable, and comparing proposals (T134).
- [ ] T109 `TableAnalysis` with Demand vs seats and Forecast tables, shown per proposal to compare the drafts of different strategies, in `src/Seating/Analyses/`
  - Partial (2026-12-09): `ITableAnalysis` slot in Seating.Contracts; Demand vs seats and Forecast tables not built.
- [ ] T110 `HostSuggestionSource` and `RankingStrategy` seams with their registries; strategies listed as unavailable until the library and Tastes features build them
- [ ] T111 Architecture test: every extension point's strategy is resolved through its registry from the night's snapshot, in `tests/Architecture/StrategyTests.cs`
  - Partial (2026-12-09): `tests/Architecture/OptionTests.cs` checks no capability code names an option and options are taken only through registries. Remaining: from the night's snapshot (T101).
- [ ] T112 Design boards for club defaults, series editor, one-off night, selection-mode picker and the Build tables screen (T139), approved before T073 and T140
  - Partial (2026-12-09): the code names design boards 11 to 15 (club defaults, series, one-off night, night control; 94597c4) and board 16 (Build tables; 43eab9c) as what it was built from. The design canvas is not in this repository, so the boards and their approval can't be checked here; board 11's selection mode section is not built (T073).

## Phase 12: Into the GameKnights shape (docs/design.md, Project layout; constitution, Architecture Rules)

**Goal**: the code follows the approved layout before any more features are built, so every strategy lands in its own project.
**Independent test**: every existing test passes unchanged in behaviour after each step; the architecture tests enforce the new rules; the deployed app still signs in, opens the organiser page and serves the club link.

Step A, move with no change in behaviour (done in one go, with GameKnights-Design paused):

- [X] T113 Rename the solution, projects, namespaces and assemblies to `GameKnights.*`; `src/App` becomes `GameKnights.Host`, `src/Web` becomes `GameKnights.Web`; keep the Data Protection purpose strings of open-link tokens unchanged
- [X] T114 Fold each module's Domain, Application, Contracts and Adapters projects into one project `GameKnights.<Capability>` with Domain/, Application/, Contracts/ and Data/ folders, for People, Membership, Library (Games), GameNights, Selection, Seating, Notifications and the SharedKernel
- [X] T115 Move `src/Infrastructure/*` into option projects: `GameKnights.Games.Reference.Bgg`, `GameKnights.GameNights.Links.DataProtection`, `GameKnights.People.SignIn.Auth0` and `GameKnights.People.SignIn.Development`, `GameKnights.Notifications.Channels.Email`, `GameKnights.Selection.LiveVotes.SignalR`; delete the empty Entra project
- [X] T116 Rewrite the architecture tests for the new layout: layers kept apart by namespace inside a capability; capabilities reference only other capabilities' Contracts; options reference only their capability's Slots and the SharedKernel; only the Host references options, in `tests/Architecture/`
- [X] T117 Reset EF migrations to one initial migration per DbContext under the new names (nothing is live), update `infra/`, the AppHost, CI and docs/environment-setup.md, then deploy and sign in

Step A2, folders and the API seam (docs/design.md, Project layout; constitution, Architecture Rules):

- [X] T125 Move into folders: `src/<Capability>/` with `GameKnights.<Capability>` and `.Contracts` split out (Contracts types and slot interfaces); options under `src/<Capability>/<Slot>/<Name>/`; hosts under `src/Hosts/`; one live-updates port in the SharedKernel with one SignalR adapter
- [X] T126 `GameKnights.Api` maps every capability's operations and owns sign-in, the open-link resolver, privacy and audit, and publishes the API description; `GameKnights.Api.Client` generated from it; `GameKnights.Workers` for the minute worker, daily job and outbox; Host runs Api, Web, Mcp and Workers together
- [X] T127 Screens call only `GameKnights.Api.Client`: move every Web page and component off capability code, split each capability's shared screens into `.Razor`
- [X] T128 Architecture tests: no front-end project references server code; options reference only their capability's `.Contracts` and the SharedKernel; only hosts reference options
  - Finished the layout: each capability's shared screens in `GameKnights.<Capability>.Razor` (GameNights, Selection, Library, Seating, Membership, Notifications) and the host call in `src/Selection/HostSelection/Volunteer/GameKnights.Selection.HostSelection.Volunteer.Razor`, served by GameKnights.Web through `ScreenAssemblies`; single-capability endpoints in `src/<Capability>/GameKnights.<Capability>/Api/` (`MapLibraryApi`, `MapMembershipApi`, `MapNotificationsApi`), cross-capability screens left in GameKnights.Api; responses in each capability's Contracts and `ApiResult` in the SharedKernel; sign-in options in `src/People/SignIn/Auth0/` and `src/People/SignIn/Development/` using `IClubPrincipals`; hand-written READMEs for `src/`, `src/Hosts/` and every capability, slot and option folder (generated from T123)
- [ ] T129 Deploy and try: sign in, organiser page, the club link, through the API

Step B, strategies and parity:

- [ ] T118 Strategy description (name, How it works sentence, phases, needs and provides, scope), settings record base, journey list and messages contract in each capability's `.Contracts`
- [ ] T119 Strategy registry wired by name in the hosts, and `StrategyArea` in GameKnights.Web rendering each area's strategies with DynamicComponent from the area contract (night, viewer, acted-for, channel, the viewer's facts for the night, table or game)
- [X] T120 `GameKnights.Mcp` host over `GameKnights.Api.Client`, loading every `.Mcp` project's tools, resources and prompts; first tools for the attendee journey (account holders only, signed in with their account) and the organiser dashboard
  - Done (2026-12-09; 087565e, 4401d93, 19cee80): `src/Hosts/GameKnights.Mcp` serves `/mcp` over Streamable HTTP and loads tools, resources and prompts from every assembly in `McpAssemblies.All` (People, GameNights, Selection, Seating, Membership, Notifications; no prompt is written yet), signed in with an Auth0 access token or a development token; attendee tools in `NightTools`, `GameChoiceTools`, `TableTools`, `MeTools` and `get_organiser_dashboard`; `tests/E2E/McpJourneyTests.cs`. Since then: Build tables tools (43eab9c), scheduling and club defaults tools (94597c4); the list is contracts/mcp-tools.md.
- [X] T155 "Use with your AI assistant" screen in the member menu: MCP setup steps (server address, how to connect, what it can do); shown locked and marked "Login required" with "Create an account" for people without an account (design.md, MCP setup on the screens)
  - Done (2026-12-09; 087565e): `/me/ai-assistant` (`src/Hosts/GameKnights.Web/Pages/Me/AiAssistant.razor`), reached from the member's tiles on the home page (`Home.razor`), where it shows locked with "Login required" for someone without an account; the page then offers "Create an account".
- [ ] T121 Architecture and parity tests: no shared screen names a strategy; a strategy not chosen for a night shows nothing in either front end; every journey moment is served by `.Razor` and `.Mcp` or marked with a reason, in `tests/GameKnights.Architecture.Tests/` and `tests/GameKnights.Parity.Tests/`. Done: the parity test and journey list (`tests/Architecture/ParityTests.cs`); remaining: the two strategy checks
- [ ] T122 Capability test kits every strategy must pass (settings defaults and snapshot round-trip; seating: seats never exceed a game's maximum)
- [ ] T123 `tools/New-Extension.ps1` creating a strategy folder with its projects, test project and README; `./Build.ps1 -Target Docs` generating README parts with a test that fails when one is missing or stale; `docs/extensions.md` for contributors
Step E, messages from strategies:

- [ ] T124 Move Notifications' fixed message list into the strategies that own each message (`Messages/`), with Notifications sending through each member's channels; the organiser's WhatsApp text and member message settings list the messages of the night's strategies

With Phase 12 done, Phase 11's tasks build in the new layout: T100 to T105 as strategies under `GameKnights.Selection.*`, T108, T109 and Phase 13 under `GameKnights.Seating.*`, and their paths above are read in that layout.
- [ ] T082 Run every quickstart.md scenario and record results in `specs/001-first-slice/quickstart.md`

## Phase 13: Table building (decisions of 2026-12-09; spec FR-016b, FR-019 to FR-022, FR-041)

**Goal**: voting only collects ballots; Seating decides the games that run and the seats together, by a table building strategy; By hand and Borda in this slice.
**Independent test**: with seeded ballots and no games chosen, build tables By hand and with Borda, compare the two, adopt one, adjust it and publish; reloading the Build tables screen keeps every table.

These tasks rework tasks that are ticked above (T037 to T043, T046, T048, T050). Those stay ticked, as a record of what was built.

- [ ] T130 [US2] Fix the reload bug first: `ArrangeSeating.LoadAsync` re-reads Selection's games that run on every load and calls `SetGames` when they differ, so once Selection stops choosing games each load would empty the draft. Seating keeps its own table list: remove that read and the `LayOutTablesForChosenGames` handler, with a unit test that a reload keeps hand-picked tables, in `src/Seating/GameKnights.Seating/Application/SeatingApplication.cs`
  - Partial (2026-12-09): `LoadAsync` no longer reads Selection's games that run and the `LayOutTablesForChosenGames` handler is gone; Seating keeps its own tables (set by the Runs tickboxes or a strategy). Not done: the unit test that a reload keeps hand-picked tables.
- [ ] T131 [US2] `TableBuildingStrategy` contract in `GameKnights.Seating.Contracts` (ballots, host offers with their seat limits, and tables in; a proposal of tables, unseated and the strategy's own view out), and the table rules every draft keeps (named "the rules every strategy keeps" until 2026-12-09; the rules about people are now placement rules, T157) (rework of T040, T043): move `GamesThatRunRule` and `tests/Unit/Selection/GamesThatRunTests.cs` to Seating, keyed by host offer, without the STV "elected" branch
  - Partial (2026-12-09): `ITableBuildingStrategy` (offers, ballots, participants, draft, table limit, points, games to run, seed in; tables and warnings out) in `SeatingSlots.cs`, with options in `src/Seating/TableBuilding/`. Not done: moving `GamesThatRunRule` and its tests out of Selection; each strategy keeps one game per host and minimum players itself.
- [ ] T132 [US2] Borda as a table building strategy (rework of T037, T042): move `BordaScoring.Points` and `tests/Unit/Selection/BordaTests.cs` to `src/Seating/TableBuilding/Borda/`; add the seating step (hosts, then rounds by first, second and third choice, then OK) with unit tests; 4th and lower ranks stay 0; participants with no ballot stay on the unseated list in this slice (Borda places them last by their ranking algorithm once the ranking algorithms are built); Borda holds no rule about people of its own: it asks the placement rules for each seat (T159)
  - Partial (2026-12-09): Borda built in `src/Seating/TableBuilding/Borda/` (games by points, one per host, minimum players, the organiser's number and the table limit; rounds by 1st, 2nd, 3rd, then OK), with `tests/Unit/Seating/TableBuildingTests.cs`. Not done: moving `BordaScoring` and `BordaTests` out of Selection; placement rules (none exist in code yet).
- [ ] T133 [US2] By hand as a table building strategy: add a table for an offered game and its host, drop a table, swap a table's game, on `SeatingPlan`, with unit tests beside `tests/Unit/Seating/SeatingPlanTests.cs` (extends T041, T044, T045)
  - Partial (2026-12-09): By hand built in `src/Seating/TableBuilding/ByHand/`; the organiser ticks the games that run (`PUT seating/games-that-run`), one table each. Not done: swap a table's game.
- [ ] T134 [US2] "Build tables" and "Adopt a draft" use cases in Seating: run a named strategy on the night's ballots and offers for a proposal, keep several proposals to compare, adopt one as the draft, and publish the auditable TablesBuilt event (strategy, seed, actor); ballots and offers are read through `ISelectionQueries`
  - Partial (2026-12-09): `BuildAsync` runs a named strategy and takes its draft at once, auditing TablesBuilt with the strategy, number of games and seed. Not done: keeping several proposals to compare and adopting one.
- [ ] T135 [US2] Remove scoring and the games that run from Selection (rework of T042, T043): `Scorer`, `ChooseGamesThatRun`, `ChosenGame`, `IChooseGamesThatRun`, the `GamesChosen` event, `RunningGameDto`, `ScoreSheetDto`, `GetScoreSheetAsync`, `GetGamesThatRunAsync` and `Domain/VoteScoring/`; a migration that drops the `ChosenGames` table after checking the deployed database holds nothing that must be kept; fix the fake in `tests/Unit/Selection/PublishRankedCountsTests.cs`
  - Not started (2026-12-09, at 94597c4): the API's scores read and games-that-run write are gone (T138) and Build tables does not use them, but `Scorer`, `IChooseGamesThatRun`, `GetScoreSheetAsync`, `Domain/VoteScoring/GamesThatRun.cs` and their tests (`BordaTests`, `GamesThatRunTests`, `tests/Property/ScoringProperties.cs`) are still in Selection.
- [ ] T136 [US2] Move the table building settings out of Membership: the Borda weights in `ClubSettings` become Seating's settings (points per rank, OK points), and `ScoringMethod` becomes the default table building strategy in the selection mode that Selection stores (strategies offered and their default), carried over by migration so no stored value is lost; update `tests/Integration/MembershipMigrationTests.cs`
- [ ] T137 [US2] Property tests (rework of T039): Borda builds the same tables whatever order ballots or games arrive in; no strategy seats anyone twice or exceeds a table's maximum, in `tests/Property/`
- [ ] T138 [US2] API (rework of T046): remove the scores read and `POST /games-that-run`; add build tables, proposals and adopt, add and drop a table, and Voters by game, per contracts/http-api.md, in `SeatingScreen.cs`, `SeatingEndpoints.cs` and `GameKnights.Api.Client`
  - Partial (2026-12-09): removed `GET scores` and `POST games-that-run`; added `GET seating/voters`, `PUT seating/games-that-run` and `POST seating/build` with their Api.Client operations, and MCP tools in `GameKnights.Seating.Mcp`. Not done: proposals and adopt, add or drop a table.
- [X] T139 Design board for the Build tables screen (strategies offered, Voters by game, the strategy's own view, add or drop a game, comparing proposals), approved before T140
  - Evidence (2026-12-09; 43eab9c): the Build tables screen was built "per design board 16" (`BuildTables.razor`, T140). The design canvas is not in this repository, so the board's content and its approval can't be checked here; of what this task lists, the screen has the strategies offered, Voters by game and the Runs tickboxes (add or drop a game), and not the strategy's own view or comparing proposals (T134, T140).
- [ ] T140 [US2] Build tables screen (rework of T048): replace the scores table and the "Decide the games that run" button with the strategies offered and Build tables, each game's points and Voters by game with seat-from-here under every strategy and before any is run (T146), and add or drop a table; keep the unseated list, drag and "Move to table…", preview and Publish, in `src/Hosts/GameKnights.Web/Pages/Organiser/Seating.razor`
  - Partial (2026-12-09): Build tables at `/organiser/build-tables` per board 16 (`/organiser/seating` redirects): strategy picker, games to run, Points and voters by game with Runs tickboxes, Not seated yet with picks or "Didn't vote", tables with each seat's place, drag and Move to table, Save draft, Publish and preview. Not done: placement-rule warnings (a placeholder hook; no rules in code), teach answers, newcomer marks, comparing drafts.
- [ ] T141 [US2] E2E journey (rework of T050): build tables By hand and with Borda, open a game in Voters by game, adopt, publish, re-publish notifies only changed, in `tests/E2E/SeatingJourneyTests.cs`
  - Partial (2026-12-09): `tests/E2E/SeatingJourneyTests.cs` opens Build tables, checks points and voters, ticks games, seats by buttons, saves, publishes, re-publishes telling only Gus, and reads the tables on the club link. Not done: Borda in the journey, adopt.
- [ ] T142 [US1] The vote screen and `RankOfferedGames` read the night's ballot settings from the snapshot, and hide the OK and no marks on a night that starts as STV (FR-016b); needs T101
- [ ] T143 STV as a table building strategy (feature 002; rework of T038, T042): quota is the seat limit; whole-person surplus (host stays, ranked-higher stay, no-other-choice stay, then a seeded, logged draw); the weakest is dropped only when no game reaches its limit; stop when the games left are no more than the number of games to run (T145), each with its minimum; voters with no game left, and participants who didn't vote, go to the unseated list; each host's offer is its own table; OK marks ignored; a warning when the night's maximum ranks is 3 or fewer; its rounds view; placement rules (FR-019b, FR-045): a person a hard rule blocks cannot stay at that game and transfers to their next choice, and soft rules break ties for who stays at a full game, in the organiser's rule order, before the seeded draw; a seeded random source declared by Seating; rewrite `tests/Unit/Selection/StvTests.cs` and the STV property (same ballots and seed, same tables). Listed as unavailable until then
  - Partial (2026-12-09): STV built as a table building strategy in `src/Seating/TableBuilding/Stv/` (quota the seat limit, whole-person surplus, host stays, ranked higher and no-other-choice stay, logged seeded draw, weakest dropped, stops at the number of games and minimums, OK ignored, warning at 3 ranks or fewer) and offered in slice 1 (Martin, 2026-12-09), with `tests/Unit/Seating/StvTableBuildingTests.cs`. Not done: placement rules, its rounds view, rewriting `tests/Unit/Selection/StvTests.cs` (the old Selection STV stays, unused by table building).
- [ ] T144 [US1] Capacity is optional (decided 2026-12-09; rework of T019, T030; FR-011): `GameNight.Capacity` and `GameNightSeries.Capacity` become optional with no limit as the default, replacing the default of tables × average table size; Register never refuses when no limit is set and refuses only at a limit the club has set; a migration that keeps every stored capacity; the club, series and night settings screens offer the limit (T073); unit tests beside the registration tests
  - Partial (2026-12-09; a408d79, 94597c4): `GameNight.Capacity`, `GameNightSeries.Capacity` and the club's are optional with no limit as the default; `Register` refuses (`night-full`) only at a limit the club set, and never an organiser; migrations `SeriesAndOptionalCapacity` and `ClubCapacityAndPhaseSchedule` keep stored capacities; the Club settings, Series and One-off night screens offer the attendee limit; tests `WeeklyCycleTests.With_no_limit_nobody_is_ever_refused` and `A_limit_the_club_set_refuses_with_a_clear_message_but_not_an_organiser`. Not done: changing the limit of a night that is already open (`GameNight.Edit` has no operation or screen).
- [ ] T145 [US2] The organiser decides how many games run (decided 2026-12-09; FR-021, FR-022): `SeatingPlan.GamesToRun`, set or changed on the Build tables screen (T140) and through `PUT seating/games-to-run` (T138); Borda proposes a number in its proposal when none is set (T132); the fixed limit of no more games than the night's tables becomes an optional table limit (corrected 2026-12-09): `GameNight.Tables` and `GameNightSeries.Tables` are optional with no limit as the default (a migration keeps stored values), and where one is set it caps the number of games in the table rules every draft keeps (T131), in By hand (T133) and in `GamesToRun`, never the players at a table; no strategy requires full tables; unit tests, and the E2E journey (T141) changes the number and builds again
  - Partial (2026-12-09): the organiser's number of games goes with Build (`gamesToRun`) and caps Borda and STV with the table limit; By hand refuses ticks past the table limit. Not done: `SeatingPlan.GamesToRun` stored, `PUT seating/games-to-run`, optional `GameNight.Tables`.
- [ ] T146 [US2] Points on the shared Build tables screen (decided 2026-12-09; FR-016b, FR-016c, FR-022): Seating answers each offered game's points from the night's ballots and its points settings (the same points Borda uses, T132; SSBG's confirmed 3, 2, 1 and 0.5, a club setting, T136; the club's values are defaults, and the organiser can customise them for a night through `PUT seating/points`, the night's values being snapshotted, FR-021a); the Build tables screen and `GET seating/voters` show them with Voters by game, OK-markers included, under every strategy and By hand (T138, T140); a host sees the points for their own games on the host call page and no one else's, with a privacy test (T077); Borda brings no points table of its own; no free-text comment anywhere
  - Partial (2026-12-09): each offered game's points (the club's Borda weights) and voters by place show on Build tables and through `GET seating/voters` under every strategy. Not done: per-night points (`PUT seating/points`), the host's own points on the host call page.
- [ ] T147 Other owners beside an oversubscribed game (decided 2026-12-09; FR-022a): with the library feature, the Build tables screen lists the other members who own a game that has more voters than it can seat, read from Library by query. Nothing is listed until the library is built

## Phase 14: Organiser's last answers (decisions of 2026-12-09; spec FR-001b, FR-009, FR-012, FR-012a, FR-022b, FR-027a, FR-033a)

**Goal**: phases close when the organiser decides; hosts need no account; tutorials, the newcomer flag and help are in this slice.
**Independent test**: on a fresh night nothing closes until the organiser closes it; a name-only member nominates through the club link and adds a tutorial link; a member marked new is flagged on the Build tables screen; every screen opens its help; an organiser changes a signed-in member's message settings and the audit trail shows it.

- [ ] T148 [US6] Phases and registration close when the organiser decides, or on a schedule (FR-009, FR-010): `Phase.Closes` (Manual, default | Scheduled) with an optional `ClosesAt`, and `RegistrationCloses` on series and night, chosen per series and night and snapshotted (T101); remove the static `PhaseTiming` defaults (host call closes 5 days before, voting 4) and `ClosingSoonWindow` as fixed values in `src/Selection/GameKnights.Selection/`; a phase that follows another opens when that one closes; "closes soon" only for a scheduled close; registration close and reopen in GameNights; settings on the series and night screens (T073); a migration that keeps stored deadlines as scheduled closes; unit tests with T069
  - Partial (2026-12-09; a408d79, 94597c4): a phase closes by hand unless it has a close time (`Phase.ClosesAt` empty or set, in place of a `Closes` value), and registration the same (`GameNight.RegistrationClosesAt`); the schedule (`PhaseSchedule`: a weekday and time per phase, counted back from the night) is the club's, overridden per series, and a night's phases are changed on Night control (close, open now, extend, reopen); `PhaseTiming` is removed; the next phase opens when the one before closes; "closes soon" only for a scheduled close; registration close, reopen and extend in GameNights; migration `PhasesCloseByHand` keeps stored deadlines as scheduled closes; tests in `tests/Unit/Selection/PhaseTests.cs` and `tests/Unit/GameNights/WeeklyCycleTests.cs`. Not done: `ClosingSoonWindow` is still a fixed value in code (3 hours, `AdvanceDuePhases` in `SelectionApplication.cs`); nothing is snapshotted (T101), though a night's times are worked out once, when it opens; a one-off night has no schedule of its own, only the club's or none (`fitPhases`).
- [ ] T149 [US3] Hosts need no account (rework of T055, T056, T057; FR-001, FR-012): Offer to host, Nominate and Withdraw accept a name-only person through the club link and an organiser by proxy, with actor and channel on GamesOffered and NominationWithdrawn; club link nomination and game search operations per contracts/http-api.md; the host call on the club link's page; account holders' nominations refused through the club link; unit tests beside `tests/Unit/Selection/NominationTests.cs` and the club link E2E journey
  - Partial (2026-12-09; 833fdd3, 728759d): a name-only host nominates, withdraws, marks preferred and sets players and expansions through the club link (`OpenLinkEndpoints.cs`, `LinkHostCall.razor`), with BGG search there, E2E-tested. Missing: an organiser nominating for another member (no operation), and actor and channel on GamesOffered and NominationWithdrawn.
- [ ] T150 "Login required" (FR-001b): a shared component in `GameKnights.Web` that shows a feature needing an account as locked and marked "Login required" instead of hiding it; the API returns such features to club link callers as locked; an architecture or E2E check that no weekly-cycle action (register, host, nominate, vote) is locked
  - Partial (2026-12-09): the club link's page shows three locked tiles marked "Login required" (`GameNightPage.razor`), asserted in `tests/E2E/AttendeeWithoutAccountJourneyTests.cs`. Missing: the shared component, the API returning locked features, other screens, and the check that no weekly-cycle action is locked.
- [ ] T151 [US3] Tutorial link per game (FR-012a): `Nomination.TutorialLink`, set by the host (signed in or through the club link) or an organiser for them; shown with the game on the game night page, on its table and on the published tables on the club link; in the tables export (T075)
- [ ] T152 [US2] Newcomer flag (FR-022b; reworded 2026-12-09): `Membership.IsNew`, automatic for the first N game nights of the person record (`ClubSettings.NewcomerNights`, default 3; counted from the nights registered for until check-in is built) and marked or unmarked by an organiser over the automatic flag (`PUT /members/{personId}/new`, NewcomerMarkChanged audited); flagged on the unseated list, in Voters by game and at tables on the Build tables screen (T140); the club link's name picker offers existing names before a new one, so a returning name-only member on a new device is not flagged by mistake; unit tests, one for the false positive and its fixes (unmark, merge). Moved out on 2026-12-09: the weight limit, the warning at a heavier game and Borda's rule are the placement rule Newcomers off heavy games (T162)
- [ ] T153 Help on every screen (FR-033a): a help area in the shared layout and a help text per page, in plain language for people with no technical skills, needing no account; each strategy supplies the help for its own pages (T118); a test that fails when a page has no help
- [X] T156 Make someone an organiser or step them down (FR-042): `POST /api/members/{personId}/make-organiser` and `/step-down` over `IChangeRole` (name-only refused, never no organiser, at least two once there are two; RoleChanged audited with from and to), `IClubApi` methods, buttons on the organiser's Members screen, the cookie's role refreshed from the club on each request; unit tests in `tests/Unit/Membership/RoleChangeTests.cs`, E2E in `tests/E2E/OrganiserRoleJourneyTests.cs`. Remaining: the email to the person ("You're now an organiser of …") waits for Notifications to send messages not tied to a game night; the MCP tool waits for T120
  - The MCP tools no longer wait (2026-12-09; 087565e): `make_organiser` and `step_down_organiser` in `GameKnights.Membership.Mcp`. The email remains.
- [X] T174 One club link (FR-001, FR-001c, FR-004, FR-006; decided 2026-12-09, replacing "a link for each game night"): the club has one link that stays the same until an organiser resets it and grants everything that needs no sign-in. Membership owns it (`ClubSettings.ClubLinkVersion`, `IClubLink`, `IClubLinks` signed by the Data Protection option; ClubLinkReset audited), with migrations (Membership adds the version, default 1, whose token is the invite link already shared; GameNights drops `OpenLinkVersion` and `OpenLinkClosed`); the invite link is the club link (`/join/{link}` stays as "Sign in instead"); no close, reset only; resetting stops the old link and its `club_link` cookies; `GET /api/club-link` and `POST /api/club-link/reset` replace the per-night replace and close endpoints, with `IClubApi` methods and one "Club link" with Copy and "Reset link" (confirmed) on the Members screen; the night page on the club link shows the published tables, replacing `/t/{tables}` and `ITableLinks`; emails and the WhatsApp reminder carry the club link opened on the night (`/n/{link}/nights/{id}`, or `?night=`); unit tests in `tests/Unit/Membership/ClubLinkTests.cs`, E2E in `tests/E2E/ClubLinkJourneyTests.cs`, `AttendeeWithoutAccountJourneyTests.cs` and `SeatingJourneyTests.cs`
- [X] T154 Organisers change any member's settings for them (FR-027a): organiser operations for a member's display name and message choices, signed-in members included, publishing MemberSettingsChanged with the organiser as actor for the audit trail; on the organiser's members screen; unit tests

## Phase 15: Placement rules and teaching (decisions of 2026-12-09; spec FR-012b, FR-014, FR-016d, FR-016e, FR-043 to FR-046a)

**Goal**: rules about where a person may or should sit are one extension point in Seating, chosen by the organiser and applied on top of every table building strategy; each nomination says how its game is learned.
**Independent test**: an organiser turns on Keep-apart pairs and adds a pair; Borda never seats the pair together and lists what it could not satisfy; By hand shows a warning the organiser overrides, and the audit trail has it; a rule turned off for one night has no effect; a nomination shows "Watch a video" until its host changes it, on every screen that shows the game, and nothing is blocked.

- [ ] T157 [US2] `PlacementRule` contract in `GameKnights.Seating.Contracts` (FR-044): a rule's name, kind (hard or soft), description and help, typed settings, and one check (person, table and the seating snapshot in; allow, block or prefer with a plain-language reason out, and a neutral reason for people who may not see the rule's data); a registry resolving rules by name, with unbuilt rules listed as unavailable; the seating snapshot carries the night's rules in order with their settings and data, each game's teaching choice and the newcomer marks; unit tests with a fake rule. Needs T131
- [ ] T158 [US2] The organiser chooses the rules (FR-043): the standing list (on or off, and order) and each rule's settings in Seating's own data, a per-night list snapshotted when the night opens (T101) that the organiser can override, PlacementRulesChanged audited; `GET · PUT /seating/placement-rules`, `PUT /seating/placement-rules/{name}/settings` and `GET · PUT /game-nights/{id}/seating/placement-rules` per contracts/http-api.md, with `GameKnights.Api.Client`; a migration; unit tests that a rule that is off has no effect
- [ ] T159 [US2] Strategies use the rules (FR-045): By hand returns each seat's rule results (a hard rule's block as a warning, a soft rule's prefer as a hint) on the draft and through `GET seating/check` (T133); Borda skips a seat a hard rule blocks, the person trying their next choice, and orders a contested seat by the soft rules in the organiser's order (T132); a host is never moved from their own game; every proposal lists what the strategy could not satisfy, with the rule and its reason (T134); unit tests, and property tests that no strategy seats anyone where a hard rule that is on blocks them and that the same snapshot and seed give the same tables (T137)
- [ ] T160 [US2] The organiser overrides any rule on any seat (FR-045a): seating against a hard rule is never refused, in a draft or after publishing; the seat keeps its warning (`OverriddenRules`), SeatChanged carries the rule's name for the audit trail, and Publish warns without blocking (FR-025); unit tests
- [ ] T161 [P] [US2] Placement rule Keep-apart pairs (hard; FR-046) in `src/Seating/PlacementRules/KeepApart/`, made with `New-Extension.ps1` (T123): its own table of pairs and migration, PersonDeleted and PeopleMerged handled, admin operations under `/seating/placement-rules/KeepApart/pairs`, its organiser admin page (list, add, remove) and help in its `.Razor`; a privacy test that only organisers read the pairs and no reason shown to anyone else names one (T077); unit tests
- [ ] T162 [P] [US2] Placement rule Newcomers off heavy games (hard; FR-046) in `src/Seating/PlacementRules/NewcomersOffHeavyGames/`: setting `WeightLimit` (default 3.0; it replaces the `ClubSettings.NewcomerWeightLimit` that T152 planned and never built, so nothing is migrated); blocks a newcomer from a game above the limit unless they ranked it; its admin page and help; unit tests. Needs T152
- [ ] T163 [P] [US2] Placement rule Newcomers at teaching tables (soft; FR-046) in `src/Seating/PlacementRules/NewcomersAtTeachingTables/`: prefers a newcomer at a table whose nomination is "Willing to teach"; no settings of its own; its admin page (on or off, order) and help; unit tests. Needs T152 and T166
- [ ] T164 [US2] Build tables screen and the organiser's admin section (FR-022, FR-043): a Placement rules admin page listing every rule with its kind and help, on or off, and reordering by drag and by buttons, linking to each rule's own page; the night's override on the Build tables screen; each seat's warnings and hints with their reasons, and the list of what a strategy could not satisfy (T140); a design board approved first (T139); the E2E journey (T141) adds a keep-apart pair, builds with Borda, overrides By hand and checks the audit trail
- [ ] T165 Fairness placement rule (soft; feature 002): people who missed their top choices in recent weeks get priority for a contested seat; setting `WeeksToLookBack` (default 4); its own record of who missed their top choices, written when tables are finalised; its admin page. Listed as unavailable until then. Later: Sit-with and Mixing
- [ ] T166 [US3] Teaching choice on a nomination (FR-012b): `Nomination.Teaching` ("Watch a video" the default, "Willing to teach", "Must watch a video") with a migration that gives every stored nomination the default; set by the host signed in or through the club link, or by an organiser for them, per contracts/http-api.md; carried on GamesOffered and in the seating snapshot; shown with the game on the vote screen, the game night page, the Build tables screen and the published tables on the club link, and in the tables export (T075); nothing is refused or blocked because of it; unit tests beside `tests/Unit/Selection/NominationTests.cs`. Builds with T151
- [ ] T167 [US3] Playing-time fit becomes a gentle hint (FR-014; rework of T052): the teach allowance is added only when the nomination is "Willing to teach"; the wording on the host call and the game night page becomes a hint and nothing is blocked; update `tests/Unit/Games/PlayingTimeFitTests.cs`. Needs T166
  - Partial (2026-12-09): `PlayingTimeFit.Fits` adds the teach allowance only when the host is willing to teach; with no teaching choice yet (T166) it is never added, and the game card shows a quiet note, not a warning; tests updated. Not done: the teaching choice and the hint's wording with teach counts.
- [ ] T169 [US1] Teach answer on the ballot (decided 2026-12-09; FR-016d): `Ballot.Teach`, per listed game "Needs a teach" or "Knows the game", unanswered by default and never needed to save, with a migration; set by the voter signed in or through the club link (or by whoever enters their ballot for them), never by the system; an entry goes when its game leaves the ballot; `teach` on the ballot operations per contracts/http-api.md; the choice beside each listed game on Edit picks (T094) and the club link's vote screen, by buttons, on STV nights too (T142); unit tests beside `tests/Unit/Selection/BallotTests.cs`, one that a ballot with no answers saves and one that points do not change
- [ ] T170 [US2] Teach answers shown (FR-016d, FR-022): each voter's answer and the game's count of "Needs a teach" on Voters by game and the Build tables screen (`GET seating/voters`, T138, T140), carried in the seating snapshot (T157); a host sees the count for their own games on the host call page and the game night page, with no names; not shown beside people's picks or with the published tables on the club link, with a privacy test (T077); the gentle time hint says how many likely players need a teach (T167)
- [ ] T171 [P] [US2] Placement rule Players who need a teach at teaching tables (soft; FR-046a; in this slice) in `src/Seating/PlacementRules/NeedsATeachAtTeachingTables/`: prefers a person who said "Needs a teach" for a game at a table of that game whose nomination is "Willing to teach"; no settings or data of its own; its admin page (on or off, order) and help; Newcomers at teaching tables (T163) does not prefer a table for a newcomer who said "Knows the game", and the two rules count once on the same seat; unit tests. Needs T166 and T169
- [ ] T172 Play data offer beside the teach answer (FR-016e; later releases, not this slice): for a signed-in member, how many times they have played the game and how long ago, from Play history and, where linked, BGG plays, possibly with a suggestion, never setting the answer; waits for Play history (release 3) and for reading BGG plays, which no release plans yet
- [ ] T173 "Volunteer as Table Host" (feature 002, with Raffle; decided 2026-12-09): the Raffle host selection strategy's own member setting, the opt-in to the host raffle, in Raffle's own data; shown on every member's profile only while the club uses Raffle, through a profile area for strategy member settings (T119); a name-only member opts in on the club link, or an organiser sets it for them (proxy, audited); only members who opted in enter the draw; a test that a club not using Raffle shows no switch (T121)
- [ ] T183 Raffle tickets visible (FR-049; feature 002, with Raffle; decided 2026-12-09): each member sees their own ticket count on the night page of a night that draws hosts by raffle (a name-only member through the club link, proposed); the page explains how hosts are drawn from the Raffle strategy's own "How it works" sentence and settings (T118), never wording of the shared screen's own; RaffleDrawn keeps every entrant's ticket count at the draw, and the page shows them, with who was drawn, once the draw is done; before the draw a member reads only their own, with a privacy test (T077); only people who are Going are entrants (T182)
- [ ] T168 Docs for the new folders: when T161 to T163 and T171 create `src/Seating/PlacementRules/`, add its README and one per rule (T123 generates the code parts), and link them from `src/README.md`, `src/Seating/README.md` and the root README's Seating table

## Phase 16: History, the library at scale and the yearly summary (decisions of 2026-12-09; later features, none in this slice)

These tasks record decisions for later features so they are not lost; each moves to its own feature's tasks when that feature is specified. None is built in this slice.

- [ ] T175 Club night history, first form (release 1, after this slice; proposed for Martin to confirm): a composed screen in `GameKnights.Api/Screens` listing past game nights from GameNights and, for each, Seating's final tables (game, host, players), newest first, a page at a time, searchable by game or person; members and organisers only, first names, "former member" for a deleted person; a privacy test (T077). Needs a query for a past night's final tables in `GameKnights.Seating.Contracts`
- [ ] T176 Club night history from Play history (release 3): Play history answers "past nights" and "a past night's plays" from the Play records built from TablesFinalised and GameNightClosed (check-ins, corrections, second games, merged tables); the screen of T175 switches to that query and stops reading Seating for past nights
- [ ] T177 Club library built for a large library (release 2, with the library feature; docs/design.md, Club library and game requests): the library read a page at a time with the total, search and filters (name, player count, playing time, weight, mechanics, owner) run in the database on indexed columns in Library's read model, owners as link rows with hidden collections left out, sorting by the viewer's ranking on the filtered set; a performance test seeded with 3,000 games (SSBG's library holds about 2,730) that a page of 50 with filters answers in under a second
- [ ] T178 Collection sync within BGG's rate limits (release 2, with the library feature): imports as queued jobs through the one leased, throttled BGG worker (T053, research R7), never while a member waits; 202 and 429 retried with a growing wait; details fetched in batches and only for games missing or stale, behind nominations and searches in the queue; stale library games refreshed a share each night, oldest first; nightly sync staggered across members, one queued job per member; progress and failures shown to the member and to organisers; integration tests against recorded BGG responses, one for a 2,730-game first sync
- [ ] T179 Yearly summary (release 4; the design's yearly stats): a summary of the year for the club and for each member, built from club night history and play history, owned by Play history; the organiser looks over and publishes the club's, with a title of their own, and it can be shared into WhatsApp (assumed, to confirm). Blocked on the open question: compare with the organiser's "SSBG Wrapped 2026" when it is released and decide which stats the app produces; no stat is to be built before that
- [ ] T181 Standing open table (FR-047; decided 2026-12-09; feature 002, with Sortition and Players claim seats; not in this slice): a table with no host and no game that any registered participant can join, for drop-ins and casual play; a club setting with a per-night change, usable in any selection mode and snapshotted on the night (T101); in Seating, beside the walk-in and open-seats rule; shown as "Open table" on the game night page, the Build tables screen, the published tables on the club link and the tables export; it is not a game that runs, so it stands outside the number of games (T145), placement rules and play records; joined by drag and by button, signed in or through the club link, audited; unit and E2E tests. The details marked "proposed" in docs/design.md are confirmed first
- [ ] T182 Going, Maybe or Can't make it (FR-048; decided 2026-12-09; proposed for after the first slice, to confirm): an optional club setting, "Maybe answer", off by default, on the club's settings screen and audited when changed; with it off a person registers or withdraws as before and no Maybe is offered or counted, with a test; with it on, a registration's answer in GameNights, with a migration that reads every stored registration as Going; counts against capacity on the game night page and the dashboard ("2/36 attending, 0 maybe"; counts alone when no limit is set); Maybe holds no place, is not counted for the hosts drawn, earns no raffle ticket and is not seated until Going, and can switch to Going at any time while places remain (the reserve list when full); the answer on the club link and signed in, by an organiser for anyone, audited; the answer on RegistrationChanged and in the registrations export (T074); unit, integration and E2E tests. The details marked "proposed" in docs/design.md, and whether Maybe may vote or nominate, are confirmed first

## Phase 17: For sale (decided 2026-12-09; a later feature, proposed for release 2 with the library; none in this slice)

Recorded so the decision is not lost; these move to the library feature's tasks when it is specified. The details marked "proposed" in docs/design.md (Club library and game requests, For sale) are confirmed with Martin first.

- [ ] T187 Check what BGG exposes for its marketplace before anything is built on it: read, through the throttled queue and against recorded responses, the collection's "for trade" flag for a member with a public collection; a game's marketplace listings from the XML API (are they current GeekMarket listings, and do they name the seller); whether a user's own GeekMarket listings can be read at all; the addresses to link to for a user's listings and a game's marketplace page; and that BGG's XML API terms allow showing this. Write the answers into docs/design.md and close the open question; where the answer is no, T190 only links out
- [ ] T188 Sale listings in Library (`src/Library/GameKnights.Library/`): a listing holds the game, a price or "offers", a condition, a short note and the seller, and nothing else; list, mark sold, renew and remove, by the seller signed in, through the club link for a name-only member (account holders' listings refused there), and by an organiser for any; the daily job expires a listing after the club's period (default 60 days, proposed); SaleListingChanged as an auditable event; a seller's listings go with PersonDeleted and move with PeopleMerged; no payment, price paid or buyer is stored; unit and integration tests
- [ ] T189 The For sale screen and operations per a contract written with the library feature: the list a page at a time with search by game, each listing with the game card, price or "offers", condition, note and the seller's first name; seen through the club link and by signed-in members, not by visitors (proposed), with a privacy test (T077); "Login required" on nothing a name-only member needs (T150); help text (T153); E2E journey: a name-only member lists a game through the club link, another person sees it, the seller marks it sold
- [ ] T190 Sale listing sources extension point (`src/Library/SaleListingSources/`, made with `New-Extension.ps1`, T123): In-app listings, and BGG GeekMarket behind the driven port `IMemberMarketListings` with a fake in `tests/Fakes`; for a member with a BGG username it shows what T187 found readable (at least "For trade on BGG" from the collection sync, T178) and always links out to their listings on BGG; every call through the throttled BGG queue, never on page load; the club can turn the source off and a member can turn off their own; a README per strategy, linked from `src/Library/README.md` and the root README

## Order of work: usable slices

The constitution's order of work rules here: each slice is built only when everything a person needs
to reach it already works on a fresh deployment, and each is deployed and tried before the next
starts. Phases above group tasks by story; this list is the order they are built and tried in.

1. **The first organiser gets in.** T085, T086, T088. The setup link and first-organiser sign-in
   are built and were tried on the deployed site on 2026-12-09; club details in the flow, link
   expiry and T088 are still to do.
2. **Into the GameKnights shape.** Step A (T113 to T117, done), step A2 (T125 to T129) deployed
   and tried through the API, then step B (T118 to T123). No new behaviour.
3. **The organiser sets up the club, its series and nights, each with a selection mode.** T112
   (boards approved), T100, T101, T102, T103, T104, T105, T111, then T069, T070, T073, built
   as strategies: club defaults, a Monday Democracy series and a one-off night, each opening with its
   own snapshot and its phase timeline on the dashboard. Makes US1 (the club link, registering, voting)
   usable. As built at 94597c4: club defaults, series, one-off nights and Night control work from a
   fresh club with no seed data (`tests/E2E/SchedulingJourneyTests.cs`), ahead of the selection mode
   and snapshot tasks (T100, T101), which are still to do; every night runs the club's one mode.
4. **Hosts nominate games, with or without an account.** T087, then US3 and US4 as built, then
   T149, T150, T151 (hosts need no account, decided 2026-12-09), then T166 and T167 (the teaching
   choice, decided 2026-12-09).
5. **The organiser closes each phase (or a schedule does), builds tables and publishes.** T148,
   T071, T072, then Phase 13
   (T130 first, T131 to T142, T144, T145, T146), T152, T108, T109: the Build tables screen, By hand and Borda run and
   compared per night, then adjusted and published. Makes US2 usable. Then the placement rules
   (T157 to T164, T168) and teach answers (T169 with the vote screen, then T170 and T171): the organiser chooses the rules, every strategy applies them, and the
   organiser overrides any of them. As built at 94597c4: T071 is done, T148 and T072 are partly
   built (the notices for a cancelled or moved night are missing), and Build tables runs By hand, Borda
   and STV, taking a strategy's draft at once; comparing drafts is not built (T134).
6. **Reminders.** T124, then US5: every message comes from the strategy that owns it.
7. **The night runs without the app.** T074, T075, T076. Done (07a603c).
8. **Polish.** T077 to T084, T110, T153, T154, T082 last.
9. **Other modes.** Sortition's Raffle, Players claim seats (anyone unclaimed at the cut-off goes on
   the organiser's unseated list) and Curated, and STV table building
   (T143) and the Fairness placement rule (T165) (feature 002), Raffle bringing its "Volunteer as
   Table Host" member setting (T173), each made with
   `New-Extension.ps1`, so SSBG's Thursday series can use its own mode. With them the standing
   open table (T181) and visible raffle tickets (T183); Going, Maybe or Can't make it (T182) comes
   before Raffle, which counts only people who are Going.
10. **Later features.** Phase 16 (T175 to T179) and For sale (Phase 17: T187 first, then T188 to
    T190, with the library).

Sortition is not in this slice (confirmed 2026-12-09). Everything in item 9 is feature 002: Raffle,
Players claim seats, "Volunteer as Table Host" (T173), visible raffle tickets (T183) and the
standing open table (T181). T173 and T183 are listed in Phase 15 only because they were recorded
with that day's decisions; they are feature 002 tasks and move to its task list when it is specified.

T180 (status colours) goes with the polish of slice 8. T184 to T186 are done; they record work
that was built on 2026-12-09 without a task.

## Dependencies

- Setup → Foundational → slices in the order above. A slice starts only once the slice before it
  has been deployed and tried.
- T079 needs US2 and T132.
- T130 comes before T135: the reload bug empties the draft once Selection stops choosing games.
- T157 needs T131; T158 needs T101; T159 needs T132 to T134; T162 and T163 need T152; T163 and T167
  need T166. T170 needs T169; T171 needs T166 and T169; T172 waits for Play history; T173 waits
  for Raffle. T175 to T179 belong to later features (Phase 16); T176 needs Play history, T177 and
  T178 the library feature, and T179 the decision on which stats. T183 needs Raffle and T182;
  T181 waits for Sortition (feature 002) and T182 for Martin to confirm its proposed details. T188 to T190 need T187 and the
  library feature; T190 needs T178.

## Parallel examples

- **Phase 2**: T011, T015, T021, T022, T025 together.
- **US1**: T026, T027, T028 together; then T029–T032 in sequence.
- **US2**: T037–T041 together; T042 and T044 in parallel.
- **US3**: T051, T052 together; T053 alongside T055.

## Implementation strategy

Build, deploy and try one slice at a time, in the order above. The app on a fresh deployment is
usable after every slice, with no seed data.
