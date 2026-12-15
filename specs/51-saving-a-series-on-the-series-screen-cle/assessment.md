# Bug assessment: #51 Saving a series on the Series screen clears its selection mode, table building and table limit

- **Verdict**: valid
- **Severity**: high (a save silently erases settings the screen cannot show or set)

## Reproduction

On the deployed test site (ssbg-glasgow), 2026-12-15, as organiser:
1. `edit_series` (MCP) on "Monday Game Night" with every field as read, plus `selectionMode: Democracy`, `tableBuilding: Borda`, `tables: 3`; `list_series` shows the three values.
2. `/organiser/series`, Edit Monday Game Night, Save series without changing anything.
3. `list_series`: `selectionMode`, `tableBuilding` and `tables` are all `null`.

Reproduced on: the deployed site (ssbg-glasgow), through the MCP tools and the Series screen in Chrome.

## Root Cause Hypothesis

The Series screen's `Request()` (`Series.razor:332`) never sends `SelectionMode`, `TableBuilding` or `Tables`, and `SeriesForm`/`Edit()` (`Series.razor:175`, `:302`) never keep them from the series opened. The edit is a full replace (`Scheduling.cs:77-78`, `GameNightSeries.cs:88,94-95`), by design (`SeriesSettingsTests.Editing_a_series_changes_them_and_empty_goes_back_to_the_clubs`), so the three are written back as empty, meaning the club's. Shown by the reproduction above.

## Proposed Remediation

Keep the series' three settings on the Series screen and send them back on Save.
- `SeriesForm` gains `SelectionMode`, `TableBuilding` and `Tables`; `Edit()` fills them from the series (it also runs after Save, Skip, Unskip and End); `New()` leaves them empty, so a new series takes the club's.
- `Request()` passes them to `SeriesRequest`.
- No control, label or text is added to the page; API, MCP and data unchanged.
- Test: a new E2E test in `tests/E2E/NightsAndSeriesBoardTests.cs` sets the three through the API, saves on the screen, and asserts all three kept (red on main, green with the fix). `SeriesSettingsTests` stays unchanged.
- Docs: `docs/specs/game-nights/behaviour.md` says a screen save keeps them.

Rejected alternative: have the server keep stored values when a request leaves them empty. It removes the only way back to the club's values and changes the contract.

## Assumptions

- The root cause above. Validated: the reproduction on the deployed site, and the code read at the lines named.
- The API's full-replace edit is intended. Validated: `SeriesSettingsTests.Editing_a_series_changes_them_and_empty_goes_back_to_the_clubs` and the `SeriesRequest` doc comment.
- The MCP tool is unaffected. Validated: reproduction step 1 kept all three values.

Design approved: not needed: no visible change to the page; no control, label or text is added.

Docs unchanged: none; game-nights docs change as above.
