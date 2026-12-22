# Design check: design 9, any email can be turned off (re-check after fixes)

Proposals `dc/proposals/AnyEmailOff.html` against `docs/design-canvas/notifications/core/Notifications.html`, and `dc/proposals/MyAccountCount.html` against `docs/design-canvas/hosts/core/MyAccount.dc.html`.

## Findings (defects in the drawings)

None. The four earlier findings are fixed:

1. **Reminders with no row: fixed.** `AnyEmailOff.html` now has "Picking closes soon · 1st reminder", "2nd reminder" and "3rd reminder", one for each of the three messages in the spec and the code.
2. **Two rows for the same message: fixed.** "When a step opens or closes" is gone, so no message falls under two rows.
3. **Robin's email: fixed.** Both organiser frames show `robin@example.org`, the example data's value.
4. **My account fragment: fixed.** It is off the Notifications board. The count is drawn on the My account board, in `MyAccountCount.html`.

## For Martin to approve by name

- **Removing "When a step opens or closes".** He approved this row by name, and the proposal takes it out. Its openings are covered by "Offering opens" and "Picking opens", and the run-up to closing by the three reminders. No message says that a step has closed: `docs/specs/rules.md` says people are told when a phase closes, but the messages table and the code have no such message. If he wants one, it needs its own row.

## Existing approved row with no message behind it

- **"Organiser announcements".** Nothing in the messages table or the code sends it today, and `docs/specs/notifications/README.md` lists organiser messages as not here. It was decided on 2026-12-13 (FR-028a, T262, in the archive) and is not built, so the row is for a planned message.

## What was checked and is right

