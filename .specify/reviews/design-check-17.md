# Design check: design requests 14, 17 and 18, integrated together

14 is the "Tutorial ↗" link on offered games' cards, 17 is "Any Game (No Preference)", and 18 is withdrawing from Sheet view and leaving the Reserves List. The canvas is in the working tree, uncommitted. The coordinator reports that Martin approved all three, having been shown the pictures, the three any game proposals and the `rules.md` wording. `design-check-14.md`, `-17.md` and `-18.md` hold the same text.

## Findings

None.

## The earlier finding

1. **The new 31 December phones in `EXAMPLE-DATA.md`: fixed.** Lines 411-415 now say the night is drawn on "Phones 3, 4, 5, 7, 9 and 10 and the third desktop", Sam is Host 04 on "Phones 5, 7 and 10, the third desktop", and the "Host games" card ends the column on "Phones 3, 4 and 9". That is what the frames draw.

## What was checked and is right

- **The merge kept everything.** Every line the three proposals added is in the integrated files, apart from the few lines two designs both changed (Sheet view's "Picking" note and the Night page's "four steps" note), which hold both changes. 17's Phone 8 is Phone 11, in the label and the note.
- **Frames.** All 30 Night page frames and 10 My picks frames are drawn exactly as in `dc14`. Home, Join name, Nights, Host games, Build tables and Collection draw as before. Sheet view has 15 frames: 11 phones in order and 4 desktops.
- **The designs work together.** The Choice popup has "Any Game (No Preference)" first with no tutorial link, then the games with theirs. Every 28 December frame where Sam is coming shows 43.
- **Slots.** Measured from the repo with its real fonts, all 37 boards fit. Sheet view has 138 px to spare, the Night page 67, My picks 267. The tightest is still Backups, with 9.
- **Overlaps and titles.** No two boards overlap. All 11 section titles sit 300 above their own boards and at least 100 below the section before.
- **Phones.** No Sheet view, Night page or My picks phone overflows, and their heights are within the rule (at most 3.6 screens for the Night page and Sheet view, limit 4; 3.0 for My picks, limit 6).
- **Nothing moved since.** No board, shared file or `canvas.json` has been written since these measurements; only `EXAMPLE-DATA.md` has.
- **Console.** `shell.js` and `data.js` parse, and Sheet view draws with no errors.
- **Register.** The Sheet view, Night page, My picks and Nights rows each record their part, approved 2026-12-22.
- **`EXAMPLE-DATA.md`** otherwise agrees: the Help note, the tutorial links, Sam on any game, and the three "Can't come?" frames.

Open findings: 0
