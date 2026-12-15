---
paths:
  - src/GameNights/GameKnights.GameNights.Razor/Pages/Organiser/Series.razor
  - tests/E2E/NightsAndSeriesBoardTests.cs
  - docs/specs/game-nights/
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

On the deployed test site (ssbg-glasgow), main as deployed, 2026-12-15:
1. `edit_series` (MCP) on "Monday Game Night" with every field as read, plus `selectionMode: Democracy`,
   `tableBuilding: Borda`, `tables: 3`. `list_series` shows the three values.
2. `/organiser/series`, Edit Monday Game Night, Save series without changing anything.
3. `list_series`: `selectionMode`, `tableBuilding` and `tables` are all `null`.

Reproduced on: the deployed site (ssbg-glasgow), by the MCP tools and the Series screen in Chrome as organiser.

Cause: `Series.razor` `Request()` (line 332) fills only the first eleven `SeriesRequest` values; `Edit()` never
keeps the series' `SelectionMode`, `TableBuilding` or `Tables`. The API replaces the series with the request, so
the three become empty, meaning the club's. The API and MCP tool are correct.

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

- game-nights: `docs/specs/game-nights/behaviour.md`: a series' selection mode, table building and table limit (to add: saving on the Series screen keeps them).

## Proposed follow-up

- Show and set selection mode, table building and table limit on the Series screen, as One-off night does
  (`OneOffNight.razor:43`). Needs Martin's design approval first.
