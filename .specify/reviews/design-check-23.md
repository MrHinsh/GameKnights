# Design check: request 23, "Open the spare seats" (#139), after integration, re-checked

Checked: the real canvas, `docs/design-canvas`, uncommitted, with design 23 approved by Martin. All 37 boards were rendered beside the approved draft and compared. `EXAMPLE-DATA.md`, `README.md`, `canvas.json` and `pages.md` were read or compared.

## Findings

None.

## The earlier finding

Five boards were taller than their slots in `canvas.json`. Fixed, and all 37 boards measured again at their slots' own widths:

| Board | Slot height | Board height |
| --- | --- | --- |
| `game-nights/core/Organise.html` | 15900 | 15752 |
| `game-nights/core/NightPage.html` | 36000 | 35876 |
| `game-nights/core/Tables.dc.html` | 20400 | 20230 |
| `selection/modes/democracy/SheetView.dc.html` | 29400 | 29260 |
| `seating/core/BuildTables.dc.html` | 6400 | 6274 |

## Checked and right

- **Same as the approved draft (compared file by file):** every board, `EXAMPLE-DATA.md`, `shell.js` and `shell.css`. `data.js` differs only by the duplicate `hannah` key; the one left, at line 40, has the full name. The rendered text of all 37 boards is identical, so the earlier checks of the words and seat figures still hold.
- **Register:** the rows for Nights, Night page, Tables, Organise, Sheet view, Build tables and Notifications name design request 23 with its approval date. The Night page and Organise rows now say one main button.
- **`pages.md`:** unchanged, and right. No page was added, renamed or moved.
- **`canvas.json`:** parses, lists all 37 boards. No board is cut off, no two slots overlap, and no board crosses a section heading. The Night page ends at 40500, and the next heading is at 40600.
- **Phone heights, in 844 px screens, tallest frame:** Sheet view 5.80, Tables 4.42, Notifications 3.26 and Organise 1.69 (limit 6); Night page 3.58 and Build tables 2.19 (limit 4). No board is over 6.
- **Console:** no errors.

## Notes, not counted

- "No table yet" is also sent to Ben, who goes first and has a table. Martin has approved the design as drawn.

Open findings: 0
