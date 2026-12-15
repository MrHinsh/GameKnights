---
purpose: An organiser who saves a series on the Series screen keeps its selection mode, table building strategy and table limit.
paths:
  - src/GameNights/GameKnights.GameNights.Razor/Pages/Organiser/Series.razor
  - tests/E2E/NightsAndSeriesBoardTests.cs
  - src/Hosts/GameKnights.Web/Shared/MainLayout.razor
  - src/Selection/ParticipantChoice/RankedChoice/GameKnights.Selection.ParticipantChoice.RankedChoice.Razor/EditPicks.razor
  - src/GameNights/GameKnights.GameNights.Razor/Pages/OpenLink/PicksPage.razor
  - docs/specs/game-nights/
  - docs/specs/hosts/README.md
  - docs/specs/selection/behaviour.md
  - src/GameNights/README.md
---
# #51 Saving a series on the Series screen clears its selection mode, table building and table limit

Run: 79ece8af

## Purpose

An organiser who saves a series on the Series screen keeps the series' selection mode, table building strategy and
table limit, however they were set (API, MCP tool or import).

## Scope

Paths:
- `src/GameNights/GameKnights.GameNights.Razor/Pages/Organiser/Series.razor`
- `tests/E2E/NightsAndSeriesBoardTests.cs`
- `docs/specs/game-nights/**`
- `src/GameNights/README.md`
- Added by Martin ("Yes, add both"): `src/Hosts/GameKnights.Web/Shared/MainLayout.razor`, `src/Selection/ParticipantChoice/RankedChoice/GameKnights.Selection.ParticipantChoice.RankedChoice.Razor/EditPicks.razor`, `src/GameNights/GameKnights.GameNights.Razor/Pages/OpenLink/PicksPage.razor`, `docs/specs/hosts/README.md`, `docs/specs/selection/behaviour.md`

