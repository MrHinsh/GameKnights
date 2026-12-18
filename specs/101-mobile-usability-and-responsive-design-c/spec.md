# Feature Specification: Mobile Usability and Responsive Design Changes

**Feature Branch**: `101-mobile-usability-and-responsive-design-c`

**Created**: 2026-12-16

**Status**: Draft

**Input**: User description: "#101 Mobile Usability and Responsive Design Changes". The brief is GitHub issue #101 and `item.md` in this folder.

## Outcome

A person on a phone can use every main page without long scrolling, sideways scrolling, unreachable buttons or controls too small to tap, and a test fails if a page slips back.

## Size and boundaries

**Size**: large. Eleven build tasks (T305 to T315), each built to an approved board, on phone and desktop, in both themes. Martin accepted it as one item on 2026-12-16 (item.md, Q-1 to Q-4 settled). Each task is a rider below with its own checks and deployed hand check.

**Out of scope**:

- Any design not marked approved in issue #101. Build tables is built to board 16c (approved v2); board S3's "Build tables" row (B-08) is dropped.
- New pages or journey moments beyond those listed. Dashboard "Message attendees" (R04), the name-only Notifications page and browser list (R05) and multi-select dismissal on the Picks page (R01) stay out, as in #52.
- Desktop redesign beyond what each board shows (S3 is layout only, desktop unchanged).
- Accessibility fixes already built by #52. `AccessibilityTests` must stay green; this item does not re-open it.
- Filing issues or splitting findings off: a finding is fixed inside this item.

**Paths and areas touched**:

- `src/Hosts/GameKnights.Web/wwwroot/app.css`, `src/Hosts/GameKnights.Web/Pages/**`, `src/Hosts/GameKnights.Web/Shared/**` (shared `SaveBar` and `CompactList`)
- `src/Hosts/GameKnights.Api/**`, `src/Hosts/GameKnights.Api.Client/**`, `src/Hosts/GameKnights.Mcp/**` (new parameters, `suggestedAccountId`, `suggest_names`; composed screens in `GameKnights.Api/Screens/`)
- `src/GameNights/**`, `src/Library/**`, `src/Membership/**`, `src/Notifications/**`, `src/People/**`, `src/Seating/**`, `src/Selection/**`, `src/Stats/**`
- `tests/**` (guard, parity, help, accessibility, target-size tests)
- `docs/specs/**`, `docs/design-canvas/README.md` (approval register), the `src/` READMEs of each changed capability, and this folder.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Members come and pick games within two screens (Priority: P1)

A member opens the night on a phone, says they are coming, and picks games without scrolling thousands of pixels. Covers riders T305, T313, T314.

**Why this priority**: the night page is the page everyone uses; today it is 21.8 screens tall and the games start 6,355 px down.

**Independent Test**: open the night page on a 390 px phone with the seeded club (43 people) and say "I'm coming", then set a pick.

**Acceptance Scenarios**:

- **Given** the seeded night on a phone, **When** I open it, **Then** "I'm coming" is in the first screen.
- **Given** a night, **When** I join with one name field, **Then** typing shows matching club names with "last came" and one tap joins.

### User Story 2 - Organisers find and act on a person by search (Priority: P1)

Covers T306, T309, T312.

**Independent Test**: on Members (275 name-only members), search a name and act on the row from the sheet.

**Acceptance Scenarios**:

- **Given** Members, **When** I search, or tap All / New / Matches, **Then** one row per person shows, 25 or 50 per page.
- **Given** any compact list (Audit trail, Collection, Past nights, Nights and series), **When** I search or filter, **Then** the list shows 25 at a time and the same parameters work on its API and MCP operation.

### User Story 3 - Forms save from one visible place; organisers work from a phone (Priority: P2)

Covers T307, T308, T310, T311.

**Independent Test**: at 320 px, open each listed page and Build tables and complete the main task.

**Acceptance Scenarios**:

- **Given** any of the eight form pages, **When** I change a value, **Then** one Save bar is visible without scrolling.
- **Given** Build tables on a phone, **When** I seat a person, **Then** the ranked "Seat at…" and Undo are one tap away.

### User Story 4 - Regressions fail a test (Priority: P2)

Covers T315.

**Acceptance Scenarios**:

- **Given** the page list, **When** the guard tests run at 320, 390 and 1280 px, **Then** any sideways overflow or phone page over its screen budget fails.

### Edge Cases

