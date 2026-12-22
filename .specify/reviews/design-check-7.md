# Design check: design 7, the Collection Help card

Proposal `dc/proposals/CollectionHelp.html` against `docs/design-canvas/library/core/Collection.dc.html`.

## Findings (defects in the drawing)

None.

## What was checked

- **Only the intended change.** The diff is the title and asset paths of the proposal copy, `help: 'collection'` added, and the Help card row above the frames removed. Everything else is the same.
- **In every frame, once.** All 4 frames (2 desktop, 2 phone) hold exactly one Help card, directly under the "Collection" heading, as `withHelp` in `shared/shell.js` places it on the other pages.
- **Words.** `D.help.collection` is word for word the Help note in `EXAMPLE-DATA.md`. It holds the same five sentences as the removed card, as a paragraph instead of a bulleted list.
- **Overflow.** No phone frame overflows at 390 px, and no desktop frame at 1280. The board is as wide as the approved one.
- **Phone height.** 1,134 px of content, 1.3 screens of 844 (limit 6). It was 1,072.
- **Console.** No script errors. The only errors are two 404s for font files (`OutfitVariable.woff2`, `InterVariable.woff2`), which the preview copy lacks; the approved Notifications board on the same server asks for the same missing files. `InterVariable.woff2` was confirmed in the repo. Measurements were therefore made in fallback fonts.

## To reconcile when integrated (not open findings)

1. `docs/design-canvas/library/core/Collection.dc.html`: restore the page `<title>` and the `../../` asset paths; move the old board to `docs/archive/design-canvas/`.
2. `docs/design-canvas/README.md`: add the approval to the Collection row of the register.
3. `docs/design-canvas/canvas.json`: no size change needed; the board is 3,584 px high at 1,360 wide and has 3,800.

## Re-check of the integrated design

Commit 56feb2b5, approved by Martin. No findings.

- **Matches the approved proposal.** `library/core/Collection.dc.html` differs from `CollectionHelp.html` only in the page title and asset paths.
- **Renders cleanly.** Served from the repo, with its real fonts: no console errors, one Help card straight under the heading in all 4 frames, no overflow. Phone height is 1,134 px, 1.3 screens (limit 6).
- **Canvas.** No two boards overlap in `canvas.json`; Collection fits its 3,800 px.
- **Register and words.** The README's Collection row records design request 7. `D.help.collection` and `EXAMPLE-DATA.md` hold the same words.
- **Note: the old board was not archived.** README rule 3 says a superseded board moves to `docs/archive/design-canvas/` in the same commit. This board was edited in place, as the commits for #137 also did, so its earlier form is only in git history. Reported for the record, not counted.

Open findings: 0
