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
5. **Tags.** **NEW** on a board means approved and not built yet. Anything untagged is built.

## Layout: core or extension

The folders follow the code's own layout (`src/<Capability>/<Slot>/<Name>/`, see
[design.md](../archive/design.md), Extension points), so a board's path says what it belongs to:

| Path | Means |
|---|---|
| `shared/` | Core: parts on every page (navigation, footer, save bar, lists, filters) |
| `<capability>/core/` | Core: a screen of that capability, used whatever strategies a club chooses |
| `<capability>/<slot>/<name>/` | Extension: everything that strategy brings, together in one folder |

`canvas.json` lays the boards out in the same sections. Boards marked `R..` came from the
2026-12-13 review package; their originals and the unapproved candidates of that package are in the
archive. `shared/review.css` and `shared/review.js` style those pages, and they load the live
`app.css` from `src/Hosts/GameKnights.Web/wwwroot`. `support.js`, referenced by the `.dc.html`
boards, is the design canvas runtime and is not in the repo.

## Register

<<<<<<< HEAD
| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| C | Navigation layout C | [navigation/project/OptionC.dc.html](navigation/project/OptionC.dc.html) | The header, side menus and phone tabs of every page | Approved 2026-12-10 | Current (reference for every page) |
| 23 | Public welcome (J01) | Welcome.dc.html | `/` for a visitor (P01) | Approved 2026-12-10: "23 - approved (each of the links needs configured. maybe we can save markdown and links?" and "all approved"; its links stand in for the configured welcome content, edited by organisers in Club settings (FR-001e; NM-37 closed 2026-12-10); [TBD]s open (plan NM-38) | Current |
| 23b | Public welcome (phone, J01) | WelcomePhone.dc.html | `/` for a visitor on a phone | Approved 2026-12-10: "23 - approved (each of the links needs configured. maybe we can save markdown and links?" and "all approved"; [TBD]s open (plan NM-38) | Current |
| 17 | Nights list | NightsList.dc.html | `/n/{link}`, the nights list (P02) | Approved 2026-12-10 | Current; "I'm coming" added by board 17c (T313) |
| 17c | "I'm coming" on the nights list | [options/nights-list/NightsListComing.dc.html](options/nights-list/NightsListComing.dc.html) | Nights list (FR-055d, T313): one-tap sign-up on each open night's card, then "Pick your games →" and Undo; the name step first for a browser with no name | Approved by Martin 2026-12-16: "Approve as drawn" | T313 rebuilt to the board; build approved by Martin 2026-12-17: "Approve 17c" |
| 17d | Join with one name field | [options/join/JoinName.dc.html](options/join/JoinName.dc.html) | "Join the club" on the nights list, the night page and the "I'm coming" sheet (FR-055d, T314): one field suggesting club names from the server as you type, "I'm new: join as …" last, a confirm before taking a name, names unique | Approved by Martin 2026-12-16: "Approve as drawn"; duplicates "Keep today's rule" | T314 built (T016 to T020, 2026-12-17) |
| 6b | Home, fuller "Your pages" | HomeFuller.dc.html | `/` (answers NM-30) | Approved 2026-12-10: "All approved"; its "Your pages" replaces board 6's | Current |
=======
### Core · Shared parts — `shared/`
>>>>>>> origin/main

