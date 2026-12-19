# Tasks: Mobile Usability and Responsive Design Changes (#101)

**Input**: `specs/101-mobile-usability-and-responsive-design-c/` (spec.md, plan.md, research.md, data-model.md, contracts/api-and-mcp.md, contracts/ui-components.md, quickstart.md, item.md)

**Tests**: requested by the spec (every FR has a *Check*). Test tasks come first in each rider and must fail before the code lands.

**Organization**: by user story. Rider numbers (T305 to T315) from the spec are kept in each task's text so they trace to issue #101. Each rider is its own commit that passes every check on its own (FR-101-8).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: different files, no dependency on an unfinished task.
- Paths are repo-relative. `Web` = `src/Hosts/GameKnights.Web`; `Api` = `src/Hosts/GameKnights.Api`; `Mcp` = `src/Hosts/GameKnights.Mcp`; `Client` = `src/Hosts/GameKnights.Api.Client`.

## Rules that apply to every task

- Every commit that adds or changes a screen also adds or changes its API operation and MCP tool, and `tests/Architecture/ParityTests.cs` passes (AGENTS.md; FR-900).
- Every layout task is checked on phone and desktop, in both themes; no page names a colour or font; only theme roles in `Web/wwwroot/app.css` (FR-902).
- New views and changed notes pass `tests/Architecture/HelpTests.cs`; help says "tap".
- Before a rider is "done": ask the manager to deploy (`Build.ps1 -Target Deploy -Environment ssbg`) and hand-check on the deployed site, phone and desktop. Workers do not deploy.
- Each rider updates `docs/specs/` pages, the affected `src/` READMEs and the lexicon terms it introduces (FR-901); a finding is fixed inside the rider, never split off.

---

## Phase 1: Setup

**Purpose**: confirm the ground before building.

- [X] T001 Read `Web/Shared/` and the page lists in `tests/E2E/AccessibilityTests.cs` (36 signed-in, 8 public); record in `specs/101-mobile-usability-and-responsive-design-c/research.md` (R-7) the exact page list the guard will reuse.
- [X] T002 [P] Read `Api/Screens/SeatingScreen.cs` and the `get_build_tables` / `get_table_analyses` tools; confirm teach answers are returned (research R-6). If a field is missing, record it in `contracts/api-and-mcp.md` so T052 adds it with its MCP tool in one commit.
- [X] T003 [P] Resolve the NameSuggestion `id` conflict: `data-model.md` says no id, FR-101-4 and `contracts/api-and-mcp.md` return `id`. FR-101-4 (the spec) wins; edit `data-model.md` (`NameSuggestion`) to add `id` (person id, so two people sharing a name stay distinct) and remove the "open question" line.

---

## Phase 2: Foundational (shared parts, blocks all stories)

**Purpose**: the shared UI and paging contract that most riders use. Covers the shared half of T307, T309 and the paging rules of FR-101-3 and FR-101-6.

- [X] T004 [P] Add `BottomSheet` in `Web/Shared/BottomSheet.razor`: focus trapped, Escape and a Close button dismiss, a button for every drag, theme roles only (contracts/ui-components.md). Add component test in `tests/E2E/` (or the existing component-test project) for focus, Escape and Close.
- [X] T005 [P] Add remembered-choice helper `Web/Shared/RememberedChoice.cs` plus JS interop in `Web/wwwroot/`: key `gk:{clubHost}:{page}:{choice}` per club and page, not per night; value a small JSON object; storage that throws returns defaults (data-model.md "Remembered view choice"; FR-101-3). Unit test for key format and blocked-storage fallback.
- [X] T006 [P] Add `SaveBar` in `Web/Shared/SaveBar.razor` with `IsDirty`, `IsSaving`, `OnSave`, `OnDiscard`, `Message`; sticky at the bottom on a phone, at form end on desktop, one per page, Save at least 44 px tall, result announced in a live region (board S1; contracts/ui-components.md). Component test for each state.
- [X] T007 Add `CompactList<TItem>` in `Web/Shared/CompactList.razor` using T004 and T005: `Load(search, filter, page, pageSize)` returning items and `total`, `Row` template, filter chips, `RememberKey`; 25 rows default, 50 on request; debounced search; "Nothing matches" with a Clear filters button when a filter hides every row (board S2; FR-101-3). Component tests for empty state, paging and page past the end.
- [X] T008 [P] Add the shared paging contract in `src/` (a Contracts-level `PagedResult<T>` and clamp helper with `items`, `total`, `page`, `pageSize` per data-model.md `Paged list.items`, `Paged list.total`, `Paged list.page`, `Paged list.pageSize`): page 1-based, past the end returns the last page, `pageSize` 25 or 50 else 400, absent parameters return today's response (FR-101-6). Place where `PastNightsScreen` can reuse it without a capability reading another's internals (follow `docs/specs/architecture.md`). Unit test for the clamp and size rules.
- [X] T009 [P] Add lexicon entries for "save bar", "compact list", "sheet" (bottom sheet) and "Admin page" selector in `docs/specs/lexicon.md`.

