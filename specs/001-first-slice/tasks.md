# Tasks: First Slice — Run the Weekly Game Night Without the Sheet

**Input**: `specs/001-first-slice/` — plan.md, spec.md, research.md, data-model.md, contracts/,
quickstart.md; architecture rules in `.specify/memory/constitution.md` and `docs/design.md`.

**Tests**: Included. The constitution's Definition of done requires unit or property tests for
every rule, architecture tests, and end-to-end journeys.

**Format**: `- [ ] [ID] [P?] [Story?] Description with file path`. `[P]` = can run in parallel.
Module paths are `src/Club/<Module>/<Module>.<Layer>/` (Layer = Domain, Application, Contracts,
Adapters).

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
- [X] T019 Implement `GameNight` (data-model.md GameNight.Status, GameNight.Capacity, GameNight.OpenLinkVersion) and GameNightsDbContext in `src/Club/GameNights/`; organiser use case "Create a game night" by hand
- [X] T020 Implement `Phase` (data-model.md Phase.Kind, Phase.State) and phase deadlines set on GameNightOpened in `src/Club/Selection/Selection.Domain/Phases/`
- [X] T021 [P] Implement `Game` (data-model.md Game.*) with GamesDbContext and "Find a game" against cache in `src/Club/Games/`
- [X] T022 [P] Define driven ports `IGameReference`, `IIdentifyMembers`, `INotificationChannel`, `IGameNightLinks`, `ITableLinks`, `ILiveVotes` in each owning module's Application and fakes in `tests/Fakes/`
- [X] T023 Implement development sign-in and the recorded BGG stub in `src/Infrastructure/Development/`
- [X] T024 Wire modules, ports and adapters in `src/App/Program.cs`; seed a sample club, two organisers, ten members and one game night with offered games in `src/App/Seed/SampleClub.cs`
- [X] T025 [P] Shared layout, phone-first styles and accessible components (buttons for every drag) in `src/Web/Shared/`

**Checkpoint**: `./Build.ps1 -Target Test` passes; the app runs under Aspire with a seeded night.

## Phase 3: User Story 1 — Register and vote from one link, no account (P1) 🎯 MVP

**Goal**: anyone registers and ranks games from the open link with no account.
**Independent test**: open the seeded night's open link signed out, register and rank 3 games;
the organiser sees them (quickstart 1–3).

- [X] T026 [P] [US1] Unit tests for the same-name rule (data-model.md Person.DisplayName; FR-001a) in `tests/Unit/People/DisplayNameTests.cs` — *Usable from slice 2*
- [X] T027 [P] [US1] Unit tests for ballots: one state per game, rank limit, editable until voting closes (data-model.md Ballot.Ranks, Ballot.Ok, Ballot.No) in `tests/Unit/Selection/BallotTests.cs` — *Usable from slice 2*
- [X] T028 [P] [US1] Unit tests: open link refused for Account persons, replaced or closed links (FR-003, FR-004) in `tests/Unit/GameNights/OpenLinkTests.cs` — *Usable from slice 2*
- [X] T029 [US1] Implement "Add a name-only member" publishing NameOnlyMemberAdded in `src/Club/People/People.Application/AddNameOnlyMember.cs` — *Usable from slice 2*
- [X] T030 [US1] Implement `Registration` (data-model.md Registration.Channel, Registration.Withdrawn) and Register/Withdraw use cases with capacity refusal in `src/Club/GameNights/GameNights.Application/Registration/` — *Usable from slice 2*
- [X] T031 [US1] Implement Data Protection open-link tokens with version (research R2) in `src/Infrastructure/DataProtection/GameNightLinks.cs` — *Usable from slice 2*
- [X] T032 [US1] Implement `Ballot` and "Rank offered games" publishing VotesChanged (actor, channel) in `src/Club/Selection/Selection.Application/Voting/` — *Usable from slice 2*
- [X] T033 [US1] Implement open-link endpoints per contracts/http-api.md "Open link" in `src/App/Endpoints/OpenLinkEndpoints.cs` — *Usable from slice 2*
- [X] T034 [US1] Implement ranked-count query and SignalR `RankedCounts` (counts only, FR-018) in `src/Infrastructure/SignalR/VotesHub.cs` — *Usable from slice 2*
- [X] T035 [US1] Build the open-link page: name picker/new name, Register, rank with drag and Up/Down buttons, OK/no marks in `src/Web/Pages/OpenLink/GameNightPage.razor` — *Usable from slice 2*
- [X] T036 [US1] E2E journey "register and vote in under 60 s" in `tests/E2E/OpenLinkJourneyTests.cs` — *Usable from slice 2*