| Board | File | Approval |
|---|---|---|
| C · Navigation layout C | `Navigation.dc.html` | Approved 2026-12-10 |
| Footer, with Discussions link | `Footer.dc.html` | Approved by Martin 2026-12-16 (#75) |
| S1 · One save bar for every form | `SaveBar.dc.html` | Approved by Martin 2026-12-16: "Approve as drawn"; NEW |
| S2 · One compact list for every long list | `CompactList.dc.html` | Approved by Martin 2026-12-16: "Approve as drawn"; NEW |
| S3 · Organiser and admin on a phone | `OrganiserPhone.dc.html` | Dashboard, Admin and Stats approved by Martin 2026-12-16; its unapproved Build tables frame was removed; NEW |
| S4 · Game list filters on a phone | `FilterSheet.dc.html` | Approved by Martin 2026-12-16: "Approve as drawn"; NEW |

<<<<<<< HEAD
| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| 1 | Game night (overview) | Main.dc.html | `/n/{link}/nights/{id}`, the night's page | Not recorded | Current (approval of the board itself not recorded; its body is the design by the 2026-12-10 decisions below) |
| 1c | Night page: vote first, people on demand (phone and desktop) | [options/night-page/NightPage.dc.html](options/night-page/NightPage.dc.html) | `/n/{link}/nights/{id}`: the layout of board 1's body on a phone and on desktop (FR-055c, T305); board 1 still holds the content, hero lines and claim card | Approved by Martin 2026-12-16: "Approve as drawn" | T305 not built as drawn: rebuilding (2026-12-17) |
| 1d | Night page, Democracy nights: your ranking at the top, games below with Pick, OK and Not for me | [options/night-page/NightPageRanks.dc.html](options/night-page/NightPageRanks.dc.html) | Replaces board 1c's 1st / 2nd / 3rd buttons on Democracy nights: empty places, one per rank the night allows; Pick fills the next place; ↑ ↓ and ✕ in the ranking; Pick, OK and Not for me always on each card | Approved by Martin 2026-12-17: "this is aproved to build"; frame D (Games on offer heading, a small "Show Not for me (n)" link on its line with Not for me hidden by default, picked games kept in the list, tap a ranked name to jump to its card, marks remembered per game): "all aproved"; the integrated phone and desktop page (1c with 1d on a Democracy night, the ranking in place of 1c's picks bar): "Approve" (2026-12-17) | NEW, not built |
| 7 | Nominate games (host) | Nominate.dc.html (v2 copied over it; Nominate.v2.dc.html kept) | The host's nomination screen | Approved 2026-12-10: "2 Host games - aproved with the games listed as cards with more info... (also no expansions hsould be listed)"; v2, with "Want to play: n" per game (T241), approved 2026-12-10: "all approved" | Current (holds v2) |
| 2 | Edit picks (desktop) | EditPicks.dc.html | The vote screen | Approved 2026-12-10: "1 VOte - Aproved" | Current |
| 3 | Edit picks (phone) | Phone.dc.html | The vote screen on a phone | Approved 2026-12-10: "1 VOte - Aproved" | Current |
| 32 | Game type: finder filter and card chips | GameType.dc.html | The shared game finder (night page, vote screen, Collection, Find a game) and the game card (FR-013, FR-018a, T248) | Approved by Martin 2026-12-11 | Current |
| 32b | Game type (phone) | GameTypePhone.dc.html | The same on a phone | Approved by Martin 2026-12-11 | Current |
=======
### Core · Game nights — `game-nights/core/`
>>>>>>> origin/main