**Checkpoint**: `SaveBar`, `CompactList`, `BottomSheet`, remembered-choice helper and paging contract exist and are tested.

---

## Phase 3: User Story 1 - Members come and pick games within a screen or two (P1) 🎯 MVP

**Goal**: night page, nights list and join are fast on a phone (T305, T313, T314).

**Independent Test**: on a 390 px phone with the seeded club (43 people), open the night page, see "I'm coming" in the first screen, join with one name field and set a pick.

### Tests for User Story 1

- [X] T010 [P] [US1] API tests for `GET /api/n/{link}/people/suggest` in `tests/Api/`: under 2 letters 400 (`suggest-too-short`), at most 5 results, hidden person excluded, with the last-came date, 21st request in a minute 429 (`suggest-rate-limited`), unknown or withdrawn link 404 (FR-314-1, FR-101-4).
- [X] T011 [P] [US1] Unit tests in `tests/Unit/` for name matching in `NameSuggestScreen` (starts-with, case and accent insensitive; `NameSuggestion.name`, `NameSuggestion.lastCame` per data-model.md).
- [X] T012 [P] [US1] Test in `tests/Api/` that the nights view payload holds no full name list (FR-314-2).
- [X] T013 [P] [US1] E2E tests in `tests/E2E/NightPageBoardTests.cs`, `SignedInComingTests.cs`, `NightHeroEstimateTests.cs`: "I'm coming" above the fold at 390 px; Games / Who's coming switch; filters remembered across reload; blocked storage shows default; first 25 people then "Show all" (FR-305-1 to 3, FR-101-2, FR-101-3).
- [X] T014 [P] [US1] E2E test for "I'm coming" on each upcoming night in the nights list, one tap registers (FR-313-1) in `tests/E2E/NightFinderFiltersJourneyTests.cs`.
- [X] T015 [P] [US1] E2E test for join with one name field: type two letters, see at most 5 names with "last came {date}", one tap joins; two people sharing a name stay distinct in `tests/E2E/JoinAndMergeJourneyTests.cs`.

### Implementation for User Story 1

