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

Added to scope by Martin ("Yes, add both", 2026-12-15), found by the Feature check on this item:
- **"You's picks"**: the picks page heads the viewer's own picks "You's picks" (`EditPicks.razor:9`; tab title `PicksPage.razor:8`), because the viewer's name is given as "You". Both say "Your picks" when the name is "You", and "<name>'s picks" otherwise. Canvas board EditPicks. Test: an E2E check that the viewer's own picks page is headed "Your picks".
- **Series breadcrumb**: `/organiser/series` and `/organiser/series/{id}/policies` show no "Organise ›" line, because the shared layout (`MainLayout.razor` `Crumb`, `Under`) counts only `/organiser/nights` as under "Nights and series". The layout counts `/organiser/series` there too, so both pages show "Organise › Nights and series" and the side menu marks that item, as board Series draws it. Board Policies draws the series' policies as "Organise › Nights and series › <series name>"; the night's policies page today shows the two-part line, and the series' policies page will match it. The series name as a third part is not built here (the layout does not know the page's subject). Test: an E2E check of the line on both pages.

Rejected alternative: have the server keep stored values when a request leaves them empty. It removes the only way back to the club's values and changes the contract.

## Assumptions

- The root cause above. Validated: the reproduction on the deployed site, and the code read at the lines named.
- The API's full-replace edit is intended. Validated: `SeriesSettingsTests.Editing_a_series_changes_them_and_empty_goes_back_to_the_clubs` and the `SeriesRequest` doc comment.
- The MCP tool is unaffected. Validated: reproduction step 1 kept all three values.
- "You's picks" comes from the viewer's name being given as "You". Validated: `PicksPage.razor:84` builds the viewer as `PersonView(PersonId, "You", true)`, and the Feature check saw the heading on the viewer's own picks page.
- The Series pages lack the line only because the layout does not count `/organiser/series` as under "Nights and series". Validated: `MainLayout.razor:114-122,157-167` list only `/organiser/nights`, and `/organiser/nights/{id}/policies` shows the line.
- The breadcrumb and possessive fixes need no API or MCP change. Validated: both are display-only, in the layout and the picks heading.

## Design

Design approved: not needed: the series fix adds nothing visible; the two added fixes make the pages match boards already approved (Series, Policies, EditPicks) and add no new design.
