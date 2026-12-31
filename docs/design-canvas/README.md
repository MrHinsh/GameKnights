# Design canvas

This folder is the single approved design for GameKnights: the state the product should be in.
Every board in it was approved by Martin, and it holds exactly one design for each screen.

## Rules

1. **Only approved designs live here.** No agent or worker adds, changes, moves or removes anything
   in this folder without Martin's approval in chat of that exact design. There are no drafts,
   options, candidates or DRAFT tags here.
2. **Unapproved designs live on their issue.** A design Martin has not approved yet goes only into an
   artifact on its item's GitHub issue, never into any file git can commit (see `AGENTS.md`). That is
   where he reviews it.
3. **Approval moves it in, replacing the old board.** Once approved, the design comes into its
   screen's folder under the screen's plain name (no `.v2`/`.v3`), and the board it supersedes
   moves to [`docs/archive/design-canvas/`](../archive/design-canvas/) in the same commit. Nothing
   is deleted.
4. <a id="reconcile"></a>**Every approved change is reconciled across the whole design before it is done.** In the same
   change:
   - apply it to every board it touches, not only the one shown;
   - update this register and `canvas.json`;
   - reconcile `docs/specs`, and the item's spec, plan, data model, contracts and tasks, then run
     `/speckit-analyze`;
   - update every README it affects (the root README and those under `src/`).

   The design is not approved-and-done until all of these agree. Superseded wording is rewritten,
   not left beside the new.
5. Every approved change is reconciled across the whole canvas before it is shown: each page board draws the page as it is, with every approved part in place in every frame where it applies. No frame or board exists only to show a feature. A shared part's board draws the pattern only and lists the pages that use it. Before anything goes to Martin, every board is checked against pages.md and every other board, and each conflict is fixed first.
6. **Tags.** **NEW** on a board means approved and not built yet. Anything untagged is built.
7. **The screens and the system are designed apart.** The design canvas is the UX spec: what each screen shows, and the words it uses for the club. The API, the MCP tools, the data and the code follow the API and system spec, not the UX spec. A screen's words or look may match the system's terms, but they don't have to. A club's theme may rename any label on screen (for example "Participant limit" for the system's attendee limit). Changing something visual changes no API operation, MCP tool, data or code unless the screen needs something the system doesn't yet do. The boards show SSBG, the club we're designing for now.
8. **No free text on Sheet view.** Sheet view has no free-text field. The feedback form is not on Sheet view.
9. **Phone height.** On a 390 px phone, the Night page, Members and Build tables fit within 4 screens, and every other page within 6. A page may go over only with Martin's approval, recorded in the register with the reason.

## Layout: core or extension

The folders follow the code's own layout (`src/<Capability>/<Slot>/<Name>/`, see
[design.md](../archive/design.md), Extension points), so a board's path says what it belongs to:

| Path | Means |
|---|---|
| `shared/` | Core: parts on every page (navigation, footer, save bar, lists, filters, loading) |
| `<capability>/core/` | Core: a screen of that capability, used whatever strategies a club chooses |
| `<capability>/<slot>/<name>/` | Extension: everything that strategy brings, together in one folder |

[`EXAMPLE-DATA.md`](EXAMPLE-DATA.md) is the one source of every example fact (club, people, nights, games and
picks); every board uses its values and no others.

`canvas.json` lays the boards out in the same sections, with the titles of this register; each board's
heading is the same title.

Every board is drawn on one shell: it loads the live `app.css` from `src/Hosts/GameKnights.Web/wwwroot`,
then [`shared/shell.css`](shared/shell.css), [`shared/data.js`](shared/data.js) and
[`shared/shell.js`](shared/shell.js), and draws only its own page content. The shell draws, once, the
header, phone tabs, Me, Organise and Admin menus, side menus, footer, save bar, night hero, pills, Join
name sheet, filter sheet, compact list, NEW tag, back link, table card and the frame sizes (phone 390×844,
desktop 1280), using only `app.css` theme roles; frames are drawn in the light board look, whose role values are set once in `shell.css`. `data.js` holds
every example fact, written from `EXAMPLE-DATA.md`. Every board draws its page's phone and desktop frames side
by side. Build tables and Stats each keep their page drawing in one script (`seating/core/BuildTables.js`, `stats/core/stats-page.js`).

<a id="later-decisions-that-override-the-boards"></a>

## Register

### Core · Shared parts — `shared/`

