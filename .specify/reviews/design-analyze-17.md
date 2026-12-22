# Design analyze: designs 14, 17 and 18

The working tree, uncommitted (`docs/specs/lexicon.md` left out, as its change is not part of these designs). Checked against `docs/specs` (all systems), `rules.md`, `lexicon.md`, `docs/guides`, `docs/design-canvas`, the root README and the READMEs under `src/`. `design-analyze-14.md`, `-17.md` and `-18.md` hold the same text.

## Findings

None.

## The earlier findings

1. **A host being unable to withdraw: fixed.** `docs/specs/game-nights/behaviour.md` lines 26-28 now mark Sheet view's way in, leaving the Reserves List and the host rule "(all with #113)".
2. **"You're done" and any game: fixed.** Lines 29-30 say "3 picks, or on any game (#113)", and what the hero shows in place of picks.
3. **The any game rule and the strategies: fixed.** `docs/specs/rules.md` line 81 says "Borda and STV seat these people after everyone with picks", and line 129 "People who did not vote, and are not on any game, stay unseated." By hand still proposes nothing (line 124), so the three now agree. The coordinator reports that Martin approved this wording.

The edits contradict nothing else in `docs/specs`, `docs/guides` or `docs/design-canvas`.

## What agrees

- **Any game (17).** `rules.md` lines 80-83, `docs/specs/selection/behaviour.md` lines 47-49 and the boards say the same: any game or picks, never both; no points; seated after the people with picks; never at a game marked "Not for me"; able to fill a short table. All are marked #113.
- **Tutorial link (14).** `selection/behaviour.md` line 50, `docs/guides/members.md` line 33, `docs/guides/hosts.md` line 38 and `rules.md` agree. The built card already shows the link, without the ↗.
- **Withdrawing (18).** The boards, the Help note and #113's own rules agree on the Reserves List and on hosts.
- `pages.md` and the root README need no change. `docs/guides` do not mention Sheet view, so any game and withdrawing there wait for #113.

## Notes, not counted

- `docs/guides/members.md` line 33 and `docs/specs/game-nights/behaviour.md` line 47 run past the wrap width of the lines around them.
- `docs/specs/seating/behaviour.md` line 33 ("what they voted for or "Didn't vote"") and Build tables' board do not yet say how someone on any game shows in Not seated. That needs a design before it is built.
- Only Sheet view shows a way off the Reserves List. #113 has "Leave the reserves" on Nights, which no approved board draws.

## Code-side items for the builder

1. **Tutorial link (14):** `src/Library/GameKnights.Library.Razor/GameCard.razor` line 76 shows "Tutorial" on its own line after the teaching choice. The board puts "Tutorial ↗" at the end of the details line, labelled with the game's name and "(opens in a new tab)". #113's Sheet view popups need the same card.
2. **Any game (17), with #113:** a state on the person's attendance, beside the ballot. Setting it clears picks and OK marks and keeps "Not for me" marks; a pick or an OK clears it; withdrawing clears it. The API, `get_my_picks`, `set_my_picks` and `get_sheet_view` need to read and set it. Its name in the API, the tools and the data is not the screen's words, so it needs the blind Screaming Architecture check in `AGENTS.md` before it is proposed.
3. **Table building (17):** Borda and STV seat only from ballots, and drop a game that is short of its minimum before anyone else is placed. They must be given the people on any game, check whether those people can fill a short table before dropping it, seat them after everyone with picks, keep them from games marked "Not for me", and still apply the policies. Someone on any game has ranked nothing, so "Newcomers off heavy games" still applies to them.
4. **Counts (17):** `DashboardScreen.cs` line 64 and `NightControlScreen.cs` line 122 count people with ranked picks as having picked. Any game counts too. Stats leave these people out of "Got their pick".
5. **Withdrawing (18), with #113:** the sheet needs to know whether the person hosts, whether they are a reserve and in what place, and whether anyone is on the Reserves List. #113's worktree still says the Night page is the only place to withdraw (`game-nights/behaviour.md` line 40, `selection/behaviour.md` line 48), and calls the button "Leave the reserves" where the board says "Leave the Reserves List".
6. **READMEs under `src/`, once built:** `src/Seating/TableBuilding/Borda/README.md` line 27 and `Stv/README.md` line 28 say people who didn't vote stay on the Not seated yet list; add the people on any game.

Open findings: 0
