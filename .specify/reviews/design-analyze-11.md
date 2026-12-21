# Design analyze 11 (re-analysis) · #137 · canvas (A1, B1, B2) against docs/specs

README rule 7 applied: step words on screen ("Offering games", "Picking games", "Building tables", "Tables out") against system terms (host call, voting, table building, published tables) are not conflicts; the lexicon now maps them (Step).

## The nine earlier findings, against the updated specs

1. Phase schedule required, with defaults 13 days/09:00, 5 days/20:00, day before/20:00, tables out by 17:00: `rules.md` (Phases), `lexicon.md` (Phase schedule), `membership/behaviour.md` (Club settings), `game-nights/behaviour.md` (Phase schedule). Matches Club settings and Night control. **Resolved in docs/specs.**
2. Publishing no longer closes phases, and is refused while voting is open ("voting-open"): `rules.md`, `seating/behaviour.md` (Publishing), `selection/behaviour.md` step 6, `notifications/behaviour.md`. **Resolved.**
3. Build tables opens only once voting has closed; "voting-open" on every building and publishing operation and tool: `rules.md`, `seating/behaviour.md`, `seating/README.md`. **Resolved.**
4. Tables out by: club default plus per-night change, shown to members, a "Tables not out yet" reminder to organisers; fields on `PUT /api/club/defaults` / `set_club_defaults` and `PUT /api/game-nights/{id}/schedule` / `set_night_schedule`. **Resolved.**
5. Close now from Organise (asks first); Night control changes one night's times and keeps Reopen; extend removed and folded into `set_night_schedule`; `open_phase` kept as API/MCP with no screen: `rules.md`, `game-nights/behaviour.md`, `game-nights/README.md`, `selection/README.md`. **Resolved in docs/specs.**
6. `get_organiser_dashboard` and its API return, during voting, how many have picked and who hasn't: `game-nights/README.md`, `game-nights/behaviour.md` (Organise). **Resolved.**
7. Closing a phase early opens the next at once, overriding its scheduled open: `rules.md`, `selection/behaviour.md`. Matches B1. **Resolved.**
8. Scheduled phase changes audited as "The schedule" / "Automatic": `rules.md`, `membership/behaviour.md`, `selection/behaviour.md`, `game-nights/behaviour.md`. Matches the audit rows. **Resolved.**
9. Every night, every mode (Ranked choice included), runs the same four steps; every mode declares host call then voting; lexicon maps the screen words: `rules.md` (Phases), `lexicon.md` (Step), `selection/behaviour.md`. **Resolved.**

## Handed to the #137 build (product code and its READMEs; they change with the code, under the item)

1. **`src/GameNights/README.md` still says the old rules** — line 19 "With no schedule, the default, nothing closes until an organiser closes it"; line 37 "extends it to a time or until closed by hand", close now from Night control; line 55 and line 73 list `/extend` and `extend_phase` and lack `set_night_schedule`; line 71 does not say the dashboard returns who hasn't picked. Contradicts B2, Organise and Night control. The edit was refused by the guard ("product code ... this branch has no item"). **Fix:** apply the docs/specs wording there under an item.
2. **`src/Selection/README.md:7`, `src/Selection/Modes/README.md:7`, `src/Selection/Modes/Democracy/README.md:7`** still speak of "manual close" ("none for manual close", "absent for manual closes", "close/manual settings"). Every phase now has a scheduled close. Same guard. **Fix:** remove the manual-close cases under an item.
3. **Journey list `tests/Architecture/ParityTests.cs`** still holds `extend_phase` / `/extend` and has no `set_night_schedule`, and places close-now on Night control rather than Organise. Parity is not consistent until it changes (out of this edit's scope). **Fix:** update the journey list with the code.
4. `docs/guides/organisers.md`: reworded to the four steps, the schedule, Organise's next-step button and Night control's times and Reopen. **Resolved.**

## Note (word only, not counted)

- `lexicon.md` lists "Schedule" as an avoided word for *series*; Club settings' card is titled "Schedule" for the phase schedule. Rule 7 allows it.

Items 1–3 above are code-side and go to the #137 builder in the hand-off; nothing in docs/ or the canvas conflicts.

Open findings: 0