Out of scope:
- Showing or setting these three settings on the Series screen (no approved design; AGENTS.md "No page is built or
  added until Martin has approved its design"). Proposed follow-up below.
- Repairing series that already lost their values: the only series on the test site had none set.

## Sources read

- `docs/specs/game-nights/behaviour.md`, `docs/specs/game-nights/README.md`
- `docs/specs/lexicon.md`
- `src/GameNights/GameKnights.GameNights.Contracts/Scheduling.cs` (`SeriesRequest`: empty means the club's)
- `src/GameNights/GameKnights.GameNights/Application/Scheduling.cs:71-78` (edit is a full replace)
- `tests/Unit/GameNights/SeriesSettingsTests.cs` (pins the full-replace behaviour of the API)

## Reproduction

On the deployed test site (ssbg-glasgow), 2026-12-15, as organiser:
1. `edit_series` (MCP) on "Monday Game Night" with every field as read, plus `selectionMode: Democracy`, `tableBuilding: Borda`, `tables: 3`; `list_series` shows the three values.
2. `/organiser/series`, Edit Monday Game Night, Save series without changing anything.
3. `list_series`: `selectionMode`, `tableBuilding` and `tables` are all `null`.

Reproduced on: the deployed site (ssbg-glasgow), through the MCP tools and the Series screen in Chrome.

## Assumptions

- The API's full-replace edit is intended, so the fix belongs on the screen. Validated: `SeriesSettingsTests.Editing_a_series_changes_them_and_empty_goes_back_to_the_clubs` and the `SeriesRequest` doc comment.
- The MCP tool is not affected. Validated: step 1 kept all three values through `edit_series`.

## Vertical slice

### Step 1: An organiser saves a series on the Series screen and its selection mode, table building and table limit stay as they were
- Shows: `/organiser/series`, Save series; the series read back (list_series or the night it opens) keeps the three settings.
- Screen: `Series.razor` keeps the three values from the series it opened (set in `Edit()`, which also runs after Save, Skip, Unskip and End) and sends them back in `Request()`; `New()` leaves them empty, so a new series sends none (the club's). No control, label or text is added.
- API: not needed: `PUT` series already stores what it is sent.
- MCP: not needed: `edit_series` already sends and keeps all three (reproduction step 1).
- Data: not needed: the columns exist and are stored correctly.

## Permanent names

None.

## Rubber duck

The Series screen edits a series by sending a whole new copy of it. Three settings are not on the screen, so the
copy goes without them, and the server reads "missing" as "use the club's". The fix is for the screen to carry the
three values it was given back with the copy. Gap it showed: the screen also has no way to change them, which is a
design question for a separate item, and `behaviour.md` says nothing about these settings on a series.

## Architecture check

No open findings. The change stays in the GameNights Razor slice; no module boundary, port or dependency changes.

## Principles check

- I No Harder Than the Sheet: holds (removes a silent loss of settings).
- II Rules, Not AI: not affected.
- III Organisers Have the Final Say: holds (an organiser's chosen settings are no longer overwritten).
- IV Keep Data Small, Keep It Fixable: holds.
- V Named After the Club's Work: not affected.
- VI Help on Every Screen: not affected.
- VII Login Required Is Shown, Not Hidden: not affected.
- VIII Open Votes, Private Reasons: not affected.
- IX Parity: holds (API and MCP already carry the settings; the screen stops dropping them).
- X Two Working Options at Every Extension Point: not affected.
- XI One Club per Deployment: not affected.
- XII Accessible on Phone and Desktop: not affected (no visible change).
- XIII No Design, No Page: holds (no new control; showing them is a separate item).
- XIV The App Carries the Workflow, Not the Conversation: not affected.
- XV Free and Open Source: not affected.

## End-to-end scenarios

- `NightsAndSeriesBoardTests`: a series given a selection mode, table building and table limit keeps them after
  Save series on `/organiser/series` (new test, red on main, green with the fix).

## Docs updated

- game-nights: `docs/specs/game-nights/behaviour.md`: saving a series there keeps them as they are
- hosts: `docs/specs/hosts/README.md`: are under Nights and series
- selection: `docs/specs/selection/behaviour.md`: the viewer's own picks are headed "Your picks"

## Proposed follow-up

- Show and set selection mode, table building and table limit on the Series screen, as One-off night does
  (`OneOffNight.razor:43`). Needs Martin's design approval first.

## Spec

Working spec: `specs/51-saving-a-series-on-the-series-screen-cle/assessment.md` (the bug assessment the operator approves).

## Cause

Cause: The Series screen's Request() (Series.razor:332) never sends SelectionMode, TableBuilding or Tables, and SeriesForm/Edit() (Series.razor:175, :302) never keep them from the series opened. The edit is a full replace (Scheduling.cs:77-78, GameNightSeries.cs:88,94-95), by design (SeriesSettingsTests.Editing_a_series_changes_them_and_empty_goes_back_to_the_clubs), so the three are written back as empty, meaning the club's. Shown by the reproduction above.

The Series screen's `Request()` (`Series.razor:332`) never sends `SelectionMode`, `TableBuilding` or `Tables`, and `SeriesForm`/`Edit()` (`Series.razor:175`, `:302`) never keep them from the series opened. The edit is a full replace (`Scheduling.cs:77-78`, `GameNightSeries.cs:88,94-95`), by design (`SeriesSettingsTests.Editing_a_series_changes_them_and_empty_goes_back_to_the_clubs`), so the three are written back as empty, meaning the club's. Shown by the reproduction above.


## Proposed fix

Fix: Keep the series' three settings on the Series screen and send them back on Save.

Keep the series' three settings on the Series screen and send them back on Save.
- `SeriesForm` gains `SelectionMode`, `TableBuilding` and `Tables`; `Edit()` fills them from the series (it also runs after Save, Skip, Unskip and End); `New()` leaves them empty, so a new series takes the club's.
- `Request()` passes them to `SeriesRequest`.
- No control, label or text is added to the page; API, MCP and data unchanged.
- Test: a new E2E test in `tests/E2E/NightsAndSeriesBoardTests.cs` sets the three through the API, saves on the screen, and asserts all three kept (red on main, green with the fix). `SeriesSettingsTests` stays unchanged.
- Docs: `docs/specs/game-nights/behaviour.md` says a screen save keeps them.

Rejected alternative: have the server keep stored values when a request leaves them empty. It removes the only way back to the club's values and changes the contract.


## Design

Design approved: not needed: the series fix adds nothing visible; the two fixes Martin added make the pages match boards already approved (Series, Policies, EditPicks) and add no new design.

## Slice reached

Slice reached: Step 1: `src/GameNights/GameKnights.GameNights.Razor/Pages/Organiser/Series.razor` (Save series keeps the series' selection mode, table building and table limit; `tests/E2E/NightsAndSeriesBoardTests.cs` `Saving_a_series_on_the_screen_keeps_its_strategy_and_table_limit`). Added by Martin: `src/Hosts/GameKnights.Web/Shared/MainLayout.razor` (the series pages show "Organise › Nights and series"; `The_series_pages_show_Organise_Nights_and_series`), `EditPicks.razor` and `PicksPage.razor` (the viewer's own picks are headed "Your picks"; `A_members_own_picks_are_headed_Your_picks`).
- Screen: `src/GameNights/GameKnights.GameNights.Razor/Pages/Organiser/Series.razor`, `src/Hosts/GameKnights.Web/Shared/MainLayout.razor`, `src/Selection/ParticipantChoice/RankedChoice/GameKnights.Selection.ParticipantChoice.RankedChoice.Razor/EditPicks.razor`, `src/GameNights/GameKnights.GameNights.Razor/Pages/OpenLink/PicksPage.razor`
- API: not needed: `PUT /api/series/{id}` already stores what it is sent; the two added fixes are display only.
- MCP: not needed: `edit_series` already sends and keeps all three; the added fixes are display only.
- Data: not needed: the columns exist and are stored correctly.

## Docs reconciled

- docs/specs/: `docs/specs/game-nights/behaviour.md` changed: a series may have its own selection mode, table building strategy and table limit, set through the API or `edit_series`; the Series screen does not show them and saving there keeps them. `docs/specs/hosts/README.md` changed: the line above each page names its area and menu item, and the series pages are under Nights and series. `docs/specs/selection/behaviour.md` changed: the picks screen is headed with the person's name, and the viewer's own picks "Your picks".
- docs/guides/: not needed: no guide describes the Series screen's fields, the Organise line or the picks heading.
- `src/GameNights/README.md` changed: the Series screen entry says saving keeps these three settings; the stale "nor are a selection mode or a table limit per series or night" is removed (they are built).
- `src/Selection/README.md`, `src/Hosts/README.md`: not needed: neither describes the picks heading or the Organise line.
- Root `README.md`: not needed: it describes neither.
- Whole spec (AGENTS.md): docs/specs/ holds no plan, data model, contracts or tasks for this item (docs/archive/ is read-only); docs/specs/rules.md, rchitecture.md and lexicon.md were read for series settings, the picks heading and the Organise line and need no change. docs-check.ps1: docs reconciled. /speckit-analyze not applicable: a Bug carries an assessment, not spec.md, plan.md and tasks.md.

## Feature check

Run locally (Build.ps1 -Target Run), two passes on aab830a at 1280x900 and 375x812, and the changed screens again on 67f6fdb at 1280 wide, as an organiser and system admin.

- /organiser/series: works. Save series unchanged keeps the series and its selection mode, table building and table limit (first pass on aab830a: "Monday Game Night saved."; E2E `Saving_a_series_on_the_screen_keeps_its_strategy_and_table_limit` checks the stored values). On 67f6fdb it shows "Organise › Nights and series" above "Game night series", as board Series draws it (screenshot saved by the browser tool, 1280 wide). Matches design: yes.
- /organiser/series/{id}/policies: shows "Organise › Nights and series" (E2E `The_series_pages_show_Organise_Nights_and_series`); board Policies also names the series, which is not built (see the assessment).
- Picks page, the viewer's own picks: headed "Your picks" (E2E `A_members_own_picks_are_headed_Your_picks`); board EditPicks.
- The other screens work and match their boards (or have none) at both widths, apart from the defects below: 23 of 32 fully, several only viewed.
- Defects already there, outside #51, passed to the manager to file: /admin/people phone table too narrow; phone tab bar marks Nights on Me pages; /collection "who owns it.0 games."; /n/{Link} heading touches the Help box and the phone card heading ends with " ·"; /organiser/audit Person filter effect unclear.
- Not checked: a plain member (the dev sign-in offers only organisers), and screenshots for every screen (the built-in browser cannot save them).
- Known, tracked in #52: WCAG contrast of the shared "Help:" note.

Confidence: 86%
Reasons:
- The three changed screens were used on the local app and are each covered by an E2E test shown red without its fix and green with it.
- Every screen was opened at both widths in two passes; the defects found are outside #51 and passed to the manager.
- Not covered: a plain member (no such dev sign-in) and saved screenshots for every screen, so not higher.

## Output done evidence

- Reproduced on the deployed site before the fix: settings set through `edit_series` came back null after an unchanged Save on `/organiser/series`.
- Three new E2E tests, each failing without its fix and passing with it (Series save keeps the settings; series pages show "Organise › Nights and series"; own picks headed "Your picks").
- Unit 484, Architecture 535, Api 88, Integration 57, Property 6 pass on 67f6fdb; the E2E proof (`Build.ps1 -Target E2E`) passed on 67f6fdb (an earlier run failed only on a notification test that passes alone, open #62).
- Used by hand on the local app: Save series unchanged keeps the series; the Organise line shows on the Series page.

Confidence: 88%
Reasons:
- Reproduced on the deployed site before the fix, and the E2E test reproduces it on main.
- All suites pass; the full E2E proof passed on 67f6fdb, and the review changes since are display-only and record-only.
- Not yet used on the deployed site after the fix (that is Validating).

## Blind review

Reviews of the diff from aba0bc6: the first found three minor points (the "You" literal, the Scope list, the whole-spec record) and the second two record points (the Design line, Docs updated); all fixed. Later reviews of 27c7075 and 827de50 found none, but their files did not meet the review file format, so the review is run again on the head commit.