| Message | Row |
|---|---|
| Nominations open | Offering opens |
| Voting open | Picking opens |
| Voting closes soon (1st, 2nd, 3rd) | Picking closes soon · 1st, 2nd, 3rd reminder |
| You have a place (#113) | You have a place |
| Tables published | Tables published |
| No table yet | No table yet |
| Your seat changed | Your seat changed |
| Night moved | Night moved |
| Night cancelled | Night cancelled |
| Role changed | Your role changed |
| Tables not out yet | Tables not out yet (organisers) |
| Name claimed | A member claimed a name (organisers) |

- **Emails with no row, rightly.** The test email a system admin sends themself, and sign-in codes, which the sign-in service sends.
- **Rows for each person, counted in the drawn frames.** Member 13, organiser 15, name-only 12 (no "Your role changed", because only someone with an account has a role to change).
- **Count on My account.** "all 13 on" in all three frames, the same as member Sam's 13 rows.
- **Words.** "Offering", "Picking" and "Tables" follow the lexicon's screen words for the steps. The Help note's "reminder times" now has rows to refer to.
- **Nothing else changed.** Notifications differs from the approved board only in the rows, the organiser frames, the intro sentence and the proposal copy's title and paths. My account differs only in the count and the proposal copy's title and paths.
- **Overflow.** No phone frame overflows at 390 px and no desktop frame at 1280, on either board.
- **Phone height (limit 6 screens).** Notifications: member 2.7, organiser 2.9, name-only 2.7. My account: 2.4.
- **Console.** No script errors. The only errors are two 404s per page for font files the preview copy lacks; both files exist in the repo. Measurements were therefore made in fallback fonts.

## To reconcile when integrated (not open findings)

1. `docs/design-canvas/notifications/core/Notifications.html` and `docs/design-canvas/hosts/core/MyAccount.dc.html`: restore the page titles and asset paths; move the old boards to `docs/archive/design-canvas/`.
2. `docs/design-canvas/shared/data.js` (`notifyTypes`, 6 types) and `shared/shell.js` (`notifTypes` and two comments that say six): hold the new lists there once, by member, organiser and name-only. Both boards read them; the 13 typed into `MyAccountCount.html` goes back to a count taken from the list.
3. `docs/design-canvas/EXAMPLE-DATA.md`: "Notifications: 6 types … (My account says 6)" becomes the new rows and 13; add that Robin's notifications email is `robin@example.org`, which is listed only as a sign-in email today.
4. My account's words "for each step of a night" are approved and unchanged, but do not fit rows such as "Your role changed". The built page (`MyAccount.razor`) uses them too. An organiser's count is 15; the board draws only a member.
5. `docs/design-canvas/README.md`: the Notifications row, which names "When a step opens or closes" as approved, and the My account row for the count.
6. `docs/design-canvas/canvas.json`: Notifications has a height of 3,600; the proposal is 6,879 px high at 2,240 wide.
7. `docs/specs/notifications/behaviour.md`: the row names, that any email can be turned off, that organiser rows show only to organisers, "You have a place" from #113, and "Organiser announcements". It says a subscription needs an account, and `docs/specs/notifications/README.md` says no browser notifications without one; the approved name-only page already differs from both. "You have a place" is described there as an email only.
8. `docs/specs/rules.md`: "told once when a phase opens and once when it closes" has no closing message or row. Reword it, or add the message, as Martin decides.
9. `docs/guides/members.md` (its list of messages), `docs/guides/organisers.md` ("People are told when each step opens or closes"), `src/Notifications/README.md` and `src/Notifications/Channels/Email/README.md`.
10. The board's words and the built labels differ: "Night moved" and "Game night moved", "Night cancelled" and "Game night cancelled", "Your role changed" and "Your role in the club", and "Offering"/"Picking" for nominations and voting. README rule 7 allows screen words to differ from system terms, but these labels are what the page shows, so they change when the page is built, with `tests/E2E/MyPagesTests.cs` and `tests/Unit/Notifications/PhaseMessagesTests.cs`.
11. For the build, not the drawing: `MessageKind` on main has no "Tables not out yet", "No table yet" or "Organiser announcements"; "You have a place" exists only in the #113 worktree; and the settings list gives "A member claimed a name" to every member, not only organisers.

## Re-check of the integrated design

The working tree, uncommitted, approved by Martin, including the removal of "When a step opens or closes".

### Finding

1. **A comment still says there are six notification types.**
   - File: `docs/design-canvas/shared/shell.js`, line 209: `/* The six notification types. */`
   - Evidence: `D.notifyTypes` now holds 13, and line 23 of the same file was already corrected.
   - Suggested wording: `/* A member's notification types. */`

### What was checked and is right

- **Matches the approved proposals.** `Notifications.html` differs from `AnyEmailOff.html` only in the title, the asset paths and reading its three lists from `data.js`. `MyAccount.dc.html` needed no edit: it differs from `MyAccountCount.html` only in the title, the paths and taking the count from the list.
- **The count comes from the shared list.** My account shows "all 13 on" in all three frames, from `GK.notifTypes.length`.
- **Rows as drawn.** Member 13, organiser 15, name-only 12. Robin's email is `robin@example.org`.
- **Renders cleanly.** Served from the repo, with its real fonts: no console errors on either board and no overflow in any frame. Phone heights on Notifications are member 2.8 screens, organiser 3.1, name-only 2.8 (limit 6).
- **Every other board still draws.** All 37 boards were loaded after the shared files changed; none raised a script error or printed "undefined".
- **Canvas.** No two boards overlap in `canvas.json`. Notifications is 6,879 px high and has 7,000. The Membership and Stats sections moved down by 3,400 together with their boards.
- **README, EXAMPLE-DATA and data.js agree** on the rows, their order, the counts and who sees them. The old row name is nowhere in `docs/` outside the archive.
- **Notes, not counted.** The README's My account row does not mention the new count. As with design 7, the old board was edited in place and not archived.

### Seen in the sweep, not part of design 9

Some boards draw taller than their slot in `canvas.json`: Organise (7,028 px in 2,300), Night page (20,236 in 11,100), My picks (8,980 in 5,700), Build tables (3,496 in 2,700), Club settings (4,768 in 4,300) and Policies (6,266 in 6,200). Four Nights phone frames and one Series frame also reported sideways overflow. Neither set was looked at further; design 9 does not touch those boards.

## Second re-check, after the fixes

- **The `shell.js` comment: resolved.** Line 209 reads "A member's notification types."
- **`canvas.json`: no two of the 37 boards overlap**, and each section title sits above its own boards and below the section before it. Club settings, Organise, My picks and Build tables now fit their slots.

### Open finding

1. **Two boards are still taller than their slot.** This replaces "Seen in the sweep" above for board heights.
   - File: `docs/design-canvas/canvas.json`, `game-nights/core/NightPage.html` (`h` 19400) and `seating/core/Policies.html` (`h` 6200).
   - Evidence: at 1,780 px wide with the repo's real fonts, Night page is 20,236 px high and Policies 6,266, the same with and without a scrollbar. Shorter figures, such as 6,188 for Policies, may come from the gallery copy, which has no font files.
   - Suggested fix: set Night page to 20400 and move every section and board from Host games down by 1,000. Set Policies to 6300; nothing below it needs to move for that.

### Not design 9 findings

The Nights phone pill overflow and the My picks desktop pop-over cut-off are older defects in approved boards. Their fixes are being put to Martin separately.

## Third re-check: board heights

The open finding above is resolved. All 37 boards in `docs/design-canvas/canvas.json` were measured at their own width, served from the repo with its real fonts loaded.

- **Every board fits its slot**, with no scrollbar. Night page is 20,237 px in 20,400 and Policies 6,266 in 6,300. The tightest is Backups, with 9 px to spare.
- **No two boards overlap**, and each section title sits between the section before it and its own boards.
- **No console errors.**

Open findings: 0
