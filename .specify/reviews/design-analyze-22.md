# Design analysis: design request 22 (re-check)

Main has no spec, plan, data model, contracts or tasks for this: `specs/` there holds only #52. Any game belongs to #113, so its artifacts were read in its worktree (`.claude/worktrees/nice-poincare-ff0ebd/specs/113-sheet-view-for-democracy-nights-replace`, at 26daf64d), with `docs/specs`.

## Findings

None.

## What agrees

- `docs/specs/rules.md` "Any game or picks", #113's FR-021, `data-model.md` lines 112-130, `plan.md` line 85 and tasks T066 and T076 all say what the board shows: any game or picks, never both; no points; seated after everyone with picks; never placed by a method at a game marked "Not for me"; may fill a short table.
- Seating by hand at a "Not for me" game is allowed on the board and in `docs/specs/seating/behaviour.md`. FR-021 limits only Borda and STV, so they agree.
- The open question about reserves and offering (`design-analyze-21.md`) does not affect this design: Build tables opens only after picking closes, and Not seated lists only people who have a place.

## For #113's artifacts

Not counted: they are in the worker's worktree, and were right until this approval. They still say this part waits for a board.

1. `spec.md` line 157 (FR-021, last sentence), `plan.md` line 56, `tasks.md` line 233 and `checklists/requirements.md` line 43: the board is now approved.
2. `tasks.md` needs a task and tests for it: "Any game" and "No picks" in Not seated, last in "Who wants this", the focus filter, "Other table..." with marked games last, and the "any game" and "Not for me" badges.

## Code-side items for the builder

Not counted.

1. The seating view and `get_build_tables` need to say who is on any game and which games they marked "Not for me". Any new names need the blind Screaming Architecture check first, and the parity test must pass.
2. "Didn't vote" becomes "No picks" for someone who chose nothing: `src/Hosts/GameKnights.Api/Screens/SeatingScreen.cs` line 203, `src/Seating/GameKnights.Seating.Contracts/SeatingViews.cs` line 46, `src/Seating/GameKnights.Seating.Razor/Pages/Organiser/PrintNight.razor` line 78 and `src/Seating/TableBuilding/ByHand/README.md` line 26. The tests that expect the old words are `tests/E2E/ExportJourneyTests.cs` line 48 and `tests/E2E/SeatingJourneyTests.cs` lines 49-51.
3. `src/Seating/GameKnights.Seating.Razor/Pages/Organiser/BuildTables.razor` lines 256 and 397 say "didn't vote" on a badge; the board says "didn't pick".
4. `src/Seating/TableBuilding/Borda/README.md` line 27 and `src/Seating/TableBuilding/Stv/README.md` line 28 say who stays unseated; add that people on any game are seated last.

Open findings: 0
