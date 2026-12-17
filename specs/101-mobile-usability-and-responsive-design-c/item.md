---
purpose: A person on a phone can use every main page without long scrolling, sideways scrolling, unreachable buttons or controls too small to tap, built to the nine approved designs (boards 1c, 10b, S1, S2, S3, 16c, S4, 17c, 17d) plus the two no-design fixes, with tests that fail if a page regresses.
paths:
  - src/Hosts/GameKnights.Web/wwwroot/app.css
  - src/Hosts/GameKnights.Web/Pages/**
  - src/Hosts/GameKnights.Web/Shared/**
  - src/Hosts/GameKnights.Web/GameKnights.Web.csproj
  - src/Hosts/GameKnights.Screens/**
  - src/*/GameKnights.*.Razor/*.csproj
  - src/*/*/*/GameKnights.*.Razor/*.csproj
  - GameKnights.slnx
  - docs/specs/architecture.md
  - src/Hosts/GameKnights.Api/**
  - src/Hosts/GameKnights.Api.Client/**
  - src/Hosts/GameKnights.Mcp/**
  - src/GameNights/**
  - src/Library/**
  - src/Membership/**
  - src/Notifications/**
  - src/People/**
  - src/Seating/**
  - src/Selection/**
  - src/Stats/**
  - tests/**
  - docs/specs/**
  - docs/design-canvas/README.md
  - specs/101-mobile-usability-and-responsive-design-c/**
---

# #101 Mobile Usability and Responsive Design Changes

Run: 8a1dbb13

## Sources read
- GitHub issue #101 (title, body, no comments): the 2026-12-16 audit (seeded club, night of 43 people, 275 name-only members, measured at 320, 390, 768, 1366, 1920 px), the nine approved boards with their commits, build tasks T305 to T315 and the B-01 to B-16 list. It is the item's brief.
- `docs/specs/lexicon.md`: terms used here are Picks, Name-only member, Organiser, System admin, Club link, Night control, Policy, Stats. The shared nkda-speckit lexicon is not in this checkout, so only the repo's lexicon was read. The issue says "Admin page", "save bar", "compact list" and "tap bar"; none is in the lexicon (see Q-5).
- `docs/specs/architecture.md`: every page is a client of `IClubApi`; the MCP server is the other client; `ParityTests` (each journey moment has an API operation, a page and a tool, or a reason), `HelpTests` (every page has plain-language help) and the boundary, Screaming, Hexagonal and Modular Monolith tests run on every commit. Composed screens live in `GameKnights.Api/Screens/`.
- `docs/specs/systems.md`: the systems and paths this touches: game-nights, selection, seating, library, people, membership, notifications, stats, hosts.
- `docs/specs/rules.md` (via the #52 record): every reorder has buttons; organisers cannot open or change another member's settings.
- `AGENTS.md`: no page is built until Martin approves its design; parity on every commit; a change to `docs/` reconciles the spec and READMEs; no issue is filed without Martin; a finding is fixed inside the item.
- `specs/52-pages-fail-wcag-2-2-aa-checks-and-phone/item.md`: #52 built the Picks (R01), System admins (R02), Dashboard (R03), Channels (R05), Policies (R09) and Stats (R19) designs and removed `KnownProductBugs`. #101 changes some of the same pages again.
- `docs/archive/001-first-slice/tasks.md`: T305 to T315 are already named there (the Parity exemption for T307 at line 858; J03 lists T314 with `suggest_names`). The design files exist under `docs/design-canvas/options/` for all nine boards. No code for them exists (a search of `src/` for `suggestedAccountId`, `suggest_names` and a save bar found nothing).

## Scope
- In (layout and behaviour, each built to its approved board, on phone and desktop, both themes):
  - T305 Night page (1c): "I'm coming" in the hero, a Games / Who's coming switch on a phone, compact game rows with 1st/2nd/3rd, a "who" expansion, a filter sheet, one-line people and picks bar, side by side on desktop.
  - T306 Members (10b): Accounts and Name-only tabs, search, All / New / Matches filters, one row per person, actions in a sheet, paging 25 or 50. New: `suggestedAccountId` on `GET /api/members` and `list_members`.
  - T307 Shared save bar (S1): one component in `GameKnights.Web`, used on Policies, Club settings, My account, Notifications, Admin Theme, Email, Backups and Series.
  - T308 Quick wins (no design): no sideways scroll at 320 px on Stats and the Nights list; My notifications controls at least 24 px, switches 44 px; "tap or hover" help, each note once.
  - T309 Shared compact list (S2): Audit trail, Collection, Past nights, Nights and series. New: search, filter, page and pageSize on those API and MCP list operations; past nights stops paging by ten.
  - T310 Organiser and admin on a phone (S3): Dashboard next action first with Copy reminder beside it; Admin side menu as an "Admin page" selector; Stats draws only the active tab.
  - T311 Build tables on a phone (16c): top bar, status line, one-line tables, person sheet, table menu, docked tray, ranked "Seat at…", Undo, Tools; teach answers and "Needs a teach" count in Voters by game; fix the raw `@if (blocked)` text in Games by points. Desktop gains the ranked Seat at…, status line and Undo.
  - T312 Game list filters (S4): Collection and Edit picks. New filters on `get_collection` and `list_offered_games`.
  - T313 "I'm coming" on the nights list (17c): no new operation (`register_for_night`, `list_upcoming_nights`).
  - T314 Join with one name field (17d). New: `suggest_names` (MCP) and `GET /n/{link}/people/suggest`; the nights view stops sending every known name.
  - T315 Responsive guard tests (no design): every page at 320, 390 and 1280 fails on sideways overflow and on a phone page taller than its budget (night page, Members, Build tables 4 screens; others 6).
  - Docs: `docs/specs/` pages and `src/` READMEs for each capability changed; the design canvas README approval register.
- Out:
  - Any design the issue has not marked approved. "Build tables" inside board S3 (B-08) is "not approved" there, but the issue says board 16c covers it (approved, v2); the row is read that way (Q-3).
  - New pages or journey moments beyond those listed; the Dashboard "Message attendees" (R04), R05's name-only Notifications page and browser list, and R01's multi-select dismissal, all left out by #52.
  - Desktop redesign beyond what each board shows (S3 says "desktop unchanged, layout only").
  - Axe and WCAG fixes already built by #52; this item must keep `AccessibilityTests` passing and does not re-open it.

## Rubber duck
The audit found the phone experience is long and heavy: the night page is 21.8 screens tall, Members 41.7 with 827 small controls, two fixed bars take about a fifth of the screen, and some save buttons sit low and are not sticky. The issue says one cause: there is no compact list pattern, so every list is drawn whole. The fix is a set of nine approved designs, built as eleven build tasks, plus a guard test so it cannot slide back. In the order the issue lists them, each task is a layout change except T306, T309, T312 and T314, which add search, filter, page and suggest operations to the API and MCP.

Gaps the explaining showed:
- **Size.** Eleven build tasks touching nearly every capability is far more than one worker can deliver and check on the deployed site. The issue itself calls T305 to T315 separate tasks. The item says "one spec per item" (AGENTS.md); whether this is one item or an umbrella that the board splits is Martin's decision (Q-1).
- **Overlap with #52.** #52 renders all three Stats tabs' panels with `hidden`, so every `aria-controls` id exists. T310 says Stats "draws only the active tab", which would bring back the `aria-valid-attr-value` failure #52 fixed. #52 also built R01 (Picks), R02 (System admins), R03 (Dashboard) and R05 (Notifications), and T307, T309, T310 and T312 re-do parts of them. Whether #52 is merged before this starts, and how T310 keeps tab and panel association, is not stated (Q-2).
- **Designs and the issue disagree.** Board S3 reads "Dashboard, Admin, Stats approved … Build tables not approved" while board 16c (Build tables on a phone) is "Approved (v2)". The reading in Scope is mine, not the issue's (Q-3).
- **T308 and T315 have no design.** They are layout-and-test fixes with a "no new design" note. The sizes in T308 (24 px, 44 px switches) come from WCAG 2.5.8 and a touch target norm, but Constitution XIII says no page changes in design before approval, and the issue says "each layout item needs Martin's design approval". Whether a commit named in the issue (ebf7421, 95f2dc9) stands as approval is unsaid (Q-4).
- **Budgets.** "Taller than its budget (4 or 6 screens)" is measured on the seeded club only; the guard test must say what data it runs on and which pages it covers. The count of pages (36 signed-in, 8 public in `AccessibilityTests`) is the likely list but is not named.
- **New API and MCP work needs parity.** T306, T309, T312 and T314 each add operations and tools, with `ParityTests` entries; T307 and T313 add none (the T307 exemption is recorded). A new operation names new permanent names (below).
- **"Tap bar" and similar terms** are used in the issue but not in the lexicon (Q-5).
- **Memory and live behaviour** are not described: "remembered per browser" (switch, filters) needs a stated place to store it (local storage is not mentioned) and what happens for the club link attendee.

## Intent and outcome
Today, on a phone, the night page is 21.8 screens tall and the games you vote on start 6,355 px down, Members is 41.7 screens, key buttons are out of thumb reach, two fixed bars cost 19% of the screen, and Stats and the Nights list scroll sideways. Afterwards a member can open the night, say they are coming and pick games within a screen or two; an organiser can find and act on a member by search; every form has one visible Save; long lists show 25 at a time with search. Hypothesis: one compact list pattern and a shared save bar remove most of the length and the small targets, so the same components cure many pages. Signal: the T315 guard tests pass at 320, 390 and 1280 px (no sideways overflow, no page over its screen budget) and a hand check on the deployed site on a phone and a desktop shows each audit figure met.

## Vertical slice
One step cannot be a customer's whole result here; the order follows what must exist first. Steps 2 to 8 each stand alone once Step 1 is in.

### Step 1: Shared parts and the safety net exist
- Shows: Policies, Club settings, My account, Notifications, Admin Theme, Email, Backups and Series (save bar S1, T307); the Stats and Nights list pages at 320 px and My notifications (T308); all pages in the guard tests (T315).
- Screen: shared save bar and compact list components in `GameKnights.Web`; the quick fixes; the guard tests.
- API: not needed: nothing in the API changes for T307, T308 or T315.
- MCP: not needed: journey moments unchanged.
- Data: not needed: stored data unchanged.

### Step 2: A member can say "I'm coming" and pick games on a phone in a screen or two
- Shows: the night page, the nights list, the join name (T305, T313, T314).
- Screen: boards 1c, 1d (Democracy nights), 17c, 17d.
- API: T314 adds `GET /n/{link}/people/suggest`; T305 uses `set_my_picks`, and the picks read returns remembered marks (FR-101-12); T313 uses existing operations.
- MCP: T314 adds `suggest_names`; `get_my_picks` returns remembered marks.
- Data: Selection stores each member's last OK or Not for me mark per game in `RememberedMarks` (FR-101-12).

### Step 3: An organiser finds and acts on a member by search
- Shows: Members (T306).
- Screen: board 10b.
- API: `GET /api/members` returns `suggestedAccountId` for each name-only member.
- MCP: `list_members` returns `suggestedAccountId`.
- Data: not needed: computed on read by Membership (same full name, or same first name and surname initial).

### Step 4: Long lists are searched and shown 25 at a time
- Shows: Audit trail, Collection, Past nights, Nights and series (T309); Collection and Edit picks filters (T312).
- Screen: boards S2 and S4.
- API: search, filter, page and pageSize on the list operations; the Collection and picks filters.
- MCP: the same parameters on `get_collection`, `list_offered_games` and the list tools.
- Data: not needed: indexes only if a measurement needs them.

### Step 5: An organiser runs the Dashboard, Admin and Stats from a phone
- Shows: Dashboard, Admin pages, Stats (T310).
- Screen: board S3 (without Build tables).
- API: not needed: layout only, the pages call the same operations.
- MCP: not needed: journey moments unchanged.
- Data: not needed: stored data unchanged.

### Step 6: An organiser builds tables on a phone
- Shows: Build tables, Voters by game, Games by points (T311).
- Screen: board 16c.
- API: not needed: the teach answers are already returned by the Seating and Selection screens in `GameKnights.Api/Screens/`; the page shows them (Q-6).
- MCP: not needed: `get_build_tables` and `get_table_analyses` already carry the same data.
- Data: not needed: stored data unchanged.

## Permanent names
Names this item will create; the spec confirms each.
- `suggestedAccountId`: a field on `GET /api/members` and `list_members` responses; the account a name-only member probably is.
- `suggest_names`: MCP tool, and `GET /n/{link}/people/suggest`: club names that start like the typed text, with "last came".
- `search`, `filter`, `page`, `pageSize`: parameters on the list operations and tools of T309 and T312 (Audit trail, Collection, Past nights, Nights and series, `get_collection`, `list_offered_games`).
- New filter names on the game list: players, playing time, teaching, "hide what I've picked".
- Local-storage keys for the remembered Games / Who's coming switch and the remembered filters (Q-7).
- Component names `SaveBar` and `CompactList` in `GameKnights.Web`.
Each is a name later clients depend on, so each wants the spec's approval.

## Architecture check
- Constitution XIII (no design, no page): T308 and T315 have no board, and Build tables sits ambiguously on S3 and 16c; settle by Martin confirming both in writing before they are built (Q-3, Q-4).
- Constitution IX (parity): T306, T309, T312 and T314 each add an API operation and an MCP tool, and `ParityTests` entries must follow in the same commit; T307's exemption is recorded in the archive tasks (line 858); T313 needs none. Settled once each step's tasks list the pair.
- Constitution XII (WCAG 2.2 AA; a button for every drag; no colour or font named in a page): T310's "Stats draws only the active tab" would break the `aria-controls` fix #52 made; settle by keeping every `aria-controls` target present or emitting it only for the selected tab (Q-2). The 24 px and 44 px target sizes must pass `TargetSizeTests`.
- Constitution VI (help on every screen): T308 rewords the "tap or hover" notes and the new sheets and switches are screens; settle by every new view and the changed notes passing `HelpTests` and the help saying "tap".
- Constitution V and the Architecture Rules (boundaries): the new compact list and save bar are shared UI, so they belong in `GameKnights.Web`, not a capability's `.Razor` project; search and paging run in each owning capability's use case and endpoint, and Members' suggestion runs in Membership. The risk: `suggest_names` reads names owned by People and last-came dates owned by GameNights, so it must be composed in `GameKnights.Api/Screens/` from Contracts, not by one capability reading the other's tables. Settled once the plan names that.
- Constitution I (no harder than the sheet): "I'm coming" is one tap and the join is one field; no step is added. No finding.
- Constitution VIII (open votes, private reasons): the "who" expansion on a game row shows who picked it; settle by the spec stating that it shows only what the page shows today.
- AGENTS.md (docs reconciled; deployed check): each step changes `docs/specs/` pages and `src/` READMEs, and needs the hand check on the deployed site on a phone and a desktop before In review. Not a rule broken; recorded so each step budgets for it.
Settled:
- XIII: issue #101, approved by Martin, names T308 and T315 as no-new-design tasks with their commits, and board 16c (approved v2) is the Build tables approval, so S3 drops B-08. Martin accepted the WP as written on 2026-12-16 (Q-3, Q-4).
- IX: each step above names its API and MCP pair; `ParityTests` entries go in the same commit.
- XII: #52 is merged (#100); Stats keeps all three panels rendered and hidden, so every `aria-controls` target exists (Q-2).
Open findings: 0

## Principles check
- I No Harder Than the Sheet: holds (one tap to come, one join field).
- II Rules, Not AI: not affected.
- III Organisers Have the Final Say: not affected.
- IV Keep Data Small, Keep It Fixable: holds (no stored data added; remembered choices stay in the browser).
- V Named After the Club's Work: holds (new names use the club's words; lexicon terms settled in the spec).
- VI Help on Every Screen: holds (new views and changed notes pass `HelpTests`).
- VII Login Required Is Shown, Not Hidden: not affected.
- VIII Open Votes, Private Reasons: holds (the who expansion shows only what the page shows today).
- IX Parity: holds (pairs named per step).
- X Two Working Options at Every Extension Point: not affected.
- XI One Club per Deployment: not affected.
- XII Accessible on Phone and Desktop: holds (this is the item's purpose; `AccessibilityTests` and `TargetSizeTests` stay green).
- XIII No Design, No Page: holds (every layout task has an approved board, or is a no-design fix the approved issue names).
- XIV The App Carries the Workflow, Not the Conversation: not affected.
- XV Free and Open Source: not affected.

## End-to-end scenarios
- `tests/E2E/NightPageBoardTests.cs`, `SignedInComingTests.cs`, `NightHeroEstimateTests.cs`: the night page (T305) shows "I'm coming" in the hero and a member comes and picks games in a screen or two.
- `tests/E2E/PhoneWidthTests.cs`, `LayoutFrameTests.cs`: pages fit a phone width with no sideways scroll (T308, T315).
- `tests/E2E/TargetSizeTests.cs`, `AccessibilityTests.cs`: the 24 px and 44 px targets and the WCAG checks stay green on the changed pages and on Stats with all panels rendered (T308, T310).
- `tests/E2E/MembersBoardTests.cs`, `MembersFixesTests.cs`, `ClaimNameJourneyTests.cs`, `JoinAndMergeJourneyTests.cs`: Members search, tabs, filters, paging and `suggestedAccountId` (T306), and joining with one name field (T314).
- `tests/E2E/PoliciesBoardTests.cs`, `AdminBoardsTests.cs`, `OrganiserBoardsTests.cs`, `ThemeJourneyTests.cs`, `BackupsJourneyTests.cs`, `NotificationsEmailTests.cs`: the shared save bar on Policies, Club settings, Admin Theme, Email, Backups and Notifications (T307), and the Dashboard and Admin selector on a phone (T310).
- `tests/E2E/AuditJourneyTests.cs`, `CollectionJourneyTests.cs`, `CollectionMultiFilterJourneyTests.cs`, `HistoryPastNightsTests.cs`, `NightsAndSeriesBoardTests.cs`, `NightFinderFiltersJourneyTests.cs`: search, filter and 25-or-50 paging on the compact lists, and the game filters (T309, T312, T313).
- `tests/E2E/BuildTablesBoardTests.cs`, `BuildTablesPreviewTests.cs`, `TeachAnswerJourneyTests.cs`, `SeatingJourneyTests.cs`, `TablePlayersToolTests.cs`: building tables on a phone, with teach answers and the "Needs a teach" count (T311).
- `tests/E2E/StatsPageTests.cs`: Stats at 320 px with no sideways scroll and the active tab shown (T308, T310).
- `tests/E2E/McpJourneyTests.cs`, `McpDiscoveryTests.cs`: the new `suggest_names` tool and the new list parameters are found and work through MCP (T306, T309, T312, T314).

## Refactor assessment

Read against the code at this checkout (`src/Hosts/GameKnights.Web/Shared/` holds only `AppVersionText`, `AttendeeReturn`, `MainLayout`; no `SaveBar`, `CompactList` or `BottomSheet` exists yet).

Worth doing alongside (all inside the item's own work, none split off):
1. **Move save buttons into one `SaveBar` as each page is touched (T307).** Today `MyAccount.razor`, `ClubSettings.razor` and `Admin/Theme.razor` each carry their own save markup (16 matches of save/paging terms across the three), and Email, Backups, Policies, Notifications and Series carry theirs in capability `.Razor` projects. Buys: one place for the sticky bar, "Unsaved changes" and Discard, and the maintainer rule that no page keeps its own save button. Costs: each page's save handler is re-wired to the bar; done in the rider's own commit so the page tests stay green.
2. **Lift `PastNightsScreen` paging and search into the shared list contract (T309).** `PastNightsScreen.cs` already has `PageSize = 10`, `Skip/Take`, a `search` and a `person` filter and returns `total`, `page` and `hasMore`. Making that the pattern (page size 25 or 50, `total`, page clamped to the last valid page) for Audit, Collection and Series, rather than a second implementation per screen, buys one clamp and one response shape for API, MCP and `CompactList`. Costs: the existing 10-per-page constant and its callers (`PastNightsViews.cs`, `PastNights.razor`, `McpJourneyTests`) change with it.
3. **Pull the known-name list out of `OpenLinkScreen` as part of T314.** `OpenLinkScreen.ShownNames` is also used by `PastNightsScreen`; the nights view that sends every name is built from it. Keep `ShownNames` as is and add `NameSuggestScreen` beside it, removing only the full list from the nights view payload. Buys: the club's list stops going to link holders. Costs: `NightsListPage.razor`, `GameNightPage.razor` and `PicksPage.razor` stop reading it and use the suggestion field.
4. **Have `MembersScreen` take `tab`, `search`, `filter`, `page`, `pageSize` through the same list contract as item 2 (T306),** with the suggestion query in Membership, not in the screen.

Not worth doing: moving the screens out of `GameKnights.Api/Screens/`, splitting `OpenLinkScreen` or `MeScreen` further, renaming the Razor project pages, or restyling pages the boards do not cover. Each costs more than it buys here and the layout rider for the page does not need it.

No question to put to Martin: each choice above is settled by an existing rule (shared UI in `GameKnights.Web`; composed reads in `GameKnights.Api/Screens/`; fix it within the item).

Nothing in this section is open.

Design approved: "Approve both" (Martin, 2026-12-16; boards 1c, 10b, S1, S2, S3, 16c, S4, 17c, 17d at phone and desktop)

## Code check
Checked against main at 2845f78.
- FR-305-1 to FR-305-4 (night page 1c): not built; `Pages` night view has no hero "I'm coming" or Games / Who's coming switch.
- FR-306-1 (Members 10b): not built. FR-306-2 (`suggestedAccountId`): not built; a search of `src/` finds no `suggestedAccountId`.
- FR-307-1 (`SaveBar`): not built; `Shared/` has no `SaveBar`; each page keeps its own save buttons. FR-307-2: built (parity exemption recorded in `docs/archive/001-first-slice/tasks.md` line 858).
- FR-308-1 to FR-308-3 (quick wins): not built.
- FR-309-1 (`CompactList`): not built. FR-309-2: partly built: `PastNightsScreen.cs` has search, paging by ten and `total`; Audit trail, Collection, Nights and series have none.
- FR-310-1 to FR-310-3: not built (Stats panels rendered and hidden since #52; only-active-tab fetching not built).
- FR-311-1, FR-311-3: not built. FR-311-2: partly built: `SeatingScreen.cs` returns teach answers; Voters by game does not show them or a "Needs a teach" count.
- FR-312-1, FR-312-2: not built.
- FR-313-1: not built (`register_for_night` and `list_upcoming_nights` exist).
- FR-314-1, FR-314-2: not built; a search of `src/` finds no `suggest_names`; `OpenLinkScreen.ShownNames` still sends every name.
- FR-315-1: not built.
- FR-101-1 to FR-101-8: not built.
The spec covers only what is not built; FR-307-2 needs no work.
## Questions
- Q-1 Does #101 stay one item, or does Martin want it split so each step (or each build task T305 to T315) is its own backlog item with its own spec, worker and deploy check? Eleven tasks across nearly every capability is more than one worker can finish and verify by hand.
  Reviewed: refine worker, 2026-12-16
- Q-2 Is #52 merged before this item starts, and is the rule for Stats that all three panels stay rendered (hidden) so `aria-controls` ids exist, even though T310 says "draws only the active tab"? Either the panels are drawn and hidden, or `aria-controls` is only on the selected tab.
  Reviewed: refine worker, 2026-12-16
- Q-3 The issue lists Build tables under board S3 as "not approved" and under 16c as "Approved 2026-12-16 (v2), committed 88243f0". Is 16c the approval, and does S3 therefore drop B-08?
  Reviewed: refine worker, 2026-12-16
- Q-4 T308 (sizes and sideways scroll) and T315 (guard tests) have no board. Are the commits named in the issue (ebf7421, 95f2dc9) your approval, or does either need a design shown first?
  Reviewed: refine worker, 2026-12-16
- Q-5 The issue uses "tab bar", "picks bar", "save bar", "compact list", "Admin page" selector and "sheet". Which are terms for the lexicon, and what does "sheet" mean in it (the bottom sheet for filters and actions)?
  Reviewed: refine worker, 2026-12-16
- Q-6 For T311, "teach answers and Needs a teach count in Voters by game (missing today)": does an existing API operation and MCP tool already carry them, or does this add fields to one?
  Reviewed: refine worker, 2026-12-16
- Q-7 "Remembered per browser" for the Games / Who's coming switch and the filters: is browser local storage the intended place, and does it apply to a club link attendee too?
  Reviewed: refine worker, 2026-12-16

## API story

How a client uses this item through the API. Only four riders change an operation (T306, T309, T312, T314); the rest are layout and use existing operations. Every change below is optional-parameter or additive-field, so no existing caller loses data (FR-101-6). Each new operation or parameter has its MCP tool in the same commit, with a `ParityTests` entry (Constitution IX).

### Endpoints that change or are added

| Rider | Operation | Change | MCP tool |
|---|---|---|---|
| T306 | `GET /api/members` | Each name-only member gains `suggestedAccountId` (id or null). | `list_members` |
| T309 | List operations for Audit trail, Collection, Past nights, Nights and series | New optional `search`, `filter`, `page`, `pageSize`; the response gains `total`. | the matching list tools, `get_collection` |
| T312 | `get_collection` and `list_offered_games` (and their API operations) | New optional filters: players, playing time, teaching, "hide what I've picked". | `get_collection`, `list_offered_games` |
| T314 | `GET /api/n/{link}/people/suggest?q=` | New. Club names that start like `q`. | `suggest_names` |

### Requests, responses and errors

- **`GET /api/members`**: request unchanged. Response: each name-only member carries `suggestedAccountId`. It is set only when exactly one account has the same full name, or the same first name and surname initial; with none or two or more matches it is null. It is a suggestion; nothing merges (FR-101-5). Stays under 500 ms for 300 name-only members. Errors unchanged (401, 403 for a non-organiser).
- **List operations (T309, T312)**: all new parameters are optional. With none given the operation returns what it does today; the pages send `pageSize=25` (50 on request). `page` is 1-based; a page past the end returns the last valid page. A paged response carries `total`. `search` is a text match on the list's own columns; `filter` is the list's named filter. Exports are not paged. Errors: 400 for a non-numeric `page` or `pageSize`, or a `pageSize` that is not 25 or 50 (the plan names the upper bound if more sizes are needed).
- **`GET /api/n/{link}/people/suggest?q=`**: reached with the club link only, no account. `q` must be at least 2 letters, otherwise 400. Returns at most 8 entries, each with the person's id, name and a `cameBefore` flag, never a date. A person who asked to be hidden is not returned. Rate limited to 20 requests a minute per link and caller, then 429 with a retry-after. Unknown or withdrawn link: 404. The exact JSON names are fixed in the plan's contracts. Composed in `GameKnights.Api/Screens/` from People and GameNights Contracts, not by one capability reading the other's tables.
- **Nights view (T314)**: the nights view payload no longer holds the full list of known names (FR-314-2).
- **No change**: T305, T307, T308, T310, T311, T313, T315 add no operation. T305 uses `set_my_picks`; T311 reads the teach answers already returned by `get_build_tables` and `get_table_analyses`; T313 uses `register_for_night` and `list_upcoming_nights`.

### Worked example

A guest holding a club link types a name to join a night, and an organiser then reviews the Matches filter.

1. Guest types "Jo" in the join field:
   `GET /api/n/abc123/people/suggest?q=Jo` returns 200 with
   `[{ "id": "p-17", "name": "Jo Marsh", "cameBefore": true }, { "id": "p-42", "name": "Joan Lee", "cameBefore": false }]`.
   One letter ("J") returns 400. A 21st request in a minute returns 429.
2. Guest taps "Jo Marsh"; the page calls the existing `register_for_night` with `p-17`.
3. Organiser opens Members, Name-only tab, Matches filter: `GET /api/members?page=1&pageSize=25` returns each name-only member with `suggestedAccountId`, for example `"suggestedAccountId": "a-9"` for "John Smith" when one account "John Smith" exists, and `null` when "John Smith" and "John Sanders" both match "John S". The organiser confirms with the existing merge action.
4. Organiser searches the Audit trail: `GET` on the audit list with `search=policy&page=1&pageSize=25` returns 25 rows and `total`; `page=99` returns the last page.

Nothing in this section is open.

## MCP story

How an agent uses this item through the MCP tools. One tool is added (`suggest_names`); six existing tools gain optional arguments or a response field. Every other task (T305, T307, T308, T310, T311, T313, T315) is layout or tests, so it has no new MCP surface: T305 and T313 already use `set_my_picks`, `register_for_night` and `list_upcoming_nights`, and T311 reads the teach answers already returned by `get_build_tables` and `get_table_analyses`. Each tool change lands in the same commit as its API operation and its `ParityTests` entry (Constitution IX). All new arguments are optional; with none, a tool answers as it does today.

| Rider | MCP tool | Takes | Returns |
|---|---|---|---|
| T314 | `suggest_names` (new) | `link` (club link), `q` (at least 2 letters) | Up to 8 `{ id, name, cameBefore }`; never a date. Error `suggest-too-short` under 2 letters; `suggest-rate-limited` over 20 a minute per link and caller; unknown or withdrawn link is not found. |
| T306 | `list_members` | adds `tab` (accounts or name-only), `search`, `filter` (all, new, matches), `page`, `pageSize` | Each name-only member gains `suggestedAccountId` (id or null). Suggestion only; nothing merges. |
| T309 | `get_audit_log`, `list_past_nights`, `list_series`, `list_upcoming_nights` | add `search`, `filter`, `page`, `pageSize` | Same rows as today, plus `total`. |
| T309, T312 | `get_collection` | adds `search`, `page`, `pageSize`, `players`, `playTime`, `teaching`, `hidePicked` | Games plus `total`. |
| T312 | `list_offered_games` | adds `players`, `playTime`, `teaching`, `hidePicked` | The same offered games, filtered. |

Rules an agent can rely on: `page` is 1-based and a page past the end returns the last valid page; `pageSize` is 25 or 50, anything else is an error; an export tool is never paged. `suggest_names` needs only the club link, no account, and never returns a person who asked to be hidden.

### Worked example

An agent helps a guest join a night and then helps an organiser tidy Members.

1. Guest gives the club link `abc123` and the name "Jo". The agent calls `suggest_names(link="abc123", q="Jo")` and gets `[{ "id": "p-17", "name": "Jo Marsh", "cameBefore": true }, { "id": "p-42", "name": "Joan Lee", "cameBefore": false }]`. Calling it with `q="J"` returns `suggest-too-short`.
2. Guest says they are Jo Marsh. The agent calls the existing `register_for_night` with person `p-17`.
3. The organiser asks who might be the same person. The agent calls `list_members(tab="name-only", filter="matches", page=1, pageSize=25)`. The row for "John Smith" has `"suggestedAccountId": "a-9"` because one account "John Smith" exists; the row for another "John S" has `null` because two accounts match. The agent tells the organiser, and merges only if the organiser says so, using the existing merge tool.
4. The organiser asks for policy changes. The agent calls `get_audit_log(search="policy", page=1, pageSize=25)` and gets 25 rows and `total`; `page=99` returns the last page.

Nothing in this section is open.

## Personas

Roles are the club's own (lexicon: Organiser, System admin, Club link, Name-only member). Each persona is read against the spec's six steps and the riders T305 to T315.

### Member on a phone (account holder)
- **Who**: a club member with an account, usually on a phone, often on the way to the night.
- **Trying to do**: open the night, say "I'm coming", set 1st/2nd/3rd picks, see who else is coming, and join from the nights list.
- **What this means**: the night page drops from 21.8 screens to at most 4; "I'm coming" is in the hero and on the nights list (one tap); games start in the first screen or two; the Games / Who's coming switch and filters are remembered in the browser. Save on My account and My notifications is one visible bar; My notifications controls are 24 px and switches 44 px. The "who" expansion shows only what the page shows today.

### Club-link attendee (no account, name only)
- **Who**: someone holding a club link, with no account, maybe a first-time visitor on a shared phone.
- **Trying to do**: join a night by typing their name, then pick games.
- **What this means**: one name field with suggestions (2 letters or more, up to 8, "came before" only, never a date, hidden people never shown); one tap joins. The nights view no longer sends every known name, so the club's list is no longer handed to anyone with the link. Remembered choices live only in that browser; blocked storage shows the default view.

### Organiser
- **Who**: a person running nights and members, often on a phone at the venue.
- **Trying to do**: find a member and act on them, tidy name-only members, read the Dashboard's next action, find past nights and series, edit picks and games, and build tables during the night.
- **What this means**: Members has tabs, search, All / New / Matches filters, one row per person, actions in a sheet, 25 or 50 a page (was 41.7 screens); `suggestedAccountId` points at the probable account but never merges, the organiser confirms with the existing merge. Dashboard shows the next action first with Copy reminder beside it. Compact lists with search and paging on Audit trail, Collection, Past nights, Nights and series. Build tables on a phone: status line, one-line tables, person sheet, ranked "Seat at…", Undo, and "Needs a teach" in Voters by game. Policies, Club settings and Series save from one bar. Organisers still cannot open another member's settings.

### System admin
- **Who**: the person who runs the deployment (theme, email, backups, system admins).
- **Trying to do**: change Theme, Email, Backups and other Admin pages from a phone.
- **What this means**: the Admin side menu becomes an "Admin page" selector; Theme, Email and Backups share the one Save bar; Stats fits 320 px with no sideways scroll and draws only the active tab.

### Assistive-technology and keyboard user (any role)
- **Who**: a member or organiser using a screen reader, keyboard or switch control, on phone or desktop.
- **Trying to do**: do everything above without sight or a mouse.
- **What this means**: what #52 fixed must stay fixed: Stats keeps all three panels with `aria-controls` targets present, inactive ones empty and hidden; new sheets, switches and the save bar pass `AccessibilityTests`, `TargetSizeTests` and `HelpTests`; every reorder keeps its buttons; help says "tap".

### AI agent using MCP (for a member, organiser or guest)
- **Who**: an assistant acting for a person through the MCP tools.
- **Trying to do**: do the same journeys by tool: suggest names for a guest, find members and suggested matches, search and page long lists, filter games.
- **What this means**: `suggest_names` is new; `list_members`, `get_audit_log`, `list_past_nights`, `list_series`, `list_upcoming_nights`, `get_collection` and `list_offered_games` gain optional `search`, `filter`, `page`, `pageSize` and game filters, with `total` in the response. With no arguments a tool answers as today, so no agent loses data. Parity holds in every commit.

### Maintainer (agent or developer in this repo)
- **Who**: whoever changes these pages next, including other groups hosting their own copies of this public repo.
- **Trying to do**: change a page without breaking the phone layout.
- **What this means**: T315's guard tests (320, 390, 1280 px; budgets 4 and 6 screens, empty-page and error fail) catch a regression; `SaveBar` and `CompactList` are the shared parts to reuse, so no page keeps its own save button or its own list paging.

#Design approved: "Approve both" (Martin, 2026-12-16; boards 1c, 10b, S1, S2, S3, 16c, S4, 17c, 17d at phone and desktop)

## Code check
Checked against main at 2845f78.
- FR-305-1 to FR-305-4 (night page 1c): not built; `Pages` night view has no hero "I'm coming" or Games / Who's coming switch.
- FR-306-1 (Members 10b): not built. FR-306-2 (`suggestedAccountId`): not built; a search of `src/` finds no `suggestedAccountId`.
- FR-307-1 (`SaveBar`): not built; `Shared/` has no `SaveBar`; each page keeps its own save buttons. FR-307-2: built (parity exemption recorded in `docs/archive/001-first-slice/tasks.md` line 858).
- FR-308-1 to FR-308-3 (quick wins): not built.
- FR-309-1 (`CompactList`): not built. FR-309-2: partly built: `PastNightsScreen.cs` has search, paging by ten and `total`; Audit trail, Collection, Nights and series have none.
- FR-310-1 to FR-310-3: not built (Stats panels rendered and hidden since #52; only-active-tab fetching not built).
- FR-311-1, FR-311-3: not built. FR-311-2: partly built: `SeatingScreen.cs` returns teach answers; Voters by game does not show them or a "Needs a teach" count.
- FR-312-1, FR-312-2: not built.
- FR-313-1: not built (`register_for_night` and `list_upcoming_nights` exist).
- FR-314-1, FR-314-2: not built; a search of `src/` finds no `suggest_names`; `OpenLinkScreen.ShownNames` still sends every name.
- FR-315-1: not built.
- FR-101-1 to FR-101-8: not built.
The spec covers only what is not built; FR-307-2 needs no work.
## Questions and decisions
No open question: each choice the personas raise (one item, #52 merged, 16c as the Build tables approval, no new design for T308 and T315, local storage for remembered choices) is already settled in Q-1 to Q-7 and the spec.

Nothing in this section is open.

## Spec

Working spec: `specs/101-mobile-usability-and-responsive-design-c/spec.md` (deleted once reconciled into docs/specs/).


## Red team

### Challenge: 101 Mobile Usability and Responsive Design Changes

Round 1. Spec: `specs/101-mobile-usability-and-responsive-design-c/spec.md`.

### F1 Screen budgets are measured on one seeded club, so they can pass while real clubs fail
The budgets (4 screens night page, Members, Build tables; 6 others) hold only for 43 people and 275 name-only members. A club with 120 people, a long game title or a long name can break the budget or force sideways scroll, and the guard still passes. Also "screen" is undefined: viewport height at 390 px wide is unstated (e.g. 844 vs 667 px), and dynamic browser bars change it.
Settles it: the spec states the viewport height used for "a screen", and the guard also runs on a larger seed (or long names/titles) for overflow.
Settled: yes

### F2 Paging and bounded rows hide the growth, but the night page and Build tables are not paged
Lists cap at 25, yet the night page "Who's coming" and Build tables rows grow with attendees and games. The 4-screen budget rests on the compact row height, not on a cap. Nothing says what happens at 100 attendees.
Settles it: the spec states how the night page and Build tables stay within budget as the night grows (collapse, "show more", cap), or limits the budget claim to the seeded size.
Settled: yes

### F3 "Remembered per browser" can restore a stale or wrong view
Local storage keeps the Games / Who's coming switch and filters. On a shared phone, after a different night, a different club link, or a filter that matches nothing, the saved filter can show an empty page that looks broken, with no obvious way out. Storage may also be blocked (private mode) and the spec does not say what then.
Settles it: the spec says the key is scoped per night or link, that a filter that hides everything shows how to clear it, and that blocked storage falls back to the default view.
Settled: yes

### F4 `suggest_names` on a public link can leak the club's member list
`GET /n/{link}/people/suggest` is reached with only a club link. Typing one letter returns names plus "last came" for anyone. This replaces sending every name, but it still lets anyone holding the link enumerate members and their attendance by trying prefixes. It also bears on Constitution VIII/IV (privacy). The spec has no minimum prefix length, result cap, rate limit, or statement of what a name-only or opted-out person shows.
Settles it: the spec sets a minimum prefix, a result cap, rate limiting, and whether "last came" is shown to a link holder at all.
Settled: yes

### F5 `suggestedAccountId` auto-matching can point at the wrong person
"Same full name, or same first name and surname initial" will match two different people (John Smith / John Sanders). Computed on every read of up to hundreds of name-only members, it may also cost time. The spec does not say it only suggests and an organiser confirms, nor how ties (two accounts match) resolve, nor that it never merges.
Settles it: the spec says it is a suggestion only, names the tie rule (none, or a list), and the cost bound for 275+ members.
Settled: yes

### F6 Changing search/filter/page parameters on existing operations may break current clients
FR-309-2 and FR-312-2 add parameters to existing list operations and MCP tools, and "past nights no longer pages by ten". Existing callers (the pages, MCP clients, tests) that relied on the old default page size or full list now get 25 and may silently see truncated data (e.g. export, audit trail). The spec says "returns the last valid page" for past the end but not what the default and response shape are (total count, has-more).
Settles it: the spec states defaults, whether the response carries a total, and that no existing caller loses data it needs.
Settled: yes

### F7 Stats "draws only the active tab" contradicts "keeps all three panels present"
FR-310-3 asks for both. Hidden-but-present panels still cost render and can still be reached by assistive tech if the hidden mechanism is wrong. If the intent is performance, hidden panels do not deliver it.
Settles it: the spec says what "draws" means (no data fetch? no DOM content?) and the check proves the hidden panels are removed from the accessibility tree while their `aria-controls` target exists.
Settled: yes

### F8 Eleven tasks in one item is the largest risk, and the spec accepts it
One item means one worker, one deploy check, and one failure blocks all eleven. The riders are independent (T307 shared bar, T313, T308 etc.), yet the spec gives no order, no partial-delivery rule, and no statement of which rider ships if one cannot be finished. Items cross nearly every capability, so a failing architecture or parity check on one rider holds the rest.
Settles it: the spec states the build order and that each rider is committed and checked on its own, so a failed rider does not block the others, or Martin confirms one-item acceptance despite this.
Settled: yes

### F9 Overflow and screen-height guard tests can be flaky or too lax
A test that measures page height and `scrollWidth` in a headless browser depends on fonts, async data and animation. A page measured before data loads reports a short height and passes. The spec does not say it waits for load or which seeded data is present.
Settles it: the spec says the guard waits for the page to settle and fails if the page is empty or errored, and shows the guard fails on a deliberate regression (FR-315-1 states this check; add the empty-page case).
Settled: yes

### F10 A simpler path exists for part of the outcome
Most of the length comes from lists drawn whole. A single shared `CompactList` with paging and a sticky Save bar would already cut the heights on many pages; the per-page redesigns (night page switch, Build tables sheet, tray) are the expensive part. The spec does not say which riders are needed to reach the SC budgets, so a cheaper subset cannot be judged.
Settles it: the spec ties each budget in SC-002 to the riders that deliver it, or Martin accepts the full set as written.
Settled: yes

### Left for the operator

None.

Open findings: 0


