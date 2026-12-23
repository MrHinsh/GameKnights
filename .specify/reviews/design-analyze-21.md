# Design analysis: design requests 20 and 21 (re-check)

Main has no spec, plan, data model, contracts or tasks for these: `specs/` there holds only #52. Reserves and Sheet view belong to #113, so its artifacts were read in its worktree (`.claude/worktrees/nice-poincare-ff0ebd`, at 19950b7f, read 2026-12-23 at 10:50), with `docs/specs`.

The earlier finding asked whether reserves also get free places while games are being offered. The coordinator reports Martin's answer as "Yes, during offering", and that Martin approved three changes on 2026-12-23: kept places are given out when offering or picking reopens, the "free places are kept" line leaves Host games, and Nights says "gets the next place that frees up". The rule is written, not yet committed, in `docs/specs/game-nights/behaviour.md` lines 29-32.

## Findings

1. **#113 still gives free places only while voting is open.** The coordinator says its worker is waiting for Martin to approve its spec text. Its worktree lists the change in `.specify/reviews/spec-changes-to-propose.md` (line 22), but no artifact had changed when I read them. In `specs/113-sheet-view-for-democracy-nights-replace`:
   - `spec.md` lines 110, 114, 126 and 145 (FR-008);
   - `data-model.md` lines 81, 89, 143 and 146;
   - `plan.md` lines 73 and 122;
   - `research.md` line 41;
   - `contracts/api.md` line 102;
   - `quickstart.md` line 26 (S9);
   - `tasks.md` lines 154, 160 (T045) and 168 (T050);
   - `item.md` lines 44, 138, 152, 221 and 311.

   Its own copies of the docs say the same: `docs/specs/rules.md` lines 20-28, `docs/specs/game-nights/behaviour.md` lines 139-149 and `docs/guides/members.md` line 36. So does the code: `GameNightsApplication.cs` lines 219 and 385, `GivePlacesWhenVotingOpens.cs` line 19 and `Scheduling.cs` line 250.
   The removed Host games line is still there too: `docs/specs/selection/behaviour.md` line 54, `src/Hosts/GameKnights.Screens/ScreenWords.cs` line 22, and the tests `tests/E2E/SheetOwnCardsTests.cs` line 708 and `tests/E2E/SheetViewDefaultTests.cs` line 428.

## The earlier findings

1. **Kept places when a step reopens: settled.** `docs/specs/game-nights/behaviour.md` line 32 says the reserves get them at once, in order, for offering and picking alike.
2. **"Participant limit": fixed.** Line 29 says "attendee limit", the lexicon's term.

## What agrees

- **After picking closes**, the rule and FR-008 match: nobody moves up, the place is kept for the reserves, and an organiser signs one up. The rule leaves out that anyone can take a free place once the list is empty; that is no contradiction.
- **Offering a game:** a reserve who gets a place is coming, and someone coming may offer a game (FR-008).
- **Main's other docs:** `docs/specs/rules.md` line 18 and `docs/specs/game-nights/behaviour.md` line 117 say a sign-up past the limit is refused. That is today's behaviour, and the new rule is marked #113, so they do not conflict.
- **The "You have a place" message** needs no change of words.
- **The three refusals** `night-full`, `already-waiting` and `people-waiting` still stand, and no refusal needs a new name. `people-waiting` is still needed for sign-ups after picking closes.
- **Design 20** changes no spec, contract or task, and none of this affects design 22.

## Notes, not counted

- The rule sits under "Night page". In #113's copy of the page the same rule is under "Registrations". When #113 merges, keep one, not both.
- `docs/specs/notifications/behaviour.md` line 12 names the event `ReserveGotPlace`. #113's spec now calls it `WaitingListChanged`, with the message `PlaceOnNight`. #113's own `docs/specs/rules.md` line 22 still has the old name too.

## Code-side items for the builder

Not counted.

1. Free places need to be given while the host call is open, and when it opens or reopens. Any new or renamed event or contract (`INightVotingState` and `VotingOpened` speak only of voting) needs the blind Screaming Architecture check first.
2. Tests need a reserve who gets a place during offering and then offers a game, through the screen, the API and MCP.
3. #113 has committed new work since I listed its Host games, Notifications and "Leave the reserves" wording items, so those need reading again there. I did not re-check them.

Open findings: 1
