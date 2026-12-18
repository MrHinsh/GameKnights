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
4. **Every approved change is reconciled across the whole design before it is done.** In the same
   change:
   - apply it to every board it touches, not only the one shown;
   - update this register and `canvas.json`;
   - reconcile [design.md](../archive/design.md), the spec, plan, data model, contracts and tasks,
     then run `/speckit-analyze`;
   - update every README it affects (the root README and those under `src/`).

   The design is not approved-and-done until all of these agree. Superseded wording is rewritten,
   not left beside the new.
5. Every approved change is reconciled across the whole canvas before it is shown: each page board draws the page as it is, with every approved part in place in every frame where it applies. No frame or board exists only to show a feature. A shared part's board draws the pattern only and lists the pages that use it. Before anything goes to Martin, every board is checked against pages.md and every other board, and each conflict is fixed first.
6. **Tags.** **NEW** on a board means approved and not built yet. Anything untagged is built.

## Layout: core or extension

The folders follow the code's own layout (`src/<Capability>/<Slot>/<Name>/`, see
[design.md](../archive/design.md), Extension points), so a board's path says what it belongs to:

| Path | Means |
|---|---|
| `shared/` | Core: parts on every page (navigation, footer, save bar, lists, filters) |
| `<capability>/core/` | Core: a screen of that capability, used whatever strategies a club chooses |
| `<capability>/<slot>/<name>/` | Extension: everything that strategy brings, together in one folder |

[`EXAMPLE-DATA.md`](EXAMPLE-DATA.md) is the one source of every example fact (club, people, nights, games and
picks); every board uses its values and no others.

`canvas.json` lays the boards out in the same sections, with the titles of this register. Boards
marked `R..` came from the 2026-12-13 review package; their originals and the unapproved candidates
of that package are in the archive.

Every board is drawn on one shell: it loads the live `app.css` from `src/Hosts/GameKnights.Web/wwwroot`,
then [`shared/shell.css`](shared/shell.css), [`shared/data.js`](shared/data.js) and
[`shared/shell.js`](shared/shell.js), and draws only its own page content. The shell draws, once, the
header, phone tabs, Me, Organise and Admin menus, side menus, footer, save bar, night hero, pills, Join
name sheet, filter sheet, compact list, NEW tag, back link, table card and the frame sizes (phone 390×844,
desktop 1280), using only `app.css` theme roles; frames are drawn in the light board look, whose role values are set once in `shell.css`. `data.js` holds
every example fact, written from `EXAMPLE-DATA.md`. Every board draws its page's phone and desktop frames side
by side. Build tables and Stats each keep their page drawing in one script (`seating/core/BuildTables.js`, `stats/core/stats-page.js`).

## Register

### Core · Shared parts — `shared/`