## Phase 4: User Story 2 — Organiser seats everyone and publishes tables (P1)

**Goal**: scores, games that run, manual seating, explicit Publish, read-only tables link.
**Independent test**: with seeded ballots, score, seat by hand, publish, open the tables link
signed out (quickstart 6–9).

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
- [X] T048 [US2] Build the organiser seating screen: scores, unseated list, drag and "Move to table…" buttons, preview, Publish with warnings in `src/Web/Pages/Organiser/Seating.razor` — *Usable from slice 4*
- [X] T049 [US2] Implement organiser override of registrations and ballots (proxy, audited; FR-027) in `src/App/Screens/OrganiserOverrides.cs` — *Usable from slice 4*
- [X] T050 [US2] E2E journey "seat, publish, re-publish notifies only changed" in `tests/E2E/SeatingJourneyTests.cs` — *Usable from slice 4*

## Phase 5: User Story 3 — Host nominates games with BGG lookup (P1)

**Goal**: signed-in members nominate up to 3 games found through BGG.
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

**Goal**: invite link, email-code sign-in, merge name-only members.
**Independent test**: open an invite link, sign in with an email code, join.

- [X] T059 [P] [US4] Unit tests for merge (PeopleMerged repoints ids) and the two-organiser rule (data-model.md Membership.Role) in `tests/Unit/People/MergeTests.cs` — *Usable from slice 3*
- [X] T060 [US4] Implement sign-in through the deployment's own Auth0 tenant (email OTP, Google, Microsoft; set up by `Setup-Environment.ps1`) with ASP.NET Core OpenID Connect in `src/App/Auth/Auth0SignIn.cs`; not yet tried against a live tenant
- [X] T061 [US4] Implement Sign in, Join the club, invite links in `src/Club/Membership/Membership.Application/Joining/` — *Usable from slice 3*
- [X] T062 [US4] Implement "Merge a name-only member" and PeopleMerged handlers in each module's Application — *Usable from slice 3*
- [X] T063 [US4] Implement open-link replace/close endpoints and organiser member screens in `src/App/Endpoints/MemberEndpoints.cs` and `src/Web/Pages/Organiser/Members.razor` — *Usable from slice 3*

## Phase 7: User Story 5 — Reminders that carry the link (P2)

**Goal**: phase emails for account holders; copyable WhatsApp reminder.
**Independent test**: "voting closes soon" email arrives in the SMTP catcher; reminder text holds the open link.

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

- [ ] T069 [P] [US6] Time-travel tests: two series each create their next night with their own settings snapshot, phases open/close within a minute, idempotent, BST change in `tests/Unit/GameNights/WeeklyCycleTests.cs`
- [ ] T070 [US6] Implement several `GameNightSeries` (data-model.md GameNightSeries.RRule, GameNightSeries.Venue, GameNightSeries.SelectionMode), one-off nights (data-model.md GameNight.SeriesId) and "Create the next occurrence" per series on the daily job in `src/Club/GameNights/GameNights.Application/Series/`
- [ ] T071 [US6] Implement "Advance due phases" and the minute worker in `src/Club/Selection/Selection.Application/Phases/AdvanceDuePhases.cs` and `src/App/Workers/MinuteWorker.cs`
- [ ] T072 [US6] Implement phase close/extend/reopen and cancel/move game night with notices in `src/App/Endpoints/PhaseEndpoints.cs`
- [ ] T073 [US6] Build the club defaults, series list and editor, one-off night and selection-mode picker screens from the approved design boards in `src/Web/Pages/Organiser/`

## Phase 9: User Story 7 — The night runs without the app (P3)

**Goal**: CSV and printable exports.
**Independent test**: export a published night and run it from paper.

- [ ] T074 [P] [US7] Unit tests for CSV content and escaping in `tests/Unit/Exports/CsvExportTests.cs`
- [ ] T075 [US7] Implement registrations and tables CSV exports (UTF-8 with BOM) in `src/App/Screens/Exports.cs`
- [ ] T076 [US7] Build print view with print stylesheet in `src/Web/Pages/Organiser/Print.razor`

## Phase 10: Polish & Cross-Cutting

