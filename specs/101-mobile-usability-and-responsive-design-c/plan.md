# Implementation Plan: Mobile Usability and Responsive Design Changes

**Branch**: `101-mobile-usability-and-responsive-design-c` | **Date**: 2026-12-16 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/101-mobile-usability-and-responsive-design-c/spec.md`, with `item.md` (Vertical slice, Architecture check) and `docs/specs/architecture.md`.

## Summary

Build the nine approved boards (1c, 10b, S1, S2, S3, 16c, S4, 17c, 17d) and the two no-design fixes as eleven riders (T305 to T315), in the six steps of `item.md`. Two shared components in `GameKnights.Web` (`SaveBar`, `CompactList`) and a bottom sheet carry most of the layout change. Four riders add optional parameters or one new operation to the API and its MCP tool in the same commit (parity). A Playwright guard (T315) fails any page that scrolls sideways at 320, 390 or 1280 px or is taller than its phone budget. No stored data is added; remembered view choices live in browser local storage.

## Technical Context

**Language/Version**: C# on .NET 10; Razor (Blazor) for screens; CSS in `wwwroot/app.css` theme roles.

**Primary Dependencies**: ASP.NET Core minimal APIs and OpenAPI; Blazor; `ModelContextProtocol.AspNetCore`; EF Core (SQLite); ASP.NET Core rate limiting (built in) for `suggest`.

**Storage**: SQLite per deployment, unchanged. No migration. Browser local storage for remembered choices (research R-3).

**Testing**: xUnit v3 unit, API, integration and architecture tests (`BoundaryTests`, `ArchitectureStyleTests`, `ParityTests`, `HelpTests`); Playwright end-to-end with axe (`AccessibilityTests`, `TargetSizeTests`) and the new `ResponsiveGuardTests`.

**Target Platform**: Azure App Service (one deployable, `GameKnights.Host`); phone and desktop browsers.

**Project Type**: Web application (modular monolith with Blazor screens and an MCP server, both clients of the HTTP API).

**Performance Goals**: `suggest` answers within one typing pause (under 200 ms on the seeded club).

**Constraints**: phone page budgets 6 screens on the seeded club, except pages named on `StillOverBudget` with their reason (the night page, My picks, the past night); no sideways overflow at 320 px, also on the 120-attendee long-name seed; targets at least 24 px, switches 44 px; WCAG 2.2 AA stays green; no page names a colour or font.

**Scale/Scope**: about 44 pages in the guard list (36 signed-in, 8 public, as in `AccessibilityTests`); seeded club of a 43-person night and 275 name-only members.

No NEEDS CLARIFICATION remains: each is resolved in [research.md](research.md).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-checked after Phase 1 design.*

| Principle | Status | How the plan holds it |
| --- | --- | --- |
| I No Harder Than the Sheet | Pass | "I'm coming" is one tap; joining is one field. |
| IV Keep Data Small | Pass | No table or column added; `suggestedAccountId` computed on read. |
| V Named After the Club's Work | Pass | New names (`SaveBar`, `CompactList`, sheet, Admin page selector) go to the lexicon in the rider that builds them. |
| VI Help on Every Screen | Pass | Each new view and changed note passes `HelpTests`; help says "tap". |
| VIII Open Votes, Private Reasons | Pass | The "who" expansion shows only what the night page shows today; `suggest` returns a name and the date the person last came (board 17d). |
| IX Parity | Pass | Every step names its Screen, API, MCP and Data layers below; each new operation lands with its tool and `ParityTests` entry in one commit. T307 uses the recorded exemption; T313 uses existing operations. |
| XII Accessible on Phone and Desktop | Pass | Stats keeps all three panels present and hidden (FR-101-7); `AccessibilityTests`, `TargetSizeTests` stay green. |
| XIII No Design, No Page | Pass | Each layout rider has an approved board; T308 and T315 are the no-design tasks the approved issue names (item.md, settled). |
| Architecture Rules (boundaries) | Pass | Shared UI in `GameKnights.Web`; search and paging in each owning capability; `suggest_names` composed in `GameKnights.Api/Screens/` from People and GameNights Contracts; Members' suggestion in Membership. |
| II, III, VII, X, XI, XIV, XV | Not affected | |

Post-design re-check: Pass. The contracts add only optional parameters (no existing caller changes, FR-101-6) and one new read operation; no capability references another's internals.

## Steps and layers

Order follows `item.md` and FR-101-8. Each rider is its own commit that passes every check.

### Step 1: Shared parts and the safety net (T307, T308, T315)

- **Screen**: `SaveBar` (sticky, one per form, shows "Unsaved changes" and Save/Discard) and `CompactList` (search box, filter chips, rows, pager 25/50, empty state with Clear filters) and `BottomSheet` in `src/Hosts/GameKnights.Web/Shared/`; `SaveBar` replaces the save buttons on Policies, Club settings, My account, Notifications, Admin Theme, Email, Backups, Series. T308: Stats and Nights list fit 320 px; My notifications targets 24 px, switches 44 px; "tap or hover" reworded once each.
- **API**: not needed: no operation changes.
- **MCP**: not needed: journey moments unchanged (T307 exemption, archive tasks line 858).
- **Data**: not needed.
- **Tests**: `tests/E2E/ResponsiveGuardTests` (page list shared with `AccessibilityTests`; viewports and budgets from FR-101-1; long-name seed); `TargetSizeTests`; `HelpTests`.

### Step 2: Come and pick on a phone (T305, T313, T314)

- **Screen**: night page to board 1c (hero "I'm coming", Games / Who's coming switch, compact game rows, "who" expansion, filter sheet, one-line people and picks bar; side by side on desktop; first 25 people then "Show all"); nights list gets "I'm coming" per night (17c); join uses one name field with suggestions (17d).
- **API**: new `GET /api/n/{link}/people/suggest?q=` composed in `GameKnights.Api/Screens/NameSuggestScreen.cs` from People Contracts (names, hidden flag) and GameNights Contracts (last-came date); rate limited per link and caller. `GET /api/n/{link}/nights` stops returning the full known-name list. T305 uses `set_my_picks`'s operation; T313 uses the register and upcoming-nights operations unchanged.
- **MCP**: new `suggest_names` in `GameKnights.Mcp` (host-level, since the screen is composed), calling `IClubApi`.
- **Data**: not needed: reads existing names and registrations through Contracts.
- **Democracy nights (board 1d, FR-101-11, FR-101-12)**: "Your ranking" and "Games on offer" with Pick, OK and Not for me; on a desktop the two columns split 1.45fr to 1fr, with the filters as one line of chips and Who's coming as a Name and Picks table. `GET /api/n/{link}/link` and `get_my_picks` return the mode and places; the picks read and `get_my_picks` return the remembered marks. **Data**: Selection gains `RememberedMarks` (see data-model.md), moved to the account when a name is merged (FR-006a).

### Step 3: Members by search (T306): removed 2026-12-19, not built in #101

- **Screen**: Members to board 10b (Accounts / Name-only tabs, search, All / New / Matches, one row per person, actions in a sheet, 25/50).
- **API**: `GET /api/members` gains optional `tab`, `search`, `filter`, `page`, `pageSize`, and each name-only row carries `suggestedAccountId`; `MembersScreen` gets the suggestion from a Membership query (one query over the club's accounts, set only on a single match).
- **MCP**: `list_members` gains the same parameters and field.
- **Data**: not needed: computed on read.

### Step 4: Long lists and game filters (T309, T312)

- **Screen**: Audit trail, Collection, Past nights, Nights and series use `CompactList` (S2); Collection and Edit picks get the S4 filter sheet.
- **API**: optional `search`, `filter`, `page`, `pageSize` on `/api/audit`, `/api/collection`, `/api/past-nights`, `/api/series` (and the nights list in `MeScreen`); `players`, `playTime`, `teaching`, `hidePicked` on `/api/collection` and the offered-games operation. Each runs in its owning capability's query; composed screens pass them through. Responses gain `total`.
- **MCP**: same parameters on `get_audit_log`, `get_collection`, `list_past_nights`, `list_series`, `list_upcoming_nights`, `list_offered_games`.
- **Data**: not needed: an index only if a measurement shows the need.

### Step 5: Dashboard, Admin and Stats on a phone (T310)

- **Screen**: Dashboard next action first with Copy reminder beside it; Admin side menu becomes an "Admin page" selector under 768 px; Stats fetches and renders only the active tab, other panels empty and `hidden`.
- **API**: not needed: same operations.
- **MCP**: not needed.
- **Data**: not needed.

### Step 6: Build tables on a phone (T311): removed 2026-12-19, not built in #101

- **Screen**: board 16c (top bar, status line, one-line tables, person sheet, table menu, docked tray of first 25 with "Show all", ranked "Seat at…", Undo, Tools); desktop gains ranked "Seat at…", status line, Undo; Voters by game shows teach answers and "Needs a teach"; the raw `@if (blocked)` text is removed from Games by points.
- **API**: `OfferPointsView` gains each voter's teach answer and a "Needs a teach" count, with `get_build_tables`, in T052's commit (research R-6, checked by T002); ranking is done in the page from the returned scores.
- **MCP**: not needed: `get_build_tables` and `get_table_analyses` carry the same data.
- **Data**: not needed.

## Project Structure

### Documentation (this feature)

```text
specs/101-mobile-usability-and-responsive-design-c/
├── item.md
├── spec.md
├── plan.md              # this file
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── api-and-mcp.md
│   └── ui-components.md
└── tasks.md
```

### Source Code (repository root)

```text
src/Hosts/GameKnights.Web/
├── Shared/              # SaveBar, CompactList, BottomSheet, remembered-choice helper
├── Pages/               # Dashboard, Club settings, My account, Admin pages
└── wwwroot/app.css      # layout and breakpoints using theme roles only
src/Hosts/GameKnights.Api/
├── Screens/             # NameSuggestScreen (new); MembersScreen, PastNightsScreen, AuditScreen, MeScreen, OpenLinkScreen (parameters)
└── Endpoints/           # OpenLinkEndpoints, MemberEndpoints, AuditEndpoints, PastNightsEndpoints, MeEndpoints
src/Hosts/GameKnights.Api.Client/   # IClubApi methods and parameters
src/Hosts/GameKnights.Mcp/          # suggest_names
src/<Capability>/GameKnights.<Capability>{,.Contracts,.Razor,.Mcp}/   # Membership (suggestion query), Library (collection filters), GameNights (series, past nights), Selection (offered games), Seating and Stats (Razor only)
tests/
├── Architecture/        # ParityTests entries
├── Api/                 # contract tests with and without parameters, suggest limits
├── Unit/                # suggestion matching, paging clamp
└── E2E/                 # ResponsiveGuardTests, page and component tests
```

**Structure Decision**: the existing modular monolith. Shared UI goes in `GameKnights.Web/Shared`; cross-capability reads are composed in `GameKnights.Api/Screens/`; each filter runs in the capability that owns the rows.

## Complexity Tracking

No violations to justify.
