# Design analysis: design requests 20 and 21 (re-check)

Main has no spec, plan, data model, contracts or tasks for these: `specs/` there holds only #52. Reserves and Sheet view belong to #113, so its artifacts were read in its worktree (`.claude/worktrees/nice-poincare-ff0ebd/specs/113-sheet-view-for-democracy-nights-replace`, at 26daf64d), with `docs/specs`.

## Findings

1. **Three approved lines promise a place in time to offer a game, and #113 does not give one.** In `docs/design-canvas/selection/game-offering/host-picks/HostGames.html`, lines 44 and 45 say "Join the reserves, and once you have a place you can offer a game", and line 46 says "You can offer games once you have a place."
   - `spec.md` line 145 (FR-008) and `data-model.md` line 81: a reserve gets a free place only while voting is open, or at the moment it opens. The code agrees (`GameNightsApplication.cs` line 203).
   - `docs/specs/selection/behaviour.md` line 13: voting opens when the host call closes, and offering is then over.
   - So someone who joins while games are being offered normally gets a place only once it is too late to offer one. The exceptions are an organiser signing them up during offering, or reopening offering.
   - The documents do not settle it. The canvas speaks for reserves moving up during offering: on the 31 December night, still at step 1, the hero says "Join the reserves and you get the next place that frees up" (`docs/design-canvas/shared/shell.js` line 231), and `docs/design-canvas/game-nights/core/NightPage.html` line 85 says the same. FR-008 quotes those words, but limits them to "while voting is open".
   - It does not affect design 22: Build tables opens only after picking closes, and Not seated lists only people who have a place.
   - The words are approved, so this is Martin's to settle, and the coordinator is asking: change the lines, or have reserves move up while offering is open too. The second changes #113's spec, data model, plan, tasks and tests.

## What agrees

- **The "You have a place" help:** `docs/specs/notifications/behaviour.md` line 12, FR-008, `contracts/api.md` lines 30 and 101, and task T053 all have the row and when it is sent.
- **The three refusals behind the lines** exist in the plan, data model and contracts: `night-full` (the night is full), `already-waiting` (already a reserve) and `people-waiting` (places kept). `plan.md` line 73 tells them apart in that order. No new API or MCP name is needed, so there is nothing for the blind naming check.
- **Design 20** changes no spec, contract or task.

## Code-side items for the builder

Not counted. All in #113's worktree.

1. `src/Notifications/GameKnights.Notifications/Application/NotificationsApplication.cs` line 379: "If you're on the Reserves List and a place comes free" becomes the approved "When you're on...".
2. `src/GameNights/GameKnights.GameNights.Razor/Pages/OpenLink/GameNightPage.razor` line 165 and `src/Selection/Modes/Democracy/GameKnights.Selection.Modes.Democracy.Razor/Popups/HostGamesPopup.razor` line 18: the "full" and "places kept" words become the approved lines, once finding 1 is settled. Someone already on the Reserves List needs their own line.
3. I found no "Offering isn't open yet" or "Offering has closed" line in its `src/`. Both need adding.
4. `GameNightPage.razor` line 90: "Leave the reserves" is "Leave the Reserves List" on the board.

Open findings: 1