- [ ] T077 [P] Privacy test matrix: everyone's picks visible on the open link with first names only, account holders' entries unchangeable through it, first names on tables link (FR-032) in `tests/Integration/PrivacyTests.cs`
- [ ] T078 [P] Accessibility checks (axe) on every page in `tests/E2E/AccessibilityTests.cs`
- [ ] T079 [P] Golden master: replay anonymised past sheet weeks; Borda matches Vote Stats (SC-005) in `tests/Integration/GoldenMasterTests.cs`
- [ ] T080 [P] Bicep for SQL, Storage, Communication Services, App Insights, Key Vault and a hosting switch (research R9) in `infra/main.bicep`
- [ ] T081 Vote-close spike test in `tests/Perf/VoteCloseSpike.cs`
- [ ] T083 Add `-Target Setup` to `Build.ps1`: check .NET SDK, WSL Containers, Azure CLI and `az login`, with fix instructions (FR-034)
- [ ] T084 Make `-Target Deploy` prompt only for subscription, region, deployment name, environment and optional custom domain, saving answers to `infra/<name>.bicepparam` so re-runs prompt for nothing (FR-034)
- [ ] T085 Generate and print a one-time setup token on first deploy in `src/App/Setup/SetupLink.cs` (FR-035)
- [ ] T086 Build the first-run setup flow: sign in, become first organiser, enter club details and BGG token, then expire the link, in `src/Club/Membership/Membership.Application/SetUpTheClub.cs` and `src/Web/Pages/Setup/FirstRun.razor` (FR-035, FR-036)
- [ ] T087 Store the BGG token encrypted (Data Protection) and read it at runtime in `src/Infrastructure/Bgg/BggTokenStore.cs`; remove it from configuration and Key Vault (FR-036)
- [ ] T088 E2E test: fresh deployment, setup link, first organiser, link refused on second use, in `tests/E2E/FirstRunTests.cs`
- [x] T091 Add EF Core migrations to Membership for SQLite, with a baseline for databases made before them, in `src/Club/Membership/Membership.Adapters/Migrations/` and `src/App/Persistence/Database.cs`; test in `tests/Integration/MembershipMigrationTests.cs`
- [x] T092 Club theme setting (neutral, ssbg), read by every page's layout and chosen by organisers on the dashboard, in `src/App/Screens/ClubLookScreen.cs` (FR-038)
- [x] T093 Theme roles and the two themes in `src/Web/wwwroot/app.css`; restyle the layout and every page to the design canvas (FR-038)
- [ ] T094 Edit picks as its own screen with 1st/2nd/3rd buttons per game, OK and no marks, and a ranked list with button reordering (design canvas: Edit picks; FR-033, FR-016)
- [ ] T095 Search, filters (complexity, host, mechanisms, several of each) and sort on the game night page and the vote screen, with a "no games match" message (FR-018a)
- [ ] T096 Cache BGG mechanisms and description with each game; show them on hover, focus or tap, with the BGG link (FR-013)
- [ ] T097 A host's picks default to their own nominations, count as their ballot and show as defaults until changed (FR-016a)
- [ ] T098 Game night page people table: the viewer's row first, hosts marked, searchable (FR-018)
- [ ] T099 Organiser: choose the club theme in a settings screen that checks contrast (docs/design.md, Layout and club theme), replacing the dashboard control

## Phase 11: Selection modes and policy seams (FR-039, FR-040, FR-041)

**Goal**: every extension point is a policy chosen by name from the night's settings snapshot; Democracy is one preset.
**Independent test**: two nights with different modes and scoring run side by side; an architecture test finds no option chosen outside a registry.

- [ ] T100 Policy registry per owning module and `SelectionMode` with presets Democracy and Sortition, compatibility check, club default, per series and per night (data-model.md SelectionMode, ClubSettings.DefaultSelectionMode) in `src/Club/Selection/Selection.Domain/Modes/`
- [ ] T101 Snapshot each module's settings on GameNightOpened (data-model.md GameNight.SelectionMode) and read only the snapshot afterwards, replacing live club-settings reads in `src/Club/Selection/` and `src/Club/Seating/`
- [ ] T102 Phases contributed by stage options with timings from the snapshot, replacing the fixed HostCall/Voting pair, `PhaseKind` enum and static `PhaseTiming` (data-model.md Phase.Kind) in `src/Club/Selection/Selection.Application/Phases/`
- [ ] T103 `HostSelectionPolicy`: Volunteer built; Raffle listed as unavailable, in `src/Club/Selection/Selection.Domain/Stages/`
- [ ] T104 `GameOfferingPolicy`: Host picks built; Curated listed as unavailable, in `src/Club/Selection/Selection.Domain/Stages/`
- [ ] T105 `ParticipantChoicePolicy`: Ranked choice and None, in `src/Club/Selection/Selection.Domain/Stages/`
- [ ] T106 `VoteScoringPolicy` chosen by name from the snapshot (Borda with weights, STV), replacing the ternary in `src/Club/Selection/Selection.Application/SelectionApplication.cs`
- [ ] T107 `SeatingPolicy`: Allocator with review built; Self-claim listed as unavailable, in `src/Club/Seating/Seating.Domain/`
- [ ] T108 Seating snapshot (docs/design.md, Seating snapshot) and `AllocatorPolicy` with Greedy and Manual; the organiser runs several and adopts one (FR-041) in `src/Club/Seating/`
- [ ] T109 `TableAnalysis` with Demand vs seats and Forecast tables, shown per proposal to compare plans, in `src/Club/Seating/`
- [ ] T110 `HostSuggestionSource` and `RankingPolicy` seams with their registries; options listed as unavailable until the library and Tastes features build them
- [ ] T111 Architecture test: every extension point's option is resolved through its registry from the night's snapshot, in `tests/Architecture/PolicyTests.cs`
- [ ] T112 Design boards for club defaults, series editor, one-off night, selection-mode picker and allocator comparison, approved before T073 and the seating comparison screen

