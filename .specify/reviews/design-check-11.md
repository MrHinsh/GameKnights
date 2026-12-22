# Design check 11 · #137 · A1, B1, B2 (the night's four steps) · re-check

Working copy: `scratchpad/gallery/dc/` against `docs/design-canvas/` (proposals/ not counted), with the working-tree
changes to `docs/specs/` and `docs/guides/organisers.md`. Independent re-check after the 15 findings of the first check.

## The 15 earlier findings

1. Hero step 0 "Picking opens": fixed (28 Dec `opens: 'Wednesday 23 December at 20:00'`, no fallback to `closes`).
2. Tables-out hero: fixed on the board ("You're at Table 1: Galactic Cruise." / "Hosted by Hannah · with William and
   Katie", matching `build.seating`). The EXAMPLE-DATA half is still open: see new finding 2.
3. HostGames intro `${H.label}`: fixed (string concatenation).
4. HostGames `picked: false` / viewer: fixed (picks passed from `coming28[0]`, viewer Hannah, as EXAMPLE-DATA:221).
5. Organise draws all four steps: fixed (Step 2 plus close sheet, and Step 1, 3, 4 frames).
6. Home short form: fixed ("picking closes Sun 27 Dec, 20:00 · tables out Mon 28 Dec, 17:00").
7. Night control Step 4: fixed on desktop and phone; Step 3 row reads "Opens when picking closes …".
8. Night control "Reopen": kept, as the approved design keeps Reopen; specs (game-nights behaviour, rules) and the
   organisers' guide describe it. Closed.
9. Vote/voting words on member and organiser screens: fixed. Only code identifiers remain (`votersSheet`,
   `data-voters`, `sv-vote`, `me.voted`), which are not shown.
10. Sheet view board text: fixed; only the kept column headers and sheet intro remain (Martin's question).
11. Build tables Which-night sheet wording: fixed ("opens once" gone).
12. Build tables before picking closes: fixed (new "Before picking closes" frame with `tableBuilding`).
13. Tables-out figure: fixed ("Tables are out: 13 tables."; Organise Step 4 the same).
14. data.js comments: fixed.
15. EXAMPLE-DATA "Host nominations": fixed.

Also checked: Club settings schedule (13 days before 09:00; 5 days before 20:00; day before 20:00; day at 17:00)
matches specs (rules.md, selection/game-nights behaviour, lexicon) and the guide; "Can't come?" beside "You're
coming ✓"; "You're done" after 3 picks; one line and one button per hero step; Organise one button per step;
Build tables only after picking closes (canvas, seating spec "voting-open"). Specs use system terms (host call,
voting, phase) mapped by the lexicon's Step entry; they are not screens, so not counted.

## Findings

1. **docs/guides/organisers.md** (an organiser-facing guide that describes the screens) still uses the old words
   and now contradicts the canvas and the specs:
   - :62 "Open **Build tables** once voting has closed." → "once picking has closed".
   - :67 "**Voters** for any game" and :68 "Didn't vote" — Build tables now says "Who wants this" and no picks
     (BuildTables.js). → use the board's words.
   - :99 "Publishing … closes the host call and voting for good." — contradicts seating/selection specs and rules
     ("Publishing closes no phase; both have already closed"). → "Publishing shows the tables to everyone and tells
     people their table; the night's steps are then locked."
   - :57, :134 "nominate a game for them" / "nominate for a member" → "offer a game for them" / "offer a game for a
     member".
2. **EXAMPLE-DATA.md, Sam's 28 Dec table** — the hero names "Table 1: Galactic Cruise" but EXAMPLE-DATA never
   numbers the 28 Dec tables or says Sam is at Table 1 (it only lists Galactic Cruise first, Hannah, Sam, William,
   Katie). Old finding 2 asked for this. **Fix:** add "Sam sits at Table 1, Galactic Cruise (hosted by Hannah, with
   William and Katie); tables are numbered in board order" to the 28 Dec build paragraph, and confirm the Tables
   page numbers them the same way.

## Question for Martin (not a finding)

- Sheet view keeps "Nominations", "Voting", "Host Nominations Only", "General Sign-up & Voting" and the sheet's own
  intro text because it copies the club's sheet. Keep it as the one exception to A1?

## Fixed after this check

1. docs/guides/organisers.md: "picking has closed", "Who wants this", "Didn't pick", publishing closes no step, "offer a game" (lines 57, 62, 67-68, 99, 134).
2. EXAMPLE-DATA.md numbers the 28 Dec tables Table 1 to 13 in build order (Sam at Table 1, Galactic Cruise, with Hannah, William and Katie), the same rule Tables uses for 14 Dec (index + 1).

## Re-check after approval (integrated folder, commit 4b85c0b2)

docs/design-canvas is identical to the checked working copy (every file compared, line endings aside; proposals/ excluded). All 37 boards loaded with frames and no undefined or unfilled text in the last browser pass. No new findings.

Open findings: 0