- [X] T016 [US1] Add `Api/Screens/NameSuggestScreen.cs` composing People Contracts (name, hidden flag) and GameNights Contracts (last-came date); add `GET /api/n/{link}/people/suggest?q=` in `Api/Endpoints/OpenLinkEndpoints.cs` returning `id`, `name`, `lastCame` (NameSuggestion.name, NameSuggestion.lastCame); minimum 2 letters, max 5, hidden excluded (FR-101-4, research R-1, R-2).
- [X] T017 [US1] Add the ASP.NET Core fixed-window limiter, 20 a minute partitioned by link plus caller (attendee cookie or account, else IP), 429 problem details with `code`, in `Api/` startup and the suggest endpoint (research R-8). Depends on T016.
- [X] T018 [US1] Add `SuggestNames` to `Client/` (`IClubApi`) and MCP tool `suggest_names(link, q)` in `Mcp/` with `suggest-too-short` and `suggest-rate-limited` errors; add its `ParityTests` entry in the same commit. Depends on T016.
- [X] T019 [US1] Remove the full known-name list from the nights view payload built by `Api/Screens/OpenLinkScreen.cs` (keep `ShownNames` for `PastNightsScreen`); update `NightsListPage.razor`, `GameNightPage.razor` and `PicksPage.razor` in `src/GameNights/GameKnights.GameNights.Razor/Pages/OpenLink/` to stop reading it (FR-314-2).
- [X] T020 [US1] Build the one-name-field join with suggestions in `src/GameNights/GameKnights.GameNights.Razor/Pages/OpenLink/` (board 17d): debounced call to T018's client method, tap a name to join by `id` through the existing register operation. Depends on T018, T019.
- [X] T021 [US1] Build the night page to board 1c in `GameNightPage.razor` and `PicksPage.razor`: "I'm coming" in the hero; phone Games / Who's coming switch; one-line game rows with 1st/2nd/3rd; "who" expansion showing only what the page shows today (open votes, private reasons); filter `BottomSheet`; one-line people and picks bar; side by side on desktop; first 25 people then "Show all"; switch and filters via `RememberedChoice` keyed per club and page (FR-305-1 to 4, FR-101-2, FR-101-3). Depends on T004, T005.
- [X] T022 [US1] Add "I'm coming" per upcoming night in `NightsListPage.razor` using the existing `register_for_night` and `list_upcoming_nights` (board 17c); no new operation (FR-313-1).
- [X] T023 [US1] Add the night-page and nights-list CSS to `Web/wwwroot/app.css` using theme roles only; verify no sideways scroll at 320 px.
- [X] T024 [US1] Update `HelpTests` expectations and help text for the new views ("tap"); update `docs/specs/` pages, `src/GameNights/**/README.md`, and the design canvas approval register `docs/design-canvas/README.md` for boards 1c, 17c, 17d.
- [ ] T025 [US1] Ask the manager to deploy to `ssbg`; hand-check phone and desktop, both themes: night page first screen, switch and filters survive reload, join by two letters, MCP `suggest_names`. Record in the item.

**Checkpoint**: US1 works on its own, parity green.

---

## Phase 4: User Story 2 - Organisers find and act on a person by search (P1)

**Goal**: Members, the long lists and the game filters work by search and paging, on pages, API and MCP (T306, T309, T312).

**Independent Test**: on Members (275 name-only), search a name and act on the row from the sheet; on Audit trail, search "policy" and page.

### Tests for User Story 2