| Board | File | Approval |
|---|---|---|
| Navigation: header, side menus, phone tabs | `Navigation.dc.html` | Approved by Martin 2026-12-16; Collection in a club visitor's header and Me menu (design request 32) approved 2026-12-25; the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27; signed in but not a member approved 2026-12-30, NEW (the parts tagged on it only) |
| Footer, with "Feedback and issues on GitHub" | `Footer.dc.html` | Approved by Martin 2026-12-16 (#75) |
| One save bar for every form | `SaveBar.dc.html` | Approved by Martin 2026-12-16: "Approve as drawn"; the pattern only, with the pages that use it (Policies, Club settings, My account, Notifications, Theme, Email, Backups, Series); how it looks while it saves (design request 37) approved 2026-12-26; the whole board (design request 38, #137) approved 2026-12-26, NEW (the parts tagged on it only) |
| One compact list for every long list | `CompactList.dc.html` | Approved by Martin 2026-12-16: "Approve as drawn"; the pattern only, with the pages that use it (Members, Audit trail, Past nights, Night control); how it loads (design request 37) approved 2026-12-26; the whole board (design request 38, #137) approved 2026-12-26, NEW (the parts tagged on it only) |
| Organiser and admin on a phone | `OrganiserPhone.dc.html` | Approved by Martin 2026-12-16; the pattern only (the phone Organise menu and Admin menu), with the pages that use it; the whole board (design request 38, #137) approved 2026-12-26 |
| Loading, the same on every page | `Loading.dc.html` | Approved by Martin 2026-12-26 (design request 37); the pattern only, with the pages that use it; the line on a phone's Filters sheet button (design request 41, #45) approved 2026-12-28; NEW |
| Game list filters on a phone | `FilterSheet.dc.html` | Approved by Martin 2026-12-16: "Approve as drawn"; redrawn for the Night page and My picks, approved 2026-12-17; the pattern only, with the pages that use it (Night page, My picks, Host games, Collection), each drawing its filters in its own frames; no Teaching filter on My picks (design request 33) approved 2026-12-25; the count on Host games (design request 36) approved 2026-12-26; the whole board (design request 38, #137) approved 2026-12-26; Collection listed with the pages that sort (design request 39, #137) approved 2026-12-27; the button while the count loads or doesn't load (design request 41, #45) approved 2026-12-28, NEW (the parts tagged on it only) |

### Core · Game nights — `game-nights/core/`

| Board | File | Approval |
|---|---|---|
| Home (signed out) | `Welcome.dc.html` (phone and desktop) | Approved 2026-12-10; no mention of hosts teaching (design request 33) approved 2026-12-25; the whole board (design request 38, #137) approved 2026-12-26 |
| Home (signed in) | `Home.dc.html` | Approved 2026-12-10 ("All approved"); replaced board 6; the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27; signed in but not a member approved 2026-12-30, NEW (the parts tagged on it only) |
| Nights, with "I'm coming" on its cards | `NightsList.dc.html` | Approved 2026-12-10; 17c approved by Martin 2026-12-16, built in #101, build approved 2026-12-17; its note on withdrawing (design request 18) approved 2026-12-22; its note on when a reserve gets a place (design request 23) approved 2026-12-23; the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27, NEW (the parts tagged on it only) |
| Join name: a sheet of the Night page, the one name step everywhere | `JoinName.dc.html` | Approved by Martin 2026-12-16; the whole board (design request 38, #137) approved 2026-12-26, NEW (the parts tagged on it only) |
| Night page: the hero shows the night's step (Offering games, Picking games, Building tables, Tables out) in one line with one main button for the person looking; then Who's coming, then Games offered. A Democracy night, so every frame has the Sheet view switcher | `NightPage.html` | Approved by Martin 2026-12-17; the four steps (A1, #137) and your table, no seat, moved, and the hero first on a phone (A2, A4, #137) approved 2026-12-21; the Help card at the top of the page, as drawn, settled by Martin 2026-12-22 (design request 1); a host's own games shown as their picks until they pick (design request 16) approved 2026-12-22; the tutorial link on the game cards, how any game shows, and the shared "Can't come?" sheet (design requests 14, 17 and 18) approved 2026-12-22; the spare seats, and saying "I'm coming" once picking has closed (design request 23) approved 2026-12-23; how heavy any game is (design request 35) approved 2026-12-25; the whole board (design request 38, #137) approved 2026-12-26; the seat messages kept until the night ends, and "Your games" on a host's own row (design request 39, #137) approved 2026-12-27; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27; the games list keeping its order while the page is open (#45) approved 2026-12-28; "Edit my picks" on your own row only while picking is open approved 2026-12-28, NEW (the parts tagged on it only) |
| Tables, where people take a spare seat once an organiser opens them | `Tables.dc.html` | Approved 2026-12-10; the spare seats (design request 23) approved 2026-12-23; the whole board (design request 38, #137) approved 2026-12-26, NEW (the parts tagged on it only) |
| Past nights | `PastNights.dc.html` | Approved by Martin 2026-12-11; the whole board (design request 38, #137) approved 2026-12-26, NEW (the parts tagged on it only) |
| Past night | `PastNight.dc.html` (phone and desktop) | Approved by Martin 2026-12-11; the whole board (design request 38, #137) approved 2026-12-26, NEW (the parts tagged on it only) |
| Organise: one main next-step button carries the night through its four steps, then opens the spare seats | `Organise.html` | Approved by Martin 2026-12-15; next-step button (B1, #137) approved 2026-12-21; opening the spare seats (design request 23) approved 2026-12-23; the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27, NEW (the parts tagged on it only) |
| Night control | `NightControl.dc.html` (phone and desktop) | Approved 2026-12-10; steps and their times (B2, #137) approved 2026-12-21; the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27, NEW (the parts tagged on it only) |
| Series | `Series.dc.html` | Approved 2026-12-10; the schedule line (B2, #137) approved 2026-12-21; the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27, NEW (the parts tagged on it only) |
| New night | `NewNight.dc.html` | Approved 2026-12-10; the schedule line (B2, #137) approved 2026-12-21; the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27, NEW (the parts tagged on it only) |
| Club settings | `ClubSettings.dc.html` | Approved 2026-12-10; the Schedule (B2, #137) approved 2026-12-21; over the phone height on a 390 px phone, approved by Martin 2026-12-21 (design request 10): "Does not need to be more compact."; the whole board (design request 38, #137) approved 2026-12-26; reminders before picking closes (design request 39, #137) approved 2026-12-27; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27, NEW (the parts tagged on it only) |

### Extension · Selection › Game offering › Host picks — `selection/game-offering/host-picks/`

| Board | File | Approval |
|---|---|---|
| Host games: a page part of the Night page | `HostGames.html` | Approved by Martin 2026-12-17; the lines shown when you can't offer a game (design request 21) approved 2026-12-22, and the line about places kept for reserves removed 2026-12-23; the club's games first in Find a game, then BoardGameGeek's (design request 36), approved 2026-12-26; the whole board (design request 38, #137) approved 2026-12-26; opening from "Your games" once offering has closed (design request 39, #137) approved 2026-12-27; the games list keeping its order while the page is open (#45) approved 2026-12-28; the line under a tutorial link (#113) approved 2026-12-28, NEW (the parts tagged on it only) |

### Extension · Selection › Participant choice › Ranked choice — `selection/participant-choice/ranked-choice/`

| Board | File | Approval |
|---|---|---|
| My picks: your stack-ranked picks, then Games offered with Pick, OK and Not for me | `MyPicks.html` | Approved by Martin 2026-12-17; "You're done" on the 3rd pick (A3, #137) approved 2026-12-21; the tutorial link on the game cards and how any game shows (design requests 14 and 17) approved 2026-12-22; no questions or filter about teaching (design request 33) and how heavy any game is (design request 35) approved 2026-12-25; the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27; the games list keeping its order while the page is open (#45) approved 2026-12-28, NEW (the parts tagged on it only) |

### Extension · Selection › Modes › Democracy — `selection/modes/democracy/`

| Board | File | Approval |
|---|---|---|
| Sheet view: the Night page on a Democracy night, laid out as the sign-up sheet | `SheetView.dc.html` | Approved by Martin 2026-12-17: "Approve as drawn"; placed and renamed 2026-12-17; redrawn as a view only, with the shared popups and its own help note, approved 2026-12-18; design requests 2–6 for #113 integrated 2026-12-19; each choice stays in the cell it was put in (design request 13), Game 1, 2 and 3 on a Host card keep theirs, and a host's own games stand in as their choices (design requests 15 and 16) approved 2026-12-22; the tutorial link on the game cards, any game, and withdrawing from your own name (design requests 14, 17 and 18) approved 2026-12-22; over the Night page's phone height on a 390 px phone, at about 5 screens, approved by Martin 2026-12-22 (design request 20), because it copies the club's paper sheet; taking a spare seat in the Tables column (design request 23) approved 2026-12-23; the Useful links column, with the club link and what members want to play, seen by everyone with the club link (design requests 31 and 32) approved 2026-12-25; what a Choice or "Also happy to play" popup says when picking isn't open, or there is no other game to tick (design request 34) approved 2026-12-25; "How heavy?" on any game, light, medium or heavy or the closest (design request 35), approved 2026-12-25; the club's games first in the finder (design request 36), and what Want to play says when your own list doesn't load, approved 2026-12-26; the whole board (design request 38, #137) approved 2026-12-26, NEW (the parts tagged on it only) |

### Core · Seating — `seating/core/`

| Board | File | Approval |
|---|---|---|
| Build tables | `BuildTables.dc.html` (phone and desktop) | Desktop approved by Martin 2026-12-14; phone approved by Martin 2026-12-16; how any game shows, with "Not for me" marks (design request 22), approved 2026-12-22; its note on seats people take themselves (design request 23) approved 2026-12-23; teaching is only the tutorial link (design request 33) approved 2026-12-25; how heavy any game is, the closest table and the newcomer policy's words (design request 35) approved 2026-12-25; the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27, NEW (the parts tagged on it only) |
| Policies | `Policies.html` | Approved by Martin 2026-12-15; draws all three scopes with the Club → Series → This night scope selector, and holds the one set of policy names; the two teaching policies removed (design request 33) approved 2026-12-25; the newcomer policy's words (design request 35) approved 2026-12-25; the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27; when Reset shows (design request 43, #137) approved 2026-12-31, NEW (the parts tagged on it only) |

### Core · Library — `library/core/`

| Board | File | Approval |
|---|---|---|
| Collection, with the game type chips | `Collection.dc.html` | Approved 2026-12-10; game type approved by Martin 2026-12-11; the Help card under the heading in every frame (design request 7) approved 2026-12-22; open to everyone with the club link (design request 32) approved 2026-12-25; the whole board (design request 38, #137) approved 2026-12-26; Sort (design request 39, #137) approved 2026-12-27; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27; signed in but not a member approved 2026-12-30, NEW (the parts tagged on it only) |

### Core · Account, assistant and theme — `hosts/core/`

| Board | File | Approval |
|---|---|---|
| My account | `MyAccount.dc.html` | Approved by Martin 2026-12-11; one save bar for the whole page, as drawn, settled by Martin 2026-12-22 (design request 8); the whole board (design request 38, #137) approved 2026-12-26 |
| AI assistant | `AiAssistant.dc.html` | Approved 2026-12-10; the whole board (design request 38, #137) approved 2026-12-26 |
| Theme | `AdminTheme.dc.html` | Approved 2026-12-10; the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27 |

### Core · Notifications — `notifications/core/`

| Board | File | Approval |
|---|---|---|
| Notifications, with the name-only page | `Notifications.html` | Approved by Martin 2026-12-15; a row for every message, so any email can be turned off, with two more for organisers (design request 9) approved 2026-12-22; the help under "You have a place" (design request 21) approved 2026-12-22, and under "No table yet" (design request 23) approved 2026-12-23; the whole board (design request 38, #137) approved 2026-12-26; a row only for the reminders the club sends, and no Organiser announcements (design request 39, #137) approved 2026-12-27, NEW (the parts tagged on it only) |
| Email | `AdminEmail.dc.html` | Approved 2026-12-10; the whole board (design request 38, #137) approved 2026-12-26 |

### Core · Membership and admin — `membership/core/`

| Board | File | Approval |
|---|---|---|
| Members: search first | `Members.dc.html` | Approved 2026-12-10; search-first layout approved by Martin 2026-12-16; the whole board (design request 38, #137) approved 2026-12-26; undoing an organiser's merge (design request 39, #137) approved 2026-12-27; the words for undoing a merge, and no button where it can't be undone, approved 2026-12-27; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27, NEW (the parts tagged on it only) |
| Audit trail | `AuditTrail.dc.html` | Approved 2026-12-10; the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27, NEW (the parts tagged on it only) |
| Import | `AdminImport.dc.html` | Approved 2026-12-10; the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27, NEW (the parts tagged on it only) |
| Export | `AdminExport.dc.html` | Approved 2026-12-10; the whole board (design request 38, #137) approved 2026-12-26; the time in the example file name (design request 39, #137) approved 2026-12-27; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27, NEW (the parts tagged on it only) |
| Backups | `AdminBackups.dc.html` | Approved 2026-12-10; the whole board (design request 38, #137) approved 2026-12-26, NEW (the parts tagged on it only) |
| System admins, with the last-admin state | `AdminSystemAdmins.html` | Approved by Martin 2026-12-14; the whole board (design request 38, #137) approved 2026-12-26, NEW (the parts tagged on it only) |

### Core · Stats — `stats/core/`

| Board | File | Approval |
|---|---|---|
| Stats | `Stats.dc.html` (phone and desktop) | Desktop approved by Martin 2026-12-11; phone approved by Martin 2026-12-17 (single-letter months at 360px and narrower); the whole board (design request 38, #137) approved 2026-12-26; what #137's spec left to the boards (design request 40, #137) approved 2026-12-27, NEW (the parts tagged on it only) |

## History

The register before 2026-12-17, with every earlier approval quote, superseded board and unchosen
option, is [`docs/archive/design-canvas/README.md`](../archive/design-canvas/README.md); the 2026-12-13
review package and its register are in `docs/archive/design-canvas/review-2026-12-13/`.
