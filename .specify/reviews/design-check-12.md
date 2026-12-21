# Design check 12: #137 A2, A3, A4 (your table, You're done, hero first on a phone)

Working canvas `scratchpad/gallery/dc` compared with `docs/design-canvas` (design 11) and the approved proposal
`proposals/TableAndDone.html`. Changed: `shared/shell.js`, `game-nights/core/NightPage.html`,
`selection/participant-choice/ranked-choice/MyPicks.html`, `README.md`.

## Matches the proposal

- No seat: line, small text and "See all tables" are word for word the proposal's.
- Moved: the only change is the agreed one, Table 6: Planet Unknown, hosted by Alex, with Violet, you were at Table 1.
  Checked against `shared/data.js` `build.seating` order (1 Galactic Cruise, 2 Santa's Workshop, 3 Amun-Re, 4 Luthier,
  5 Greenwood, 6 Planet Unknown: Alex, Violet) and EXAMPLE-DATA line 285. Sam's Table 1 (Hannah, William, Katie) agrees.
- You're done card: markup, words, `role="status"`, `--ok` ring, `n.tablesBy` (Monday 28 December by 17:00) and
  `n.closes` (Sunday 27 December at 20:00) are the proposal's, on phone and desktop, above the ranked picks.
- A4 is carried as a note (the hero is first on a phone); the board already drew it, so no new frame. Agrees with the
  proposal's own A4 text.
- README register rows updated for NightPage (A2, A4) and MyPicks (A3). Theme roles only; no colour or font named.

## Findings

1. **`selection/participant-choice/ranked-choice/MyPicks.html`, You're done card** — the link
   "One more thing: do you know these games?" points at `#teach`, but the "Do you know these games?" section has no
   `id="teach"`, so the reference is broken (it was in the proposal too). **Fix:** give the teach section `id="teach"`.

2. **`game-nights/core/NightPage.html`, notes** — the new bullet "Once tables are out the hero says where you sit, with
   the host and who's with you…" repeats the existing bullet two lines below, "Once tables are out, the hero shows
   their table itself." Two statements of one rule. **Fix:** keep one: fold the seated / no seat / moved wording into
   a single "Once tables are out" bullet and drop the sentence from the "You're done" bullet.

3. **`shared/shell.js` hero (no seat) and NightPage note** — "Robin will find you a game when you arrive" names one
   organiser, but 28 Dec has two (Martin and Robin, EXAMPLE-DATA line 471), and the note itself says "the organiser".
   Board and note disagree on who. **Fix:** either "An organiser will find you a game when you arrive" in the hero, or
   record in EXAMPLE-DATA and the note which organiser is named (for example the night's organiser) and why.

4. **`EXAMPLE-DATA.md`** — the two new frames change the 28 Dec seating (no seat: Sam joins Olivia, Priya K. and Zach
   as 4 not seated, Table 1 seats 3; moved: Table 1 becomes Hannah, William, Katie and Table 6 Alex, Violet, Sam), but
   EXAMPLE-DATA records only the one build (13 tables, 40 seated, 3 not seated). The rule that numbers agree with
   EXAMPLE-DATA is not met for these frames. **Fix:** add a short "What-if frames on the Night page" entry giving both
   cases and the resulting counts.

5. **`shared/shell.js` hero (no seat)** — "More people picked than there were places" states one cause; Sam picked
   Galactic Cruise, which seats him in the build, and rules.md also leaves people unseated for hard rules (keep-apart,
   newcomers off heavy games) or not voting. As a fixed line it will be wrong for most unseated people. **Fix:** drop
   the cause, or show it only when that is the cause (see design-analyze-12, finding 2).

No other duplicates, stray colours, broken `GK.href` page names or inconsistent drawing found. Phone and desktop
frames are paired for each new case.

## Fixed

1. MyPicks: the teach section has id="teach".
2. NightPage notes: one bullet for once tables are out.
3-5. No-seat line names no organiser and gives no cause: "You don't have a table yet. An organiser is sorting it out; you'll get a message when you do." (Martin, 2026-12-21).
4. EXAMPLE-DATA records every what-if (no table yet, seated after publishing at Table 4 Luthier, game swapped to Space Cadets at Hannah's Table 1, moved to Table 6 Planet Unknown) and the Publish anyway names (Olivia, Priya K., Zach).

Re-checked in the browser: all 37 boards load with frames and no unfilled text; the Night page shows all five Tables out cases.

## Re-check after approval (integrated folder, commit 0e01978f)

docs/design-canvas is identical to the checked working copy (every file, line endings aside; proposals/ excluded). No new findings.

Open findings: 0