- A club link attendee (no account) using the remembered Games / Who's coming switch and filters: remembered in the browser only; nothing stored on the server.
- A search with no match shows an empty-state message, not a blank list.
- A page size or page past the end returns the last valid page.
- Stats keeps all three tab panels rendered (hidden) so every `aria-controls` target exists.
- `suggest_names` composes People names and GameNights last-came dates in `GameKnights.Api/Screens/`, not by one capability reading the other's tables.
- The "who" expansion shows only what the page shows today (open votes, private reasons).

## Requirements *(mandatory)*

### Functional Requirements

Each rider has its own checks. Every layout check is made on a phone and a desktop, in both themes.

#### T305 Night page and My picks (boards "Night page" and "My picks", approved 2026-12-17)

The design is `docs/design-canvas/game-nights/core/NightPage.html` and `docs/design-canvas/selection/participant-choice/ranked-choice/MyPicks.html`, built exactly as drawn on phone and desktop. They replace boards 1, 1c, 1d and R01, which are archived and are not built to.

- **FR-305-1** (Night page): The hero holds the date, one line "{time} · {venue} · {n} coming · {tables}" on a phone (desktop: "{n} coming" on the right), the current phase only, and "I'm coming" with "Host games"; once you're coming it reads "You're coming ✓" with Change. *Check*: E2E at 390, 320 and 1280 px.
- **FR-305-2** (Night page): Once you're coming, "Pick your games →" opens My picks: under the hero on a phone, beside "You're coming ✓ · Change" on desktop. *Check*: E2E.
- **FR-305-3** (Night page): Who's coming comes first: on a phone the first of two tabs, "Who's coming (n)" and "Games offered (n)"; on desktop the left column, with Games offered on the right. Who's coming has "Find a person or game" and one entry per person with the Hosting tag and their picks in order; your own entry is first and highlighted, with "Edit my picks". Who's coming is visible to anyone with the club link before they say they're coming. *Check*: E2E at each width, signed in, by club link, coming and not coming.
- **FR-305-4** (Night page): Games offered has "Find a game or host" with Filters (on desktop inline Complexity, Type, Host, Mechanisms and "Most wanted ▾"). Each card shows the game, its host and details, how many picked it 1st, 2nd and 3rd, and "who (n)". The night page has none of these: a ranking, the Pick, OK and Not for me buttons, a picks bar. *Check*: E2E asserts the counts and the absence of picking controls.
- **FR-305-5** (My picks): There is no breadcrumb on either page; My picks has "← Back to {night}" at the top. The heading is "My picks · n of N" on a phone and "My picks for {night}" on desktop, with "Pick up to N and put them in order. Saved as you go." *Check*: E2E.
- **FR-305-6** (My picks): The ranked picks come first: one place per rank the night allows, ↑ ↓ to reorder and ✕ to free a place, with no drag grip (FR-016), and an empty place reads "Empty — tap Pick on a game below". On desktop they sit in the right column, which stays in view. *Check*: E2E at each width.
- **FR-305-7** (My picks): Below, "Games offered · x of y" with a small "Show Not for me (n)" link on the heading line, then search with Filters, then the cards. On Democracy nights each card has Pick, OK and Not for me; a picked card reads "Picked · 1st ✓". On nights without Democracy the cards have 1st / 2nd / 3rd buttons instead of Pick. *Check*: E2E for each mode.
- **FR-305-8** (My picks): Picks save as you go; there is no Save or Cancel. *Check*: E2E reloads after each change and finds it kept.
- **FR-305-9** (both): Each person changes only their own picks. The night page has no Edit for other people, and the picks API and `set_my_picks` refuse a change to anyone else's picks. Organisers may still set someone's picks on their behalf through the organiser route and `sign_up_for_member`, recorded and audited (Martin, 2026-12-17: "yes"). A browser that has given a name keeps it for its session, so its own saves carry it (Martin: "a"). *Check*: API and MCP tests that another person's change is refused; `ParityTests`.
- **FR-305-11** (boards revised 2026-12-17, main 9d5eb763): Lists show 25, then "Show all n". "Edit my picks" sits in your highlighted row on phone and desktop. "No picks yet" shows on both. The hero's "Change" is about attendance only and opens "Your place tonight", which holds the only withdraw (the link "Withdraw from this night"). "who (n)" opens who picked the game, by place: a sheet on a phone, a pop-over on desktop. The phone Filters button opens the Filter sheet board; each desktop chip opens its own list. After "Show Not for me (n)" the link reads "Hide Not for me", and those games show faded with "Not for me ✓" dark. A phone opens on Who's coming; its search matches people and the games in anyone's picks. Host games is the Host games board (selection/game-offering/host-picks/HostGames.html, approved 2026-12-17, replacing Nominate), a part of the Night page opened in place above Who's coming, with "Hosting · n ✓" once hosting and Close to fold it; the name step is the Join name board. Nights without Democracy have 1st, 2nd and 3rd buttons with OK and Not for me beside them, and the picks show in place order with ✕ and no arrows. Page names are those in docs/design-canvas/pages.md. *Check*: E2E for each at 390, 320 and 1280 px.
- **FR-305-10**: The night page at 390 px stays within the 4-screen budget on the seeded club (was 21.8). *Check*: T315 guard test.
#### T306 Members (board 10b)

