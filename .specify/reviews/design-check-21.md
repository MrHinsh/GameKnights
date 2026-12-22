# Design check: design requests 20 and 21, as integrated (re-check)

The uncommitted changes in `docs/`, against main at 47bc3d11 and the approvals of 2026-12-22 as the coordinator reports them: 20, Sheet view may stay at about 5 phone screens (register only); 21, five texts, word for word. `docs/specs/lexicon.md` is left out.

## Findings

None.

## The earlier findings

1. **Host games' slot: fixed.** `docs/design-canvas/canvas.json` line 192 is 3,600; the board is 3,564 px high. It ends 100 px above the next section title.
2. **Other phone rows on Notifications: fixed.** Only "You have a place" is taller (65 px to 138 px). Every other row is the height it was, in all four phone frames.
3. **Host games and Sheet view: fixed.** The sentence that tied the lines to Sheet view is gone.
4. **Closed offering: fixed.** `docs/design-canvas/EXAMPLE-DATA.md` line 169 has the board's words.
5. **NEW: fixed.** The Host games note has the tag, and the Host games, Night page and My picks register rows say NEW and what it covers.

## For Martin

1. Three of the approved lines promise something the planned system does not do: see `design-analyze-21.md`, finding 1.

## What was checked and is right

- **The five texts** match the approved words exactly:
  - "You have a place" help: `data.js` line 110, `EXAMPLE-DATA.md` line 77 and `docs/specs/notifications/behaviour.md` line 12;
  - before offering opens: `HostGames.html` line 42;
  - free places kept for reserves: line 44;
  - the night is full: line 45;
  - already a reserve: line 46.
- **Design 20:** no Sheet view board change. The register (line 107) records the exception, its approval and the reason, as rule 9 asks.
- **Nothing lost.** All 37 boards were drawn again from main and from the working tree. Only Host games, Notifications and Build tables differ. The four Host games frames are the same.
- **Rendering.** No console errors on Host games, and no frame on either board overflows sideways, phone or desktop.
- **Slots.** Every board fits its slot, and no two slots overlap.
- **Phone heights** (limit 6 screens): Notifications is at most 3.2 screens and Host games 3.3.
- **`docs/specs/notifications/behaviour.md` line 12** says the row "comes with reserves, #113", which covers its help line. The guides do not mention it, so nothing disagrees.
- **Names.** No page, route or parent changes, so `pages.md` is not affected.

## Notes, not counted

- The Night page and My picks boards themselves have no NEW tag for requests 14, 16, 17 and 18; only their register rows do. Rule 6 speaks of a tag "on a board". That is outside these requests.
- Sheet view's drawn phone pages are up to 3.4 screens, because the board shows only the first cards. The register's "about 5" is the coordinator's figure for the built page; I did not measure the built page.
- The card is notes only: no frame draws any of these lines except "Offering has closed".

Open findings: 0