| Board | File | Approval |
|---|---|---|
| Navigation: header, side menus, phone tabs | `Navigation.dc.html` | Approved by Martin 2026-12-16; the Past nights header link is NEW, tagged on every board |
| Footer, with Discussions link | `Footer.dc.html` | Approved by Martin 2026-12-16 (#75) |
| S1 · One save bar for every form | `SaveBar.dc.html` | Approved by Martin 2026-12-16: "Approve as drawn"; the pattern only, with the pages that use it (Policies, Club settings, My account, Notifications, Theme, Email, Backups, Series); NEW |
| S2 · One compact list for every long list | `CompactList.dc.html` | Approved by Martin 2026-12-16: "Approve as drawn"; the pattern only, with the pages that use it (Members, Audit trail, Past nights, Night control); NEW |
| S3 · Organiser and admin on a phone | `OrganiserPhone.dc.html` | Approved by Martin 2026-12-16; the pattern only (the phone Organise menu and Admin menu), with the pages that use it; NEW |
| S4 · Game list filters on a phone | `FilterSheet.dc.html` | Approved by Martin 2026-12-16: "Approve as drawn"; redrawn for the Night page and My picks, approved 2026-12-17; the pattern only, with the pages that use it (Night page, My picks, Collection), each drawing its filters in its own frames; NEW |

### Core · Game nights — `game-nights/core/`

| Board | File | Approval |
|---|---|---|
| 23 / 23b · Home (signed out) | `Welcome.dc.html` (phone and desktop) | Approved 2026-12-10 |
| 6b · Home (signed in) | `Home.dc.html` | Approved 2026-12-10 ("All approved"); replaced board 6 |
| 17 · Nights, with "I'm coming" on its cards (17c folded in) | `NightsList.dc.html` | Approved 2026-12-10; 17c approved by Martin 2026-12-16, built in #101, build approved 2026-12-17 (on its branch, not yet on main) |
| 17d · Join name: a sheet of the Night page, the one name step everywhere | `JoinName.dc.html` | Approved by Martin 2026-12-16; NEW |
| Night page: Who's coming first, then Games offered; links to My picks. A Democracy night, so every frame has the Sheet view switcher; "I'm coming" opens Join name, "Host games" opens Host games | `NightPage.html` | Approved by Martin 2026-12-17 |
| 4 · Tables | `Tables.dc.html` | Approved 2026-12-10 |
| 20 v2 · Past nights | `PastNights.dc.html` | Approved by Martin 2026-12-11 |
| 33 / 33b · Past night | `PastNight.dc.html` (phone and desktop) | Approved by Martin 2026-12-11 |
| 8 · Organise (R03) | `Organise.html` | Approved by Martin 2026-12-15 |
| 14 / 15 · Night control | `NightControl.dc.html` (phone and desktop) | Approved 2026-12-10 |
| 12 · Series | `Series.dc.html` | Approved 2026-12-10 |
| 13 · New night | `NewNight.dc.html` | Approved 2026-12-10 |
| 11 · Club settings | `ClubSettings.dc.html` | Approved 2026-12-10 |

### Extension · Selection › Game offering › Host picks — `selection/game-offering/host-picks/`

| Board | File | Approval |
|---|---|---|
| Host games: a page part of the Night page | `HostGames.html` | Approved by Martin 2026-12-17 |

### Extension · Selection › Participant choice › Ranked choice — `selection/participant-choice/ranked-choice/`

| Board | File | Approval |
|---|---|---|
| My picks: your stack-ranked picks, then Games offered with Pick, OK and Not for me | `MyPicks.html` | Approved by Martin 2026-12-17 |

### Extension · Selection › Modes › Democracy — `selection/modes/democracy/`

| Board | File | Approval |
|---|---|---|
| Sheet view: the Night page on a Democracy night, laid out as the sign-up sheet | `SheetView.dc.html` | Approved by Martin 2026-12-17: "Approve as drawn"; placed and renamed 2026-12-17; NEW |

### Core · Seating — `seating/core/`

| Board | File | Approval |
|---|---|---|
| 16 v3 / 16c · Build tables, desktop and phone | `BuildTables.dc.html` (phone and desktop) | Desktop approved by Martin 2026-12-14 (v2 rejected); phone approved by Martin 2026-12-16, NEW (the phone frame only) |
| 18 · Policies (R09) | `Policies.html` | Approved by Martin 2026-12-15; draws all three scopes with the Club → Series → This night scope selector, and holds the one set of policy names |

### Core · Library — `library/core/`

| Board | File | Approval |
|---|---|---|
| 21 v2 · Collection, with the game type chips (32 / 32b folded in) | `Collection.dc.html` | v2 approved 2026-12-10 (v3 and v4 were never approved); game type approved by Martin 2026-12-11 |

### Core · Account, assistant and theme — `hosts/core/`

| Board | File | Approval |
|---|---|---|
| 22 v3 · My account | `MyAccount.dc.html` | Approved by Martin 2026-12-11 |
| 31 · AI assistant | `AiAssistant.dc.html` | Approved 2026-12-10 |
| 25 · Theme | `AdminTheme.dc.html` | Approved 2026-12-10 |

### Core · Notifications — `notifications/core/`

| Board | File | Approval |
|---|---|---|
| 19 · Notifications (R05), with the name-only page | `Notifications.html`, `NotificationsNameOnly.html` | Approved by Martin 2026-12-15 |
| 26 · Email | `AdminEmail.dc.html` | Approved 2026-12-10 |

### Core · Membership and admin — `membership/core/`

| Board | File | Approval |
|---|---|---|
| 10 · Members: search first (10b folded in) | `Members.dc.html` | Approved 2026-12-10; search-first layout approved by Martin 2026-12-16; NEW |
| 24 · Audit trail | `AuditTrail.dc.html` | Approved 2026-12-10 |
| 27 / 28 / 29 · Import, Export, Backups | `AdminImport.dc.html`, `AdminExport.dc.html`, `AdminBackups.dc.html` | Approved 2026-12-10 |
| 30 · System admins (R02), with the last-admin state | `AdminSystemAdmins.html`, `AdminSystemAdminsLastAdmin.html` | Approved by Martin 2026-12-14 |

### Core · Stats — `stats/core/`

| Board | File | Approval |
|---|---|---|
| 34 / 34b · Stats, desktop and phone | `Stats.dc.html` (phone and desktop) | Desktop approved by Martin 2026-12-11; phone approved by Martin 2026-12-17 (single-letter months at 360px and narrower) |

## History

The register before 2026-12-17, with every earlier approval quote, superseded board and unchosen
option, is [`docs/archive/design-canvas/README.md`](../archive/design-canvas/README.md); the 2026-12-13
review package and its register are in `docs/archive/design-canvas/review-2026-12-13/`.