- **FR-306-1**: Accounts and Name-only tabs, search, All / New / Matches filters, one row per person, actions in a sheet, paging 25 or 50. *Check*: component tests; the page is at most 4 screens at 390 px (was 41.7).
- **FR-306-2**: `GET /api/members` and `list_members` return `suggestedAccountId` for each name-only member (same full name, or same first name and surname initial), computed on read by Membership. *Check*: API and MCP tests; `ParityTests` entry in the same commit.

#### T307 Shared save bar (board S1)

- **FR-307-1**: One `SaveBar` component in `GameKnights.Web` is used on Policies, Club settings, My account, Notifications, Admin Theme, Email, Backups and Series. *Check*: each page's test finds the bar visible without scrolling at 390 px; no page keeps its own save button.
- **FR-307-2**: No API or MCP change; the parity exemption recorded in the archive tasks (line 858) holds. *Check*: `ParityTests` passes.

#### T308 Quick wins (no new design)

- **FR-308-1**: No sideways scroll at 320 px on Stats and the Nights list. *Check*: T315 overflow test.
- **FR-308-2**: My notifications controls are at least 24 px and switches 44 px. *Check*: `TargetSizeTests`.
- **FR-308-3**: "tap or hover" help is reworded to say "tap", each note once. *Check*: `HelpTests`.

#### T309 Shared compact list (board S2)

- **FR-309-1**: Audit trail, Collection, Past nights, Nights and series use one `CompactList` with search, filter, page and pageSize; past nights no longer pages by ten. *Check*: component tests.
- **FR-309-2**: The matching API list operations and MCP tools accept `search`, `filter`, `page` and `pageSize`. *Check*: API and MCP tests; `ParityTests`.

#### T310 Organiser and admin on a phone (board S3, without Build tables)

- **FR-310-1**: Dashboard shows the next action first with Copy reminder beside it. *Check*: hand check and test at 390 px.
- **FR-310-2**: The Admin side menu becomes an "Admin page" selector on a phone. *Check*: test at 390 px.
- **FR-310-3**: Stats draws only the active tab's content while keeping all three panels present and hidden. *Check*: `AccessibilityTests` stays green.

#### T311 Build tables on a phone (board 16c)

- **FR-311-1**: Top bar, status line, one-line tables, person sheet, table menu, docked tray, ranked "Seat at…", Undo and Tools; desktop gains the ranked "Seat at…", status line and Undo. *Check*: component tests; Build tables at 390 px is at most 4 screens.
- **FR-311-2**: Voters by game shows teach answers and a "Needs a teach" count; the Build tables screen response (`OfferPointsView`) gains them, since today it carries only names by place (research R-6). *Check*: page test; `get_build_tables` carries the same data; `ParityTests`.
- **FR-311-3**: Games by points no longer shows the raw `@if (blocked)` text. *Check*: page test asserts the text is absent.

#### T312 Game list filters (board S4)

- **FR-312-1**: Collection and Edit picks filter by players, playing time, teaching and "hide what I've picked". *Check*: component tests.
- **FR-312-2**: `get_collection` and `list_offered_games` accept the same filters. *Check*: MCP and API tests; `ParityTests`.

#### T313 "I'm coming" on the nights list (board 17c)

- **FR-313-1**: Each upcoming night on the nights list has "I'm coming", using `register_for_night` and `list_upcoming_nights`; no new operation. *Check*: page test; one tap registers.

#### T314 Join with one name field (board 17d)