- [-] T026 [P] [US2] Unit tests in `tests/Unit/` for `suggestedAccountId` (Member row.suggestedAccountId, `data-model.md`): one match gives the id; none and two give null; first name plus surname initial rule (FR-101-5). (Removed 2026-12-19: not built in #101.)
- [-] T027 [P] [US2] API and MCP tests in `tests/Api/` for `GET /api/members?tab&search&filter&page&pageSize` and `list_members`, including a timing test under 500 ms for 300 name-only members (FR-306-2, FR-101-5). (Removed 2026-12-19: not built in #101.)
- [ ] T028 [P] [US2] Contract tests, with and without parameters, for audit, past nights, series, upcoming nights, collection and offered games: no parameters returns today's rows; paged returns `total` (Paged list.total), `page` (Paged list.page), `pageSize` (Paged list.pageSize); page past the end returns the last page; bad `pageSize` 400 (FR-309-2, FR-101-6) in `tests/Api/`.
- [ ] T029 [P] [US2] API and MCP tests for collection and offered-games filters `players`, `playTime`, `teaching`, `hidePicked` (FR-312-2); `hidePicked` uses the signed-in caller's own picks only.
- [-] T030 [P] [US2] E2E tests: `tests/E2E/MembersBoardTests.cs` (tabs, search, All/New/Matches, one row per person, sheet actions, 25 or 50, at most 4 screens at 390 px), `AuditJourneyTests.cs`, `CollectionJourneyTests.cs`, `HistoryPastNightsTests.cs`, `NightsAndSeriesBoardTests.cs`, `CollectionMultiFilterJourneyTests.cs` (search, filter, 25-row paging, filter sheet, Nothing matches). (Removed 2026-12-19: not built in #101.)

### Implementation for User Story 2

- [-] T031 [US2] Add the suggestion query in `src/Membership/GameKnights.Membership/` (one pass over the club's accounts, dictionary by normalised full name and by first name plus surname initial; id only when exactly one match; Member row.suggestedAccountId) and expose it through Membership Contracts (research R-5). (Removed 2026-12-19: not built in #101.)
- [-] T032 [US2] Extend `Api/Screens/MembersScreen.cs`, `Api/Endpoints/MemberEndpoints.cs`, `Client/` and `list_members` in `Mcp/` with `tab`, `search`, `filter=all|new|matches`, `page`, `pageSize` and `suggestedAccountId`; add the `ParityTests` entry in the same commit. Depends on T008, T031. (Removed 2026-12-19: not built in #101.)
- [-] T033 [US2] Build Members to board 10b in `src/Membership/GameKnights.Membership.Razor/Pages/Organiser/Members.razor`: Accounts / Name-only tabs, search, filter chips, one row per person, actions in a `BottomSheet`, Matches shows the suggestion and confirms through the existing merge action only, `CompactList` paging. Depends on T007, T032. (Removed 2026-12-19: not built in #101.)
- [ ] T034 [P] [US2] Add `search`, `filter`, `page`, `pageSize` and `total` to audit: `Api/Screens/AuditScreen.cs`, `Api/Endpoints/AuditEndpoints.cs`, owning capability query, `Client/`, `get_audit_log`; parity entry. Depends on T008.
- [ ] T035 [P] [US2] Rework `Api/Screens/PastNightsScreen.cs` to the shared paging contract (25 or 50, `total`, last-page clamp; replace the 10-per-page constant), update `Api/Endpoints/PastNightsEndpoints.cs`, `Client/`, `list_past_nights`, and callers (`PastNightsViews.cs`, `PastNights.razor`, `McpJourneyTests`); parity entry. Depends on T008.
- [ ] T036 [P] [US2] Add the same parameters to series and the nights list: `/api/series`, `/api/me/nights` in `Api/Screens/MeScreen.cs`, `Client/`, `list_series`, `list_upcoming_nights`; parity entries. Depends on T008.
- [ ] T037 [P] [US2] Add `search`, `page`, `pageSize`, `players`, `playTime`, `teaching`, `hidePicked` and `total` to `/api/collection` (Library query, Game list filters), `Client/`, `get_collection`; parity entry. Depends on T008.
- [ ] T038 [P] [US2] Add `players`, `playTime`, `teaching`, `hidePicked` to the offered-games operation (Selection query), `Client/`, `list_offered_games`; parity entry.
- [x] T039 [US2] Build the shared `CompactList` pages: Audit trail, Collection (with the S4 filter sheet), Past nights (`src/GameNights/GameKnights.GameNights.Razor/Pages/PastNights.razor`, `src/Library/GameKnights.Library.Razor/Pages/Collection.razor`), Nights and series (`.../Pages/Organiser/Series.razor` and the nights list), plus Edit picks filters; locate the Audit and Edit picks pages under `src/**/Pages/`. Depends on T007, T034 to T038. (Done in 9063d4bd. Nights and series and the Edit picks filters are not rebuilt in #101: removed 2026-12-19, no new pages.)
- [ ] T040 [US2] Update `HelpTests`, `docs/specs/` pages, `src/Membership`, `src/Library`, `src/GameNights`, `src/Selection` READMEs and the approval register for boards 10b, S2, S4.
- [ ] T041 [US2] Ask the manager to deploy; hand-check on phone and desktop: Members search and sheet, Matches suggestion, audit search and paging, collection filters; MCP calls with the new arguments.

**Checkpoint**: US2 works on its own; every list operation answers as before with no parameters.

---

## Phase 5: User Story 3 - Forms save from one visible place; organisers work from a phone (P2)

**Goal**: one Save bar, quick wins, Dashboard/Admin/Stats on a phone, Build tables on a phone (T307, T308, T310, T311).

**Independent Test**: at 320 px open each of the eight form pages and Build tables and finish the main task.

### Tests for User Story 3

- [ ] T042 [P] [US3] Tests: each of Policies, Club settings, My account, Notifications, Admin Theme, Email, Backups, Series shows the `SaveBar` visible without scrolling at 390 px and keeps no page-own save button, in `tests/E2E/PoliciesBoardTests.cs`, `AdminBoardsTests.cs`, `OrganiserBoardsTests.cs`, `ThemeJourneyTests.cs`, `BackupsJourneyTests.cs`, `NotificationsEmailTests.cs` (FR-307-1).
- [ ] T043 [P] [US3] Tests: `TargetSizeTests` for My notifications (controls at least 24 px, switches 44 px); `HelpTests` for "tap" wording, each note once; `StatsPageTests` no sideways scroll at 320 px, inactive Stats panels empty and `hidden` while `AccessibilityTests` stays green (FR-308-1 to 3, FR-310-3, FR-101-7).
- [ ] T044 [P] [US3] E2E tests: Dashboard next action first with Copy reminder beside it; Admin selector under 768 px (FR-310-1, FR-310-2).
- [-] T045 [P] [US3] E2E tests in `tests/E2E/BuildTablesBoardTests.cs`, `BuildTablesPreviewTests.cs`, `TeachAnswerJourneyTests.cs`, `SeatingJourneyTests.cs`, `TablePlayersToolTests.cs`: at most 4 screens at 390 px, ranked "Seat at…", Undo, unseated tray first 25 with "Show all", Voters by game teach answers and "Needs a teach", and the raw `@if (blocked)` text absent from Games by points (FR-311-1 to 3). (Removed 2026-12-19: not built in #101.)

### Implementation for User Story 3

- [ ] T046 [P] [US3] Swap each page's own save buttons for `SaveBar`: `Web/Pages/Me/MyAccount.razor`, `Web/Pages/Organiser/ClubSettings.razor`, `Web/Pages/Admin/Theme.razor`, `src/Membership/GameKnights.Membership.Razor/Pages/Admin/Backups.razor`, `src/Notifications/GameKnights.Notifications.Razor/Pages/Admin/EmailSetup.razor`, `src/GameNights/GameKnights.GameNights.Razor/Pages/Organiser/Series.razor`; Policies and Notifications pages (locate under `src/**/Pages/`). Re-wire each save handler; no API or MCP change (FR-307-2 holds, exemption in `docs/archive/001-first-slice/tasks.md` line 858). Depends on T006.
- [ ] T047 [P] [US3] Quick wins: fix 320 px overflow on `src/Stats/GameKnights.Stats.Razor/Pages/Stats.razor` and the nights list; My notifications targets 24 px and switches 44 px; reword "tap or hover" help to "tap", each note once; changes in `Web/wwwroot/app.css`, the pages and their help text (FR-308-1 to 3).
- [ ] T048 [P] [US3] Dashboard next action first with Copy reminder beside it, in `Web/Pages/Organiser/Dashboard.razor` (board S3; FR-310-1).
- [ ] T049 [P] [US3] Admin side menu becomes a labelled "Admin page" select under 768 px (find the Admin menu under `Web/Shared/MainLayout.razor` or `Web/Pages/Admin/`; FR-310-2).
- [-] T050 [US3] Stats: only the active tab fetches and renders rows; the other two `role=tabpanel` stay as empty elements with `hidden` so every `aria-controls` target exists, in `src/Stats/GameKnights.Stats.Razor/Pages/Stats.razor` (FR-310-3, FR-101-7, research R-9). (Removed 2026-12-19: not built in #101.)
- [-] T051 [US3] Build tables to board 16c in `src/Seating/GameKnights.Seating.Razor/Pages/Organiser/BuildTables.razor`: top bar, status line, one-line tables, person `BottomSheet`, table menu, docked tray of first 25 with "Show all", ranked "Seat at…" from the returned scores, Undo, Tools; desktop gains ranked "Seat at…", status line and Undo (FR-311-1, FR-101-2). Depends on T004, T007. (Removed 2026-12-19: not built in #101.)
- [-] T052 [US3] Voters by game shows teach answers and a "Needs a teach" count; if T002 found a missing field, add it to `Api/Screens/SeatingScreen.cs`, `Client/`, `get_build_tables` and `get_table_analyses` in the same commit with its parity entry (FR-311-2). Remove the raw `@if (blocked)` text from Games by points (FR-311-3). Same file as T051; do after it. (Removed 2026-12-19: not built in #101.)
- [ ] T053 [US3] Update `HelpTests`, `docs/specs/` pages, `src/Hosts`, `src/Seating`, `src/Stats`, `src/Membership`, `src/Notifications` READMEs and the approval register for boards S1, S3, 16c.
- [ ] T054 [US3] Ask the manager to deploy; hand-check on phone and desktop, both themes: eight Save bars, Dashboard, Admin selector, Stats tabs, Build tables seat then Undo.

**Checkpoint**: US3 works on its own.

---

## Phase 6: User Story 4 - Regressions fail a test (P2)

**Goal**: the guard fails when any page slips (T315). Build it right after Phase 2 (FR-101-8 step 1), then tighten as riders land.

**Independent Test**: widen one page deliberately; the guard fails. Open a page that errors; the guard fails.

- [X] T055 [US4] Add `tests/E2E/ResponsiveGuardTests.cs` reusing the `AccessibilityTests` page lists: open every page at 320x568, 390x844 and 1280x800 on the seeded club; wait for network idle and the page's loaded marker; fail on `scrollWidth > clientWidth`, on an empty page or an error notice, and on a phone page taller than its budget (night page, Members, Build tables 4 screens; others 6) (FR-315-1, FR-101-1, research R-7).
- [X] T056 [US4] Add the large seed (120 attendees, 60-character game titles, 40-character names) and run the overflow check on it for the night page and Build tables (FR-101-1, FR-101-2). Depends on T055.
- [X] T057 [US4] Prove the guard fails: a test case that widens one page and one that serves an empty page, both asserted to fail (FR-101-1 check). Depends on T055.
- [ ] T058 [US4] In `ResponsiveGuardTests`, keep one named list of pages still over budget; each rider in Phases 3 to 5 removes its pages from that list in its own commit; the list is empty before the item is done. Nothing is silently skipped (AGENTS.md: find it, fix it).

**Checkpoint**: guard green on every listed page at all three widths.

---

## Phase 7: Polish and cross-cutting

- [ ] T059 Run `/speckit-analyze` over spec, plan and tasks; fix every finding in this item.
- [ ] T060 Run the full suite: `./Build.ps1` and `./Build.ps1 -Target EndToEnd`; `ParityTests`, `HelpTests`, `AccessibilityTests`, `TargetSizeTests`, `ResponsiveGuardTests`, and the Screaming, Hexagonal and Modular Monolith architecture tests all pass (SC-007).
- [ ] T061 [P] Reconcile `docs/specs/` (spec, systems, lexicon, architecture notes), the root `README.md` and every changed `src/**/README.md`; fold what this item's spec decided into the matching `docs/specs/` pages, losing nothing (FR-901).
- [ ] T062 Run `quickstart.md` by hand on the deployed site, phone and desktop, both themes, against SC-001 to SC-006; ask the manager to deploy first.

---

## Dependencies and order

- Phase 1 then Phase 2 (blocks everything). Guard (US4, T055 to T058) should go in right after Phase 2, before US1.
- Rider build order (FR-101-8): shared parts and guard (T004 to T009, US4, T046/T047) → US1 (T305/T313/T314) → Members (T306) → T309/T312 → T310 → T311.
- US1, US2 and US3 are independent once Phase 2 is in; US2's T039 needs T034 to T038; T020 needs T018 and T019; T052 follows T051.
- Polish last.

## Parallel examples

- Phase 2: T004, T005, T006, T008, T009 together; T007 after T004 and T005.
- US1 tests T010 to T015 together; then T016 → T017/T018 → T019 → T020, with T021 and T022 in parallel on different pages.
- US2: T034 to T038 together after T008; T026 to T030 together.
- US3: T046, T047, T048, T049 together; T050 alone; T051 → T052.

## Implementation strategy

- **MVP**: Phase 1, Phase 2, the guard (US4), then US1. That delivers the night page, nights list and join (the busiest page).
- **Then** US2, US3 one rider at a time. A rider that cannot finish goes to Martin and does not hold the others (FR-101-8).

## Counts

- Total 69 tasks. Setup 3; Foundational 6; US1 16; US2 16; US3 13; US4 4; Polish 4; found in the build 7 (T063 to T069).

## Found in the build

- [X] T063 Move `BottomSheet` (with `BottomSheet.razor.js`), `SaveBar`, `CompactList` (with `CompactListQuery`) and `RememberedChoice` from `GameKnights.Web/Shared` to the new Razor class library `src/Hosts/GameKnights.Screens` (namespace `GameKnights.Screens`, references only `GameKnights.Api.Client`); `GameKnights.Web` and every `.Razor` project reference it; `BoundaryTests` and `docs/specs/architecture.md` say front ends reference only Contracts, the SharedKernel, the API client and Screens; `BoundaryTests`, `ArchitectureStyleTests` and `SharedComponentsTests` pass (FR-101-9).
- [x] T064 [US4] The past night (`/past-nights/{past}`) uses `CompactList` for its tables and people and comes within the 6-screen phone budget; remove it from `ResponsiveGuardTests`' `StillOverBudget` list (FR-101-10). (Revised by FR-101-10: built to the Past night board, 8.3 screens; it stays on StillOverBudget as a named board conflict.)
- [x] T065 [US4] The print page (`/organiser/nights/{id}/print`) keeps its printed layout but folds each table's seats on a phone screen and comes within the 6-screen phone budget; remove it from `ResponsiveGuardTests`' `StillOverBudget` list (FR-101-10). (Done in 9063d4bd: 3.4 screens at 390 px, off StillOverBudget.)
- [X] T066 [US1] Board 1d on Democracy nights in `GameNightPage.razor` (FR-101-11): "Your ranking" with one place per MaxRanks, "Games on offer" with "Show Not for me (n)" (hidden by default, remembered per browser), Pick / OK / Not for me on each card, ↑ ↓ ✕, a full ranking disabling Pick with the board's line, a ranked name jumping to its card; the ranking replaces the picks bar; on desktop it sits in the right column above Who's coming. `OpenLinkView.Mode` carries the night's mode; `get_my_picks` returns `mode`, `places` and `placesEmpty`; tests in `tests/E2E/NightPageRanksTests.cs` and `McpJourneyTests`.
- [X] T067 [US1] Remembered marks (FR-101-12): Selection `RememberedMarks` (person, game, mark, when) with its migration; "OK from last time" on the card; `get_my_picks` and the picks read return remembered marks for games with no mark on the night; unit, API and MCP tests.
- [X] T068 [US1] Merging a name into an account (FR-006a) moves its remembered marks to the account in `RepointMergedSelection`, keeping the later mark of a clash, and `UndoMergedSelection` puts them all back; `tests/Integration/MergeUndoTests.cs`.
- [X] T069 [US1] Board 1d desktop frame at 1280 in `GameNightPage.razor` and `app.css`: columns 1.45fr/1fr, the filters as one line of chips (`GameFinder Inline`), compact cards with their choices on one line ("who" opens the card), and "Who's coming (n) · anyone can edit" as a Name and Picks table.
