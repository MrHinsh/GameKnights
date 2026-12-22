# Design check: design requests 15 and 16, the Host card's cells and a host's own choices

The integrated canvas in the working tree, uncommitted. The coordinator reports that Martin approved both, having been shown the picture, the Night page change, that a game in Game 2 stands in as the 1st choice, and the `rules.md` wording. `design-check-15.md` and `design-check-16.md` hold the same text.

## Findings

1. **`EXAMPLE-DATA.md` says the "Host games" card ends the Nominations column in every 31 December frame.** `docs/design-canvas/EXAMPLE-DATA.md`, lines 408-409: "Sheet view's Nominations column ends with the "Host games" card". The section now also covers Phones 5 and 7 and the third desktop, where Sam already hosts and the card is gone, as the board's own note requires ("Each button shows only while you have no card in that column"). Suggested wording: "Sheet view's Nominations column ends with the "Host games" card while the person looking hosts nothing (Phones 3 and 4), and its intro reads …".

## What was checked and is right

- **The boards are the approved drawings.** `SheetView.dc.html` and `shared/shell.js` are identical to `gallery/dc15`. `NightPage.html` and `shared/data.js` differ only in that the Wingspan list moved from the board to `data.js`. All 37 boards draw exactly as in `dc15`.
- **"who (1)"** on the Night page's 31 December desktop frame still opens "Who picked Wingspan (1)", Robin 1st, now from `data.js`.
- **Slots.** Measured from the repo with its real fonts, all 37 boards fit. Sheet view has 59 px to spare, the Night page 120. The tightest is still Backups, with 9.
- **Overlaps and titles.** No two boards overlap. All 11 section titles sit 300 above their own boards and at least 100 below the section before.
- **Rendering.** No console errors on the Night page or Sheet view.
- **Register.** The Night page row records design request 16 and the Sheet view row records 15 and 16, both approved 2026-12-22.
- **`EXAMPLE-DATA.md`** otherwise agrees with the boards: the 3rd-only frame is Phone 6; the picks, counts, order and "who" list for 31 December; and Sam as Host 04 and Participant 04 with Isle of Skye in Game 2.

## Re-check after the fix

Finding 1 is resolved. `EXAMPLE-DATA.md` now says the Nominations column ends with the "Host games" card while the person looking hosts nothing (Phones 3 and 4), which is what the frames draw.

Open findings: 0