- **FR-314-1**: Joining uses one name field; `GET /api/n/{link}/people/suggest` and MCP `suggest_names` return club names that start like the typed text, with "last came". *Check*: API and MCP tests; `ParityTests`.
- **FR-314-2**: The nights view stops sending every known name. *Check*: a test asserts the nights view payload holds no full name list.

#### T315 Responsive guard tests (no new design)

- **FR-315-1**: Every page in the signed-in and public page lists used by `AccessibilityTests` is opened at 320, 390 and 1280 px on the seeded club; the test fails on sideways overflow and on a phone page taller than its budget (night page, Members, Build tables 4 screens; others 6). *Check*: the suite runs in `tests/` and fails when a page is deliberately widened.

#### Limits and safeguards (from the challenge)

- **FR-101-1** (F1, F9): A "screen" is the viewport height of the test browser: 390 x 844 px on a phone, 320 x 568 px for the narrow check, 1280 x 800 on desktop. The guard waits until the page's data has loaded and network is idle, fails if the page is empty or shows an error, and also runs the overflow check on a seed with 120 attendees, 60-character game titles and 40-character names. *Check*: the guard fails on a deliberate regression and on an empty page.
- **FR-101-2** (F2): The night page's Who's coming list and Build tables' unseated tray show the first 25 people with "Show all"; game rows are the Night page board's cards (title, host and details, 1st/2nd/3rd counts and "who"); picking happens only on My picks. The 4-screen budget is claimed for the seeded club (43 people); at 120 people the page must still not scroll sideways. *Check*: guard on both seeds.
- **FR-101-3** (F3): Remembered choices are stored in the browser's local storage, keyed per club and page (not per night). A filter that hides every row shows "Nothing matches" with a Clear filters button. If storage is blocked the default view shows. *Check*: component tests for each case.
- **FR-101-4** (F4): `suggest_names` and `GET /api/n/{link}/people/suggest` need at least 2 typed letters, return at most 5 names, are rate limited to 20 requests a minute per link and caller, and return only the person's id, name and the date they last came ("last came {date}", board 17d) (the id lets one tap pick the right person when two share a name). A person who has asked to be hidden is not returned. *Check*: API tests for each limit.
- **FR-101-5** (F5): `suggestedAccountId` is only a suggestion shown on the Matches filter; the organiser confirms with the existing merge action, and nothing merges by itself. It is set only when exactly one account matches; with two or more it is empty. It is computed in one query over the club's accounts, and `GET /api/members` stays under 500 ms for 300 name-only members. *Check*: unit tests for one, none and two matches; a timing test.
- **FR-101-6** (F6): The new parameters are optional. With none given an operation returns what it returns today, so no existing caller loses data; the pages ask for `pageSize=25`. A paged response carries `total`. A page past the end returns the last page. Exports are not paged. *Check*: contract tests with and without parameters.
- **FR-101-7** (F7): For Stats, "draws only the active tab" means only the active tab fetches and renders its rows; the other two panels exist as empty elements with `hidden`, so each `aria-controls` target exists and is out of the accessibility tree. *Check*: `AccessibilityTests` and a test that inactive panels are empty.
- **FR-101-8** (F8, F10): Build order is the item's six steps: shared parts and guard tests first (T307, T308, T315), then T305/T313/T314, T306, T309/T312, T310, T311. Each rider is its own commit that passes every check on its own, so one rider that cannot be finished does not hold the others; any rider not finished goes to Martin. Martin accepted the full set as one item at the WP gate on 2026-12-16.
- **FR-101-9** (found in the build): The shared parts (`BottomSheet`, `SaveBar`, `CompactList`, `RememberedChoice`) move from `GameKnights.Web/Shared` to a new Razor class library, `src/Hosts/GameKnights.Screens`, because each capability's `.Razor` project may reference only Contracts, the SharedKernel and the API client and so cannot reach `Web`. Every `.Razor` project and `Web` reference it; it references only the API client. The boundary rule becomes "front ends reference only Contracts, the SharedKernel, the API client and Screens", in `BoundaryTests` and `docs/specs/architecture.md`. *Check*: `BoundaryTests` and `ArchitectureStyleTests` pass, and a capability page renders a `CompactList`.
- **FR-101-11** (My picks, approved 2026-12-17): Pick fills the next empty place; ↑ ↓ reorder; ✕ frees a place; there is no drag grip (FR-016). With every place filled, Pick is greyed with "You have 3 picks. Remove one to pick another." Through MCP, `get_my_picks` returns the ranking with its places and the marks, and `set_my_picks` sets them, so anything done on My picks can also be done there. Any behaviour the board does not draw goes to UNFUCK-DESIGN and Martin before it is built. *Check*: E2E for each drawn behaviour at 390, 320 and 1280 px; an MCP test.
- **FR-101-12** (My picks, approved 2026-12-17): A member's OK and Not for me marks are remembered per game. When a later night offers a game the member marked, its card on My picks shows that mark already set, with "OK from last time", and the member can change it. The remembered mark is the last one the member gave that game. It is stored in Selection and never shown to others, and changing a mark on a night updates it. A night's ballot is unchanged until the member taps a mark on it. `get_my_picks` and the picks read return the remembered marks for games with no mark on this night. *Check*: unit tests for carry-over, for a change and for no carry-over without a mark; an API and an MCP test.
- **FR-101-10** (found in the build): A past night (`/past-nights/{past}`, 8.3 screens) and the print page (`/organiser/nights/{id}/print`, 8.6 screens) are over the 6-screen phone budget. This item brings both within budget: the past night uses `CompactList` for its tables and people, and the print page keeps its printed layout but folds each table's seats on a phone screen. *Check*: both come off the guard's `StillOverBudget` list.

