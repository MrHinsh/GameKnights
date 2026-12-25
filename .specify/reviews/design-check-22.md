# Design check: design request 22, how Build tables shows someone on any game, as integrated (re-check)

The uncommitted changes in `docs/`, against main at 47bc3d11 and the approved proposal (`gallery/dc22`). The coordinator reports it approved on 2026-12-22, with the "Not for me" part.

## Findings

None.

## The earlier findings

1. **The organisers' guide: fixed.** `docs/guides/organisers.md` is as it is on main. The seating spec's #113 notes cover the difference.
2. **"No picks" in the seating spec: fixed.** `docs/specs/seating/behaviour.md` lines 36-37 now say that "Any game" and "No picks" come with #113, and that until then someone who chose nothing shows "Didn't vote", as the page does today. Its neighbours, lines 17-19 and 34-36, are unchanged and agree with it.

## What was checked and is right

- **It is the approved proposal.** `BuildTables.dc.html`, `BuildTables.js` and `shell.js` are identical to it. `data.js` differs only by the help line of design request 21.
- **The approved frames are unchanged** in words and size, apart from the text colour in Not seated that came with the proposal. The new content is the two what-if frames and their notes.
- **Rendering.** `node --check` passes for the three scripts, and no frame overflows sideways, phone or desktop.
- **Slot.** The board is 6,153 px in its 6,200, and overlaps nothing.
- **Phone height.** The tallest phone is 2.2 screens; the limit for Build tables is 4.
- **Register.** The Build tables row (`docs/design-canvas/README.md` line 113) records the approval and is tagged NEW, as are the what-if frames.
- **Agreement on any game.** The board, `EXAMPLE-DATA.md`, `docs/specs/seating/behaviour.md` and `docs/specs/rules.md` "Any game or picks" say the same: last, no points, never placed at a "Not for me" game by a method, and still seatable there by hand.
- **Names.** No page or route changes, so `pages.md` is not affected.

## Notes, not counted

- The controls were used in the proposal check, not again here, because the script is identical.
- "Didn't pick" stays on a table badge for someone with picks who did not pick that game. "No picks" is for someone who chose nothing. They are different facts.
- When #113 ships, `docs/guides/organisers.md` lines 67-69 need any game and "No picks".
- The open question about reserves and offering (`design-analyze-21.md`) does not affect this design.

Open findings: 0