## Phase 12: Into the GameKnights shape (docs/design.md, Project layout; constitution, Architecture Rules)

**Goal**: the code follows the approved layout before any more features are built, so every option lands in its own project.
**Independent test**: every existing test passes unchanged in behaviour after each step; the architecture tests enforce the new rules; the deployed app still signs in, opens the organiser page and serves the open link.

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
- [ ] T129 Deploy and try: sign in, organiser page, open link, through the API

Step B, options and parity:

- [ ] T118 Option description (name, How it works sentence, phases, needs and provides, scope), settings record base, journey list and messages contract in each capability's `.Contracts`
- [ ] T119 Option registry wired by name in the hosts, and `OptionArea` in GameKnights.Web rendering each area's options with DynamicComponent from the area contract (night, viewer, acted-for, channel, the viewer's facts for the night, table or game)
- [ ] T120 `GameKnights.Mcp` host over `GameKnights.Api.Client`, loading every `.Mcp` project's tools, resources and prompts; first tools for the open-link attendee journey and the organiser dashboard
- [ ] T121 Architecture and parity tests: no shared screen names an option; an option not chosen for a night shows nothing in either front end; every journey moment is served by `.Razor` and `.Mcp` or marked with a reason, in `tests/GameKnights.Architecture.Tests/` and `tests/GameKnights.Parity.Tests/`
- [ ] T122 Capability test kits every option must pass (settings defaults and snapshot round-trip; seating: seats never exceed a game's maximum)
- [ ] T123 `tools/New-Extension.ps1` creating an option folder with its projects, test project and README; `./Build.ps1 -Target Docs` generating README parts with a test that fails when one is missing or stale; `docs/extensions.md` for contributors
Step E, messages from options:

- [ ] T124 Move Notifications' fixed message list into the options that own each message (`Messages/`), with Notifications sending through each member's channels; the organiser's WhatsApp text and member message settings list the night's options' messages

With Phase 12 done, Phase 11's tasks build in the new layout: T100 to T106 as options under `GameKnights.Selection.*`, T107 to T109 under `GameKnights.Seating.*`, and their paths above are read in that layout.
- [ ] T082 Run every quickstart.md scenario and record results in `specs/001-first-slice/quickstart.md`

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
   (boards approved), T100, T101, T102, T103, T104, T105, T106, T111, then T069, T070, T073, built
   as options: club defaults, a Monday Democracy series and a one-off night, each opening with its
   own snapshot and its phase timeline on the dashboard. Makes US1 (open link, registering, voting)
   usable.
4. **Hosts sign in and nominate games.** T087, then US3 and US4 as built.
5. **Phases run on time and the organiser seats and publishes.** T071, T072, T107, T108, T109: the
   shared seating screens, allocators run and compared per night, then adjusted and published.
   Makes US2 usable.
6. **Reminders.** T124, then US5: every message comes from the option that owns it.
7. **The night runs without the app.** T074, T075, T076.
8. **Polish.** T077 to T084, T110, T082 last.
9. **Other modes.** Sortition's Raffle, Self-claim and Curated (feature 002), each made with
   `New-Extension.ps1`, so SSBG's Thursday series can use its own mode.
## Dependencies

- Setup → Foundational → slices in the order above. A slice starts only once the slice before it
  has been deployed and tried.
- T079 needs US2.

## Parallel examples

- **Phase 2**: T011, T015, T021, T022, T025 together.
- **US1**: T026, T027, T028 together; then T029–T032 in sequence.
- **US2**: T037–T041 together; T042 and T044 in parallel.
- **US3**: T051, T052 together; T053 alongside T055.

## Implementation strategy

Build, deploy and try one slice at a time, in the order above. The app on a fresh deployment is
usable after every slice, with no seed data.