#### Whole item

- **FR-900**: Every new view and changed note passes `HelpTests`; all architecture, parity and accessibility tests pass on every commit.
- **FR-901**: Docs are reconciled: `docs/specs/` pages, the affected `src/` READMEs and the design canvas approval register agree.
- **FR-902**: No page names a colour or font directly; pages use the shared layout and theme roles in `app.css`.

### Key Entities

- **SaveBar / CompactList**: shared screen parts in `GameKnights.Screens`.
- **suggestedAccountId**: the account a name-only member probably is, computed on read; not stored.
- **Remembered view choice**: browser-local setting for the Games / Who's coming switch and filters; not stored on the server.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: At 320, 390 and 1280 px no page in the guard list scrolls sideways.
- **SC-002**: On the seeded club the night page, Members and Build tables are at most 4 phone screens tall and every other listed page at most 6.
- **SC-003**: A member can say "I'm coming" from the first screen of the night page in one tap.
- **SC-004**: Every form on the eight listed pages shows one Save without scrolling on a phone.
- **SC-005**: Long lists show at most 25 rows by default (50 on request) and can be searched.
- **SC-006**: A hand check on the deployed site, on a phone and a desktop, shows each audit figure met.
- **SC-007**: Automated tests, parity, help, accessibility, target-size and the Screaming, Hexagonal and Modular Monolith architecture checks all pass.

## Assumptions

- Issue #101's approved boards (Night page and My picks, approved 2026-12-17, replacing 1c and 1d; 10b, S1, S2, S3, 16c, S4, 17c, 17d) are the design, read from main's docs/design-canvas; T308 and T315 need no new design (settled in item.md). Validated: the board files exist under docs/design-canvas/options/ and their commits are on main; Martin approved the designs on 2026-12-16 ("Approve both").
- #52 is merged (#100); its accessibility work and the always-rendered Stats panels stay. Validated: git log origin/main shows 959e2c7 (#100) merged.
- Browser local storage holds the remembered switch and filters, for club link attendees too. Not validated: a design choice (research R-3), checked by FR-101-3 tests when built.
- The guard budgets are measured on the seeded club (43-person night, 275 name-only members). Validated: issue #101 audit figures; FR-101-1 adds a larger seed for overflow.
- Permanent names confirmed by this spec: `suggestedAccountId`, `suggest_names`, `GET /api/n/{link}/people/suggest`, `search`, `filter`, `page`, `pageSize`, `SaveBar`, `CompactList`. Validated: a search of src/ finds none of these names in use.
- New permanent names: `RememberedMarks` (a Selection table: person, game, mark, when). Validated: Martin approved the remembered-marks design and this revision in chat on 2026-12-17 ("Yes, revise it"); no table of that name exists. `GameKnights.Screens` (project, `src/Hosts/GameKnights.Screens`). Validated: Martin approved the name in chat on 2026-12-16 ("Approve GameKnights.Screens"); no project of that name exists.
- Terms such as "save bar", "compact list", "Admin page" selector and "sheet" (a bottom sheet for filters and actions) are added to the lexicon when built. Not validated: docs/specs/lexicon.md has none of them yet; added with the rider that builds each.
