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
5. <a id="reconcile"></a>**Hard rule: no design is ever edited without a full reconcile.** There is one and only one uniform design for the site: no contradictions, no duplicates, no inconsistencies. Every approved change is reconciled across the whole canvas before it is shown: each page board draws the page as it is, with every approved part in place in every frame where it applies. No frame or board exists only to show a feature. A shared part's board draws the pattern only and lists the pages that use it. Before anything goes to Martin, every board is checked against pages.md and every other board, and each conflict is fixed first.
6. **Tags.** **NEW** on a board means approved and not built yet. Anything untagged is built.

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

### Core · Shared parts — `shared/`

| Board | File | Approval |
|---|---|---|
| C · Navigation layout C | `Navigation.dc.html` | Approved 2026-12-10 |
| Footer, with Discussions link | `Footer.dc.html` | Approved by Martin 2026-12-16 (#75) |
| S1 · One save bar for every form | `SaveBar.dc.html` | Approved by Martin 2026-12-16: "Approve as drawn"; NEW |
| S2 · One compact list for every long list | `CompactList.dc.html` | Approved by Martin 2026-12-16: "Approve as drawn"; NEW |
| S3 · Organiser and admin on a phone | `OrganiserPhone.dc.html` | Organise, Admin and Stats approved by Martin 2026-12-16; its unapproved Build tables frame was removed; NEW |
| S4 · Game list filters on a phone | `FilterSheet.dc.html` | Approved by Martin 2026-12-16: "Approve as drawn"; redrawn for the Night page and My picks, approved 2026-12-17; NEW |

### Core · Game nights — `game-nights/core/`

| Board | File | Approval |
|---|---|---|
| 23 / 23b · Home (signed out) | `Welcome.dc.html`, `WelcomePhone.dc.html` | Approved 2026-12-10 |
| 6b · Home (signed in) | `Home.dc.html` | Approved 2026-12-10 ("All approved"); replaced board 6 |
| 17 · Nights | `NightsList.dc.html` | Approved 2026-12-10 |
| 17c · "I'm coming" on Nights | `NightsListComing.dc.html` | Approved by Martin 2026-12-16; built in #101, build approved by Martin 2026-12-17: "Approve 17c" (on its branch, not yet on main) |
| 17d · Join with one name field | `JoinName.dc.html` | Approved by Martin 2026-12-16; NEW |
| Night page: Who's coming first, then Games offered; links to My picks | `NightPage.html` | Approved by Martin 2026-12-17 |
| 4 · Tables | `Tables.dc.html` | Approved 2026-12-10 |
| 20 v2 · Past nights | `PastNights.dc.html` | Approved by Martin 2026-12-11 |
| 33 / 33b · Past night | `PastNight.dc.html`, `PastNightPhone.dc.html` | Approved by Martin 2026-12-11 |
| 8 · Organise (R03) | `Organise.html` | Approved by Martin 2026-12-15 |
| 14 / 15 · Night control | `NightControl.dc.html`, `NightControlPhone.dc.html` | Approved 2026-12-10 |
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
| 31 · AI assistant | `AiAssistant.dc.html` | Approved 2026-12-10 |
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
