# Design check: design request 13, a choice stays in its cell on Sheet view

The integrated canvas in the working tree, uncommitted. Approved by Martin for Sheet view only: "The only fix we need is that the sheet cells stay where they are. So if someone just picks a 3rd it sits at 3rd and does not move up. On the sheet view it's their own responsibility to fix it." My picks and the Night page do not change, and that is not a finding.

## Findings

1. **Six section titles in `docs/design-canvas/canvas.json` were not moved with their boards.** The boards below Sheet view moved down by 2,600, but the `y` of their sections in `pages` did not. Each title now sits 2,900 above its own boards, level with the section before; "Core · Seating" (45200) falls inside the Sheet view board, which ends at 47,500. Set each title 300 above its boards, as everywhere else:

   | Section | `y` now | `y` should be |
   |---|---|---|
   | `seating/core` | 45200 | 47800 |
   | `library/core` | 52100 | 54700 |
   | `hosts/core` | 56600 | 59200 |
   | `notifications/core` | 60300 | 62900 |
   | `membership/core` | 67900 | 70500 |
   | `stats/core` | 76300 | 78900 |

## What was checked and is right

- **The board is the approved drawing.** `SheetView.dc.html` and `shared/data.js` are identical to the proposal in `gallery/dc13`, and no other board file changed.
- **The rule is drawn.** Phone 5 and the second desktop show "Choose…" in the 1st and 2nd cells and Sankoré in the 3rd. The note says Clear empties that cell only and nothing moves up.
- **Slots.** Measured from the repo with its real fonts, all 37 boards fit their slots, Sheet view included (8,300). The tightest is still Backups, with 9 px to spare. No two boards overlap.
- **Rendering.** No console errors on Sheet view, and no sideways overflow in any of its 7 frames. Its phone frames are 2.8 to 3.4 screens (limit 4 for the Night page).
- **Register.** The Sheet view row records design request 13, approved 2026-12-22.
- **`EXAMPLE-DATA.md`** describes Sam with only a 3rd, names the two frames that draw it, and agrees with `sam28Third` in `data.js`.

## Re-check after the fix

Finding 1 is resolved in the working tree. The six section titles have the values above. All 11 section titles sit 300 above their own boards and at least 100 below the section before, so none overlaps a board. No two of the 37 boards overlap.

Open findings: 0
