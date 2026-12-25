# Design check: design requests 20 and 21, as integrated (re-check)

The canvas at e60fdb07 plus three uncommitted changes the coordinator reports as approved by Martin on 2026-12-23 ("Approve all three"): reserves get kept places when offering or picking reopens; the "free places are kept" line leaves Host games; Nights says "A reserve gets the next place that frees up". The rule is in `docs/specs/game-nights/behaviour.md` lines 29-32. `docs/specs/lexicon.md` is left out.

## Findings

None.

## The earlier findings

1. **Nights said a reserve is "offered" the place: fixed.** `docs/design-canvas/game-nights/core/NightsList.dc.html` line 44 now has the Night page's words (`NightPage.html` line 85, `shared/shell.js` line 231).
2. **The "free places are kept" line: removed, and rightly.** Kept places are given out as soon as offering or picking reopens, so there is no moment when offering is open and places are being kept. Nothing else in `docs/` on main refers to the line, and the register row (`docs/design-canvas/README.md` line 95) records its removal.
3. **From the passes before:** Host games' slot, the other phone rows on Notifications, the Sheet view sentence, the closed-offering words in `EXAMPLE-DATA.md` and the NEW tags were all fixed, and still are.

## What was checked this time and is right

- **Only what was approved changed.** The diff holds the three changes and the register row, nothing else.
- **The four lines left on Host games** (`HostGames.html` lines 42-45) are word for word as approved.
- **Rendering.** Nights and Host games draw with no console errors. Their frames have the same sizes and amount of text as at 47bc3d11, before design 21.
- **Slots.** Host games is 3,512 px high in 3,600, and Nights 3,103 in 3,200.
- **Agreement with the rule.** The Night page, its hero on the 31 December night, Nights, Host games and the "You have a place" help all agree with it. So do Sheet view lines 178 and 179: "Your place is kept for the reserves" and "The reserves below you move up".
- **Night control's "Reopen"** (`NightControl.dc.html` lines 30 and 46) needs no change: it says nothing about reserves.
- **Names.** No page, route or parent changes, so `pages.md` is not affected.

## What was checked before and is right

- **"You have a place" help** is as approved in `data.js` line 110, `EXAMPLE-DATA.md` line 77 and `docs/specs/notifications/behaviour.md` line 12.
- **Design 20:** no Sheet view board change. The register (line 107) records the exception, its approval and the reason, as rule 9 asks.
- **All 37 boards** were drawn for e60fdb07: every board fitted its slot, no slots overlapped, and only Host games, Notifications and Build tables differed from 47bc3d11.
- **Phone heights** (limit 6 screens): Notifications is at most 3.2 screens and Host games 3.3.

## Notes, not counted

- The Night page and My picks boards themselves have no NEW tag for requests 14, 16, 17 and 18; their register rows give the scope. The coordinator has left this for now.
- Sheet view's drawn phone pages are up to 3.4 screens, because the board shows only the first cards. The register's "about 5" is the coordinator's figure for the built page; I did not measure the built page.
- The Host games card is notes only: no frame draws any of these lines except "Offering has closed".

Open findings: 0