| Board | File | Approval |
|---|---|---|
| 23 / 23b · Public welcome | `Welcome.dc.html`, `WelcomePhone.dc.html` | Approved 2026-12-10 |
| 6b · Home (signed in) | `Home.dc.html` | Approved 2026-12-10 ("All approved"); replaced board 6 |
| 17 · Nights list | `NightsList.dc.html` | Approved 2026-12-10 |
| 17c · "I'm coming" on the nights list | `NightsListComing.dc.html` | Approved by Martin 2026-12-16; built in #101, build approved by Martin 2026-12-17: "Approve 17c" (on its branch, not yet on main) |
| 17d · Join with one name field | `JoinName.dc.html` | Approved by Martin 2026-12-16; NEW |
| 1 · Game night page | `NightPage.dc.html` | As built; brought to approved state 2026-12-11 |
| 1c · Night page layout: vote first | `NightPageLayout.dc.html` | Approved by Martin 2026-12-16; NEW (T305 not built as drawn: being rebuilt in #101); on Democracy nights its picks bar is replaced by 1d |
| 4 · Published tables | `Tables.dc.html` | Approved 2026-12-10 |
| 20 v2 · Past nights | `PastNights.dc.html` | Approved by Martin 2026-12-11 |
| 33 / 33b · Past night | `PastNight.dc.html`, `PastNightPhone.dc.html` | Approved by Martin 2026-12-11 |
| 8 · Organiser dashboard (R03) | `Dashboard.html` | Approved by Martin 2026-12-15 |
| 14 / 15 · Night control | `NightControl.dc.html`, `NightControlPhone.dc.html` | Approved 2026-12-10 |
| 12 · Series | `Series.dc.html` | Approved 2026-12-10 |
| 13 · One-off night | `OneOffNight.dc.html` | Approved 2026-12-10 |
| 11 · Club defaults | `ClubDefaults.dc.html` | Approved 2026-12-10 |

### Extension · Selection › Game offering › Host picks — `selection/game-offering/host-picks/`

| Board | File | Approval |
|---|---|---|
| 7 · Nominate games (host) | `Nominate.dc.html` | v2 approved 2026-12-10 |

<<<<<<< HEAD
| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| 22 v3 | My account: sign-in shown read-only, "Notifications email" with Save and its confirmation state | MeProfile.v3.dc.html | `/me` (FR-027b, T251) | Approved by Martin 2026-12-11 | Current; its two Saves become one on the shared save bar (board S1, T307) |
| 19 | Notifications (replaces board 5) | Notifications.dc.html | `/me/notifications` (decided 2026-12-10; `/me/emails` redirects there), inside `/me` | Approved 2026-12-10: "All approved"; replaces board 5 | Current |
| 21 | Collection (the club library) | Collection.dc.html (v2 copied over it; Collection.v2.dc.html kept) | `/collection`, signed-in members, under Nights (decided 2026-12-11; library is release 2) | Approved 2026-12-10: "All approved"; v2, with each game's owners and "Want to play: n" (T236), approved 2026-12-10: "all approved"; 21 v3, awaiting approval (2026-12-11): adds the approved Game type filter and chips, and the footer; 21 v4 DRAFT (2026-12-11): Want to play view and toggle | Current (holds v3, awaiting approval, and the v4 DRAFT) |
| 34 | Stats: Club and Me tabs, year filter | Stats.dc.html | `/stats` (decided 2026-12-11); only stats from data already held ([research](../research/stats.md)), with a "Not possible yet" note. 34 / 34b NEW (approved by Martin 2026-12-11): My collection tab. 34 / 34b NEW (approved by Martin 2026-12-11, not built): Attendance per night has a y-axis (0, 30, 60, gridline at 30) and no x-axis, the range in its heading, and a bar's date and count on hover or tap. 34 / 34b NEW (approved by Martin 2026-12-11, not built): "Your weight" on the Me tab, from weight option 4. At 360px and narrower the Weight trend months show as single letters (J F M A M J J A S O N D), not Jan to Dec | Approved by Martin 2026-12-11 | Current; on a phone laid out as board S3 (T310) |
| 34b | Stats (phone) | StatsPhone.dc.html | The same on a phone, stacked, tabs at the top. 34b NEW (approved by Martin 2026-12-17, [options/weight/StatsMonthsPhone.dc.html](options/weight/StatsMonthsPhone.dc.html)): on screens 360 px wide or narrower the Weight trend months show as one letter, so the page fits a 320 px phone. 34 / 34b NEW (approved by Martin 2026-12-11): My collection tab. 34 / 34b NEW (approved by Martin 2026-12-11, not built): Attendance per night has a y-axis (0, 30, 60, gridline at 30) and no x-axis, the range in its heading, and a bar's date and count on hover or tap. 34 / 34b NEW (approved by Martin 2026-12-11, not built): "Your weight" on the Me tab, from weight option 4 | Approved by Martin 2026-12-11 | Current; on a phone laid out as board S3 (T310) |
=======
### Extension · Selection › Participant choice › Ranked choice — `selection/participant-choice/ranked-choice/`
>>>>>>> origin/main

| Board | File | Approval |
|---|---|---|
| 2 / 3 · Edit picks (R01), with its empty and closed states | `EditPicks.html`, `EditPicksEmpty.html`, `EditPicksClosed.html` (uses `ranking.css`, `ranking.js`) | Approved by Martin 2026-12-14 |

### Extension · Selection › Modes › Democracy — `selection/modes/democracy/`

| Board | File | Approval |
|---|---|---|
| 1d · Night page on Democracy nights: your ranking at the top, games below with Pick, OK and Not for me; replaces 1c's 1st / 2nd / 3rd buttons on Democracy nights only | `NightPageRanks.dc.html` | Approved by Martin 2026-12-17: "this is aproved to build"; frame D (Games on offer heading, "Show Not for me (n)" link with Not for me hidden by default, picked games kept in the list, tap a ranked name to jump to its card, marks remembered per game): "all aproved"; the integrated phone and desktop page: "Approve"; NEW (#101) |

### Core · Seating — `seating/core/`

| Board | File | Approval |
|---|---|---|
| 16 v3 · Build tables | `BuildTables.dc.html` | Approved by Martin 2026-12-14 (v2 rejected) |
| 16c · Build tables on a phone | `BuildTablesPhone.dc.html` | Approved by Martin 2026-12-16; NEW |
| 18 · Policies (R09) | `Policies.html` | Approved by Martin 2026-12-15, with the Club → Series → This night trail |

### Core · Library — `library/core/`

| Board | File | Approval |
|---|---|---|
| 21 v2 · Collection | `Collection.dc.html` | v2 approved 2026-12-10 (v3 and v4 were never approved) |
| 32 / 32b · Game type | `GameType.dc.html`, `GameTypePhone.dc.html` | Approved by Martin 2026-12-11 |

### Core · Account, assistant and theme — `hosts/core/`

| Board | File | Approval |
|---|---|---|
| 22 v3 · My account | `MyAccount.dc.html` | Approved by Martin 2026-12-11 |
| 31 · Use with your AI assistant | `AiAssistant.dc.html` | Approved 2026-12-10 |
| 25 · Admin: Theme | `AdminTheme.dc.html` | Approved 2026-12-10 |

### Core · Notifications — `notifications/core/`

| Board | File | Approval |
|---|---|---|
| 19 · Notifications (R05), with the name-only page | `Notifications.html`, `NotificationsNameOnly.html` | Approved by Martin 2026-12-15 |
| 26 · Admin: Email | `AdminEmail.dc.html` | Approved 2026-12-10 |

### Core · Membership and admin — `membership/core/`

| Board | File | Approval |
|---|---|---|
| 10 · Members | `Members.dc.html` | Approved 2026-12-10 |
| 10b · Members layout: search first | `MembersLayout.dc.html` | Approved by Martin 2026-12-16; NEW |
| 24 · Audit trail | `AuditTrail.dc.html` | Approved 2026-12-10 |
| 27 / 28 / 29 · Admin: Import, Export, Backups | `AdminImport.dc.html`, `AdminExport.dc.html`, `AdminBackups.dc.html` | Approved 2026-12-10 |
| 30 · Admin: System admins (R02), with the last-admin state | `AdminSystemAdmins.html`, `AdminSystemAdminsLastAdmin.html` | Approved by Martin 2026-12-14 |

### Core · Stats — `stats/core/`

| Board | File | Approval |
|---|---|---|
| 34 · Stats | `Stats.dc.html` | Approved by Martin 2026-12-11 |
| 34b · Stats on a phone | `StatsPhone.dc.html` | Approved by Martin 2026-12-17 (single-letter months at 360px and narrower) |

## History

The register before 2026-12-17, with every earlier approval quote, superseded board and unchosen
option, is [`docs/archive/design-canvas/README.md`](../archive/design-canvas/README.md); the 2026-12-13
review package and its register are in `docs/archive/design-canvas/review-2026-12-13/`.
