# Design canvas

## Current review and authority

[The unified design](../archive/design.md) and [specification](../archive/001-first-slice/spec.md) are the current acceptance baseline; the decision ledger records provenance. The [review register](review-2026-12-13/README.md) records R01/R02 phone/desktop approval and pending R03–R24/C01. R01 refines boards2/3 and Game type filtering; R02 refines the system-admin board. Original exported boards are preserved as historical source material where refined, not alternate active requirements. Their embedded superseded TBD text does not reopen resolved decisions.

Approval is recorded only for the named candidate. A local design preview is not implementation, device/print testing or hosted acceptance. Integrate each approval, reconcile and validate related documents, obtain independent review, then commit before displaying the next candidate. The external canvas export has not been refreshed; repository-approved candidates and canonical text carry the latest approvals.

**How the canvas is kept (decided by Martin 2026-12-11).** The approval canvas shows exactly what the site is: what's built, plus what's approved and not built yet (tagged so). It never shows a superseded board or one that doesn't match the current site. Every approved change is applied to every board it touches before it is marked done. Superseded and unchosen boards are kept here in the repo only, never on the canvas. Two tags, in the same small style on every board: **NEW** means approved, not built yet; **DRAFT** means proposed, not approved yet, so not built. Anything untagged is built.

A copy of the page design canvas, "South Side Board Games – site design" (artifact
`aae06416-37dd-4c0f-a21e-9253c5c248a2`, version `1796836100-1203`, last changed 2026-12-09), saved
here for task T224. Open `canvas.json` for the layout; each board is one `*.dc.html` file.
[design.md](../archive/design.md) describes the design in words.

When the canvas changes, copy its `project/` files here again and update the version above and the
table below in the same commit.

The navigation layouts are a separate canvas, in [navigation/project](navigation/project/). Layout C ([OptionC.dc.html](navigation/project/OptionC.dc.html)) was approved by Martin on 2026-12-10; layouts A (`Main.dc.html`) and B (`OptionB.dc.html`) there are history only.

The boards are grouped by user journey, in the order a person meets them, as on the canvas pages. Every board file is kept; superseded boards and options not chosen are on the two Archive pages, and a board whose status is not settled by the records here is on the Unclear page.

### 1. Arrive and join

| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| C | Navigation layout C | [navigation/project/OptionC.dc.html](navigation/project/OptionC.dc.html) | The header, side menus and phone tabs of every page | Approved 2026-12-10 | Current (reference for every page) |
| 23 | Public welcome (J01) | Welcome.dc.html | `/` for a visitor (P01) | Approved 2026-12-10: "23 - approved (each of the links needs configured. maybe we can save markdown and links?" and "all approved"; its links stand in for the configured welcome content, edited by organisers in Club settings (FR-001e; NM-37 closed 2026-12-10); [TBD]s open (plan NM-38) | Current |
| 23b | Public welcome (phone, J01) | WelcomePhone.dc.html | `/` for a visitor on a phone | Approved 2026-12-10: "23 - approved (each of the links needs configured. maybe we can save markdown and links?" and "all approved"; [TBD]s open (plan NM-38) | Current |
| 17 | Nights list | NightsList.dc.html | `/n/{link}`, the nights list (P02) | Approved 2026-12-10 | Current; "I'm coming" added by board 17c (T313) |
| 17c | "I'm coming" on the nights list | [options/nights-list/NightsListComing.dc.html](options/nights-list/NightsListComing.dc.html) | Nights list (FR-055d, T313): one-tap sign-up on each open night's card, then "Pick your games →" and Undo; the name step first for a browser with no name | Approved by Martin 2026-12-16: "Approve as drawn" | T313 rebuilt to the board; build approved by Martin 2026-12-17: "Approve 17c" |
| 17d | Join with one name field | [options/join/JoinName.dc.html](options/join/JoinName.dc.html) | "Join the club" on the nights list, the night page and the "I'm coming" sheet (FR-055d, T314): one field suggesting club names from the server as you type, "I'm new: join as …" last, a confirm before taking a name, names unique | Approved by Martin 2026-12-16: "Approve as drawn"; duplicates "Keep today's rule" | T314 built (T016 to T020, 2026-12-17) |
| 6b | Home, fuller "Your pages" | HomeFuller.dc.html | `/` (answers NM-30) | Approved 2026-12-10: "All approved"; its "Your pages" replaces board 6's | Current |

### 2. A night: sign up, vote, host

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

### 3. Published tables and past nights

| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| 4 | Published tables (phone) | Tables.dc.html | The night's published tables | Approved 2026-12-10: "3 approved - as log as we have a multi column view!"; reuses the board 16 tables view ("5 - approved - love the "tables" view and it shuld be reused for showing people what they are on (so for 3/4 published tables)") | Current |
| 20 v2 | Past nights, revised: search and year filter, compact rows | PastNights.v2.dc.html | `/past-nights`; a row opens board 33 | Approved by Martin 2026-12-11 | Current |
| 33 | Past night | PastNight.dc.html | `/past-nights/{date}`, read only | Approved by Martin 2026-12-11 | Current |
| 33b | Past night (phone) | PastNightPhone.dc.html | The same on a phone, tables stacked as on board 4 | Approved by Martin 2026-12-11 | Current |

### 4. Me

| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| 22 v3 | My account: sign-in shown read-only, "Notifications email" with Save and its confirmation state | MeProfile.v3.dc.html | `/me` (FR-027b, T251) | Approved by Martin 2026-12-11 | Current; its two Saves become one on the shared save bar (board S1, T307) |
| 19 | Notifications (replaces board 5) | Notifications.dc.html | `/me/notifications` (decided 2026-12-10; `/me/emails` redirects there), inside `/me` | Approved 2026-12-10: "All approved"; replaces board 5 | Current |
| 21 | Collection (the club library) | Collection.dc.html (v2 copied over it; Collection.v2.dc.html kept) | `/collection`, signed-in members, under Nights (decided 2026-12-11; library is release 2) | Approved 2026-12-10: "All approved"; v2, with each game's owners and "Want to play: n" (T236), approved 2026-12-10: "all approved"; 21 v3, awaiting approval (2026-12-11): adds the approved Game type filter and chips, and the footer; 21 v4 DRAFT (2026-12-11): Want to play view and toggle | Current (holds v3, awaiting approval, and the v4 DRAFT) |
| 34 | Stats: Club and Me tabs, year filter | Stats.dc.html | `/stats` (decided 2026-12-11); only stats from data already held ([research](../research/stats.md)), with a "Not possible yet" note. 34 / 34b NEW (approved by Martin 2026-12-11): My collection tab. 34 / 34b NEW (approved by Martin 2026-12-11, not built): Attendance per night has a y-axis (0, 30, 60, gridline at 30) and no x-axis, the range in its heading, and a bar's date and count on hover or tap. 34 / 34b NEW (approved by Martin 2026-12-11, not built): "Your weight" on the Me tab, from weight option 4. At 360px and narrower the Weight trend months show as single letters (J F M A M J J A S O N D), not Jan to Dec | Approved by Martin 2026-12-11 | Current; on a phone laid out as board S3 (T310) |
| 34b | Stats (phone) | StatsPhone.dc.html | The same on a phone, stacked, tabs at the top. 34b NEW (approved by Martin 2026-12-17, [options/weight/StatsMonthsPhone.dc.html](options/weight/StatsMonthsPhone.dc.html)): on screens 360 px wide or narrower the Weight trend months show as one letter, so the page fits a 320 px phone. 34 / 34b NEW (approved by Martin 2026-12-11): My collection tab. 34 / 34b NEW (approved by Martin 2026-12-11, not built): Attendance per night has a y-axis (0, 30, 60, gridline at 30) and no x-axis, the range in its heading, and a bar's date and count on hover or tap. 34 / 34b NEW (approved by Martin 2026-12-11, not built): "Your weight" on the Me tab, from weight option 4 | Approved by Martin 2026-12-11 | Current; on a phone laid out as board S3 (T310) |

### 5. Organiser runs a night

| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| 8 | Organiser dashboard | Dashboard.dc.html | `/organiser` | Approved 2026-12-10: "5 - approved - love the "tables" view ..." | Current; on a phone laid out as board S3 (T310) |
| 14 | Night control (organiser) | NightControl.dc.html | Night control | Approved 2026-12-10: "5 - approved ..." | Current |
| 15 | Night control (phone) | NightControlPhone.dc.html | Night control on a phone | Approved 2026-12-10: "5 - approved ..." | Current |
| 16 | Build tables (organiser) | BuildTables.dc.html | `/organiser/build-tables` | Replaced 2026-12-10 by option B, revised: Martin "approve revised B". Two panes: games ranked by points (tick to run) and tables; unseated tray filtered "Voted for this game" (on by default, can be turned off); "Who wants this (n)" on each table, grouped 1st/2nd/3rd/OK with one-tap Seat and "Seat all 1st choices" up to max; pick chips; full names; panes stack on narrow screens. Earlier approval of the first board 16 is superseded. Differences as built, accepted by Martin 2026-12-10 ("accept recommend"): club theme colours; inside the shared layout with the Organise menu (narrower column, tray column-width); a "full" message when seating at a full table; Strategy and drafts, Points and voters, Policies, publish summary and warnings, drag and drop and seat notes kept as closed sections below the panes; the real header and menu. Not accepted: on phone the whole game chip must be tappable. | T254 NEW (approved by Martin 2026-12-11, not built) |
| 16b | Build tables (phone) | BuildTablesPhone.dc.html | `/organiser/build-tables` | Approved 2026-12-10 with revised B: collapsible games picker, table tabs with ‹ ›, unseated tray as a bottom sheet, 44px targets. | T254 NEW (approved by Martin 2026-12-11, not built); on a phone superseded by board 16c (T311) |
| 16b v3 | Build tables (phone), phone first | BuildTablesPhone.v3.dc.html | `/organiser/build-tables` | Approved by Martin 2026-12-14 (T280) | Superseded 2026-12-16 by board 16c |
| 16c | Build tables on a phone, reworked | [options/build-tables/BuildTablesPhone.dc.html](options/build-tables/BuildTablesPhone.dc.html) | `/organiser/build-tables` (FR-022c, T311): status line, docked tray with a best place per person, ranked "Seat at…", one-line tables, no ✕ beside names, Undo after every move, Tools in the top bar; every live feature kept | Approved by Martin 2026-12-16: v1 "approved", v2 with the ten live features put back "Approve v2" | T311 NEW (approved 2026-12-16, not built) |

### 6. Organiser sets up

| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| 12 | Series list and editor (organiser) | Series.dc.html | Series | Approved 2026-12-10: "7/6 organaiser sets up is approved" | Current |
| 13 | One-off night (organiser) | OneOffNight.dc.html | One-off night | Approved 2026-12-10: "7/6 organaiser sets up is approved" | Current |
| 11 | Club defaults (organiser) | ClubDefaults.dc.html | Club defaults | Approved 2026-12-10: "7/6 organaiser sets up is approved" | Current |
| 18 | Policies | Policies.dc.html | `/organiser/placement-rules`, Policies (P14) | Approved 2026-12-10 | Current |
| 10 | Members (organiser) | Members.dc.html | `/organiser/members` | Approved 2026-12-10: "7/6 organaiser sets up is approved" | Current; laid out as board 10b (NEW, approved 2026-12-16, not built) |
| 10b | Members: search first, merges suggested (phone and desktop) | [options/members/Members.dc.html](options/members/Members.dc.html) | `/organiser/members`: the layout of board 10 on a phone and on desktop (FR-042, T306); board 10's actions and rules stand | Approved by Martin 2026-12-16: "Approve as drawn" | T306 NEW (approved 2026-12-16, not built) |
| S1 | One save bar for every form (shared) | [options/save-bar/SaveBar.dc.html](options/save-bar/SaveBar.dc.html) | The save bar on Policies, Club settings, My account, Notifications, Admin Theme, Email and Backups, and Series (FR-055f, T307) | Approved by Martin 2026-12-16: "Approve as drawn" | T307 NEW (approved 2026-12-16, not built) |
| S2 | One compact list for every long list (shared) | [options/compact-list/CompactList.dc.html](options/compact-list/CompactList.dc.html) | Audit trail, Collection, Past nights, Nights and series; Members already follows it (board 10b) (FR-055g, T309) | Approved by Martin 2026-12-16: "Approve as drawn" | T309 NEW (approved 2026-12-16, not built) |
| S3 | Organiser and admin on a phone (shared) | [options/organiser-phone/OrganiserPhone.dc.html](options/organiser-phone/OrganiserPhone.dc.html) | Dashboard next action first, Admin side menu as a selector, Stats draws only the active tab with collapsed panels (FR-055h, T310); its Build tables frame (B-08) is not approved | Approved by Martin 2026-12-16 except Build tables: "Build tables is not aproved yet. but the otehrs are" | T310 NEW (approved 2026-12-16, not built) |
| S4 | Game list filters on a phone (shared) | [options/filter-sheet/FilterSheet.dc.html](options/filter-sheet/FilterSheet.dc.html) | Collection and Edit picks on a phone: search inline, "Filters · n", a sheet with "Show n games", chips that remove (FR-018a, T312) | Approved by Martin 2026-12-16: "Approve as drawn" | T312 NEW (approved 2026-12-16, not built) |
| 24 | Audit trail (J18) | AuditTrail.dc.html | `/organiser/audit` (P18) | Approved 2026-12-10: "all approved"; [TBD]s open (plan NM-38) | Current |

### 7. System admin

| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| 25 | Admin: Theme (J19) | AdminTheme.dc.html | `/admin/theme` (P20) | Approved 2026-12-10: "all approved"; [TBD]s open (plan NM-38) | Current |
| 26 | Admin: Email (J20) | AdminEmail.dc.html | `/admin/email` (P21) | Approved 2026-12-10: "all approved"; [TBD]s open (plan NM-38) | Current |
| 27 | Admin: Import (J21) | AdminImport.dc.html | `/admin/import` (P27); the anonymised scenario only | Approved 2026-12-10: "all approved"; [TBD]s open (plan NM-38) | Current |
| 28 | Admin: Export (J22) | AdminExport.dc.html | `/admin/export` (P28) | Approved 2026-12-10: "all approved"; [TBD]s open (plan NM-38) | Current |
| 29 | Admin: Backups (J23) | AdminBackups.dc.html | `/admin/backups` (P29) | Approved 2026-12-10: "all approved"; [TBD]s open (plan NM-38) | Current |
| 30 | Admin: System admins (J24) | AdminSystemAdmins.dc.html | `/admin/people` (P31) | Approved 2026-12-10: "all approved"; [TBD]s open (plan NM-38) | Current |

### 8. Help

| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| 31 | Use with your AI assistant (J26) | McpPage.dc.html | `/me/ai-assistant` (P30) | Approved 2026-12-10: "all approved"; [TBD]s open (plan NM-38) | Current |

### 9. Awaiting approval

| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| 35 | First steps on the night page | FirstSteps.dc.html | `/n/{link}/nights/{id}`, a newcomer checklist card at the top; visitor and member views | Awaiting approval (redrawn 2026-12-11) | Awaiting approval |
| 35b | Home with First steps | FirstStepsHome.dc.html | `/`, the compact card under the next-night hero | Awaiting approval (redrawn 2026-12-11) | Awaiting approval |
| 35c | First steps (phone) | FirstStepsPhone.dc.html | The night page on a phone: progress bar and current step, expands on tap | Awaiting approval (redrawn 2026-12-11) | Awaiting approval |
| 36 | How this night works | HowItWorks.dc.html | A night's own guide, linked from the night page and First steps; `/how-it-works` uses the same layout for the club default | Awaiting approval (redrawn 2026-12-11) | Awaiting approval |
| 36b | How it works (phone) | HowItWorksPhone.dc.html | The same on a phone | Awaiting approval (redrawn 2026-12-11) | Awaiting approval |
| 34 options | Attendance axis options (DRAFT, 2026-12-11) | [options/attendance-axis/AttendanceAxis.dc.html](options/attendance-axis/AttendanceAxis.dc.html) | Not built; four x-axis treatments (A–D) for board 34's "Attendance per night", desktop and 390px phone | Chosen: vertical scale only (C with y-axis), 2026-12-11 | Chosen |
| 34 options | Weight trend options 1–4 (2026-12-11: 4 approved, 1 rejected, 2 and 3 DRAFT) | [options/weight/WeightOptions.dc.html](options/weight/WeightOptions.dc.html) | Not built; four designs for board 34's "Weight trend" (1 Spread, 2 Night mix, 3 Wanted vs run, 4 Your weight on the Me tab), desktop and 390px phone. Option 4 is now on board 34's Me tab (NEW) | 4 approved 2026-12-11; 1 rejected; 2 and 3 awaiting approval | 4 approved 2026-12-11; 1 rejected; 2 and 3 awaiting approval |

### 10. Archive: superseded

| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| 5 | Your emails (phone) | Emails.dc.html | `/me/emails` (was `/me/channels`) | Not approved 2026-12-10: "emails? Why is this not "notifications" with "email" and/or "push""; replaced by board 19 (approved 2026-12-10) | Superseded by 19 (Notifications), 2026-12-10 |
| 9 | Seating (organiser) | Seating.dc.html | `/organiser/seating`, which redirects to board 16 | Approved 2026-12-10: "5 - approved ..."; replaced by board 16 (accepted 2026-12-10: "accept recommendations") | Superseded by 16 (Build tables), 2026-12-10 |
| 16 option B | Build tables, two-pane board | [options/build-tables/BuildTablesB.dc.html](options/build-tables/BuildTablesB.dc.html) | Copied over BuildTables.dc.html (same content) | Approved 2026-12-10 as revised B | Superseded by 16 (Build tables), 2026-12-10; identical copy kept |
| 16b option B | Build tables (phone), option B | [options/build-tables/BuildTablesBPhone.dc.html](options/build-tables/BuildTablesBPhone.dc.html) | Copied over BuildTablesPhone.dc.html (same content) | Approved 2026-12-10 with revised B | Superseded by 16b (Build tables, phone), 2026-12-10; identical copy kept |
| 7 v2 | Nominate games v2 | Nominate.v2.dc.html | Copied over Nominate.dc.html (same content) | See board 7 | Superseded by 7 (Nominate.dc.html), 2026-12-10; identical copy kept |
| 21 v2 | Collection v2 | Collection.v2.dc.html | Copied over Collection.dc.html (same content) | See board 21 | Superseded by 21 (Collection.dc.html), 2026-12-10; identical copy kept |
| 20 | Past nights (club night history) | History.dc.html | `/past-nights`, revised by board 20 v2 (approved 2026-12-11); under Nights in the menu (decided 2026-12-10): a header link on desktop, the Me menu on a phone (decided 2026-12-11) | Approved 2026-12-10: "All approved" | Superseded by 20 v2 (PastNights.v2), 2026-12-11 |
| 22 | My account | MeProfile.dc.html (v2 copied over it; MeProfile.v2.dc.html kept) | `/me` | Approved 2026-12-10: "All approved"; v2, with the BGA username and "My want to play" (T242, T240), approved 2026-12-10: "all approved" | Superseded by 22 v3 (MeProfile.v3), 2026-12-11 |
| 22 v2 | My account v2 | MeProfile.v2.dc.html | Same content as MeProfile.dc.html | See board 22 | Superseded by 22 v3 (MeProfile.v3), 2026-12-11 |

### 11. Archive: options not chosen

| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| 16 option A | Build tables: tables first | [options/build-tables/BuildTablesA.dc.html](options/build-tables/BuildTablesA.dc.html) | Not built | Option B chosen 2026-12-10 | Option not chosen |
| 16 option C | Build tables: one game at a time | [options/build-tables/BuildTablesC.dc.html](options/build-tables/BuildTablesC.dc.html) | Not built | Option B chosen 2026-12-10 | Option not chosen |
| Nav A | Navigation: one menu, grouped by role | [navigation/project/Main.dc.html](navigation/project/Main.dc.html) | Not built | Layout C chosen 2026-12-10 | Option not chosen |
| Nav B | Navigation: switch between Playing, Organising, Admin | [navigation/project/OptionB.dc.html](navigation/project/OptionB.dc.html) | Not built | Layout C chosen 2026-12-10 | Option not chosen |

### 12. Unclear

| # | Board | File | Built as | Approved by Martin | Status |
|---|-------|------|----------|--------------------|--------|
| 6 | Home (signed in) | Home.dc.html | `/` | Approved 2026-12-10: "Home - this is aproved (why is "your pages" so parse?)"; its "Your pages" section is replaced by board 6b's (NM-30, answered) | Unclear: approved, and only its "Your pages" section is recorded as replaced by 6b; nothing says 6b replaces the whole board |

"Not recorded" means nothing in the repository says whether Martin approved the board; it is filled
in as he confirms each one. Whether each built page matches its board is checked separately.

## Consistency issues

Where a current board contradicts a later decision below. The decision wins.

Brought up to approved state 2026-12-11: every Current board except Collection (21, updated separately) now has the footer with "Powered by BGG" and the repository link, layout C's header (never wraps; Past nights in the desktop header and, on layout C's board, in the phone Me menu), every date with its year, board 19's "Notifications email" and its no-email state, the game type filter and chips on boards 1, 2, 3 and 7, and the override notes below (board 1's claim card and "Host call closed" pill, board 8's stages and self-merge notice, boards 14 and 15 as built, board 11's welcome page, Cost and Map link, board 10's Undo merge). The footer, header, Past nights, dates and Notifications email issues are cleared.

- **Board 1's other hero lines** (voting closed, tables published, cancelled), "Not open yet" and the link to board 4 once tables are published are not yet drawn on board 1.
- **"Host call closed" pill**: board 1 shows it. Board 17 (Nights list)
  draws only open phases, which the decision does not cover.
- **Player count includes the host once**: boards 4, 16, 16b, 33 and 33b count the host once; no
  contradiction found.

## Later decisions that override the boards

These were decided after the boards were drawn. Where a board disagrees, the decision wins; build
the rest of the board as drawn.

- Navigation is layout C, not the menus drawn on the page boards
  ([FR-055](../archive/001-first-slice/spec.md), [T217](../archive/001-first-slice/tasks.md)).
- The current night first: the club link, Home for a known club and Nights open the one active
  night's page directly ([FR-055b](../archive/001-first-slice/spec.md), [T230](../archive/001-first-slice/tasks.md)).
- Hosting happens on the night's page with the other hosts' games in view; there is no separate
  hosting page. Board 7 (Nominate games) becomes part of board 1's night page
  ([FR-012c](../archive/001-first-slice/spec.md), [T231](../archive/001-first-slice/tasks.md)).
- A host can offer a game that is not on BGG ([FR-012d](../archive/001-first-slice/spec.md), [T232](../archive/001-first-slice/tasks.md)).
- Theme and Email are under `/admin`, for system admins, not in the organiser's pages
  ([FR-055](../archive/001-first-slice/spec.md), plan P20 and P21).
- "Placement rules" is named Policies; "Volunteer" is named Open host call
  ([FR-055](../archive/001-first-slice/spec.md)).
- "Use with your AI assistant" is in no menu and on no tile; it is the MCP page of the person's own
  account page ([T218](../archive/001-first-slice/tasks.md), plan P30).

Decided by Martin on 2026-12-10 (he accepted every recommendation):

- **Board 1, the night's page** ([FR-055c](../archive/001-first-slice/spec.md), [T233](../archive/001-first-slice/tasks.md)):
  layout C's header with the board's body as drawn. A "Host games" button in the "Coming along?"
  card opens the BGG search and the host's nominations in place, above "Games offered", with the
  other hosts' games and who picked them in view (T231); the search has a "Not on BGG? Add it
  yourself" link opening the NM-28 form (T232). One phase pill per phase from the night's timeline,
  with its close date and time, or "until an organiser closes it". With no capacity set: "{n}
  coming" and no bar. The footer's fixed bit.ly link becomes the club link with a Copy button. The
  games search (complexity band, host, BGG mechanism) stays beside the board's people search.
  Published tables move to the board 4 page, linked from the night once published; "Join the club"
  and sign-in go to layout C's header and Me menu. The "Game nights" list above the night is
  dropped. The help note stays, at the end. One hero line for each state: voting closed (late
  sign-up, no ballot), tables published, cancelled or moved. Phone: superseded 2026-12-16 by board
  1c (below); the sections no longer stack in the board's order.
- **Board 5, Your emails**: at `/me/emails` (was `/me/channels`; superseded 2026-12-10: the page is board 19 at `/me/notifications`, and `/me/emails` redirects there), inside the account page `/me`;
  the MCP page is `/me/ai-assistant`, reached only from inside `/me` (T218).
- **Board 17, the nights list** ([FR-055d](../archive/001-first-slice/spec.md), [T230](../archive/001-first-slice/tasks.md)):
  every scheduled night is listed; an unopened night opens board 1 with "Not open yet — opens
  {when}" and no actions. "Join the club" (the name step) shows first, in its current look, only to
  a browser with no name. Each night shows its phase, close time and "you're hosting", and the
  nights view's MCP tool returns the same fields. Tags: "Open now" and "Next night". Phone tabs as
  drawn.
- **Board 18, Policies** ([FR-044a](../archive/001-first-slice/spec.md), [T222](../archive/001-first-slice/tasks.md)):
  club, series and night policies screens are all built now (`GET · PUT /api/series/{id}/policies`,
  `GET · PUT /api/game-nights/{id}/policies`; tools `get_policies` and `set_policies` with a scope of
  club, series or night). A series or night inherits until changed and a night freezes its policies when it
  opens; it turns policies on or off and changes their settings, in the club's order. Groups shown:
  Keep apart always; Newcomers when NewcomerNights is 1 or more; Teaching when any series uses a
  teaching choice; any policy that is on. "Manage pairs (n)" expands in place; "Mark new" leaves the
  page and stays on Members (board 10). "Save policies" and "Cancel" are on the shared save bar (board S1); pairs save at once. The
  host's table-teach switch is `PUT /api/game-nights/{id}/nominations/{nid}/table-teach`, tool
  `set_table_teach` (T221). Item 18.8: fairness stays hidden, since it is feature 002's and not built.
- **"Are you one of these people?"** (no board; decided by Martin 2026-12-10,
  [FR-006a](../archive/001-first-slice/spec.md), [T234](../archive/001-first-slice/tasks.md)):
  the one-time step on board 1 for a signed-in member not yet linked to a name-only member. A signed-in member never sees "Join the club".
  Superseded 2026-12-11 (it was "a simple list"): a short card over the night page, never above the
  whole night, with a "Type your name" search first, 3 to 5 suggested name-only members closest to
  the sign-in name before any typing, "None of these, I'm new" always visible, and a confirm on pick
  ("You're {name}? Your past sign-ups and votes become yours."). Never the full list of names. A
  member whose account is already linked never sees it.
- **Boards 2 to 16** (decided by Martin 2026-12-10, his words in the table above): approved except
  board 5. Board 7: the games in the host's search and list show as the shared game card with full
  information, and expansions are not listed as games to host; they are added to a base game
  (FR-012c). Board 4: a multi-column view on wider screens, reusing the board 16 tables view for
  the published tables a person sees (FR-026). Board 5: to be redrawn as a Notifications page, with
  email and/or push per notification (FR-055); nothing on it is built until then. Board 6: why
  "Your pages" is so sparse is open (plan NM-30). Missing boards he noticed: a history page, a
  Collection page, and where a person sets their BGG name (plan NM-31).
- **Board updates needed (decided 2026-12-10; not yet drawn)**: board 7 to show, per game, how many
  members want to play it on BGG and which (T241); board 21 to show each game's owners (T236); board
  22 to add an optional BGA username (T242). Nothing on them goes to the builder until Martin
  approves the updated boards. Member settings (P17) are folded into board 22, no separate page.
- **Boards 19 to 22 and 6b** (approved by Martin 2026-12-10: "All approved"): board 19,
  Notifications, replaces board 5; board 6b's fuller "Your pages" replaces board 6's version of that
  section, answering NM-30; boards 20 (Past nights), 21 (Collection) and 22 (My account, `/me`) are
  designed. Every [TBD] left on these boards stays an open question (plan NM-32).
- **Theme and Email**: moved to `/admin` as they are; boards 25 and 26 now show them (approved 2026-12-10).
- **Boards 23 to 31 and the updated boards 7, 21 and 22** (approved by Martin 2026-12-10: "23 - approved (each of the links needs configured. maybe we can save markdown and links?" and then "all approved"): each v2 board was copied over its original, and the v2 file kept. Board 7 now shows want-to-play counts (T241); board 21 each game's owners (T236); board 22 the BGA username and the member's own want-to-play list (T242, T240). Board 23's links are configured, not fixed: a system admin edits the welcome page's text (markdown) and its links (FR-001e); the links drawn stand in for the configured ones. Where that editor lives, and whether it needs a board, is open (plan NM-37). Every [TBD] left on these boards is an open question (plan NM-38) and does not block building the rest.
  Superseded 2026-12-10 (below): the welcome page's text and links are edited by organisers in Club settings, not by a system admin (NM-37 closed).

Differences as built, accepted by Martin 2026-12-10 ("accept recommendations"); each is now the design:

- **Everywhere**: the Organise side menu and the theme colours, as built.
- **Board 18, Policies**: Teaching always shows; policies are in the club's order, so not hard-first; no "[to decide]" notes.
- **Board 8, Dashboard**: the real phases and wording, with no "Table sorting" stage.
- **Board 11, Club settings**: Up and Down buttons to order the policies.
- **Board 10, Members**: one club link card; Mark new, Make organiser, Step down and the New badges are kept.
- **Boards 14 and 15, Night control**: two phases; Extend with a date and time box; the WhatsApp notice and On paper are kept.
- **Board 1, the night's page**: no "moved" hero line; "Coming up" for unopened nights; "Sign in instead" in the join box.
- **Board 22, My account**: the email is read-only. Superseded 2026-12-11 by board 22 v3 (approved 2026-12-11): the sign-in is read-only, and a separate notifications email can be changed (FR-027b, T251).
- **Board 20, Past nights**: no "Not on BGG" label until T232.
- **Boards 6 and 6b, Home**: statuses simplified (no status on Policies or Audit trail; "Your picks" only while voting is open), but the Members tile keeps "· n new".
- **Board 9, Seating**: replaced by board 16; `/organiser/seating` redirects to `/organiser/build-tables`.

Decided by Martin 2026-12-10 ("accept recommendations"):

- **Board 19, Notifications** is at `/me/notifications`; `/me/emails` redirects there.
- **Board 20, Past nights** sits under Nights in the menu (closes NM-31's navigation part for Past nights).
- **Home** shows an Admin section to system admins, and no Notifications tile.
- **Board 23, the welcome page**: its text and links are edited by organisers in Club settings (closes NM-37; FR-001e). As built (T246): the drawn text is the club's markdown (the opening line, then a card per "## " heading, the first being How to join, whose button is the first link); the facts are the usual night, times and venue from Club defaults; Find us lists the links. Coming up is not shown (FR-001c: a visitor sees no game nights), nor are "Free" and Map, which no setting holds.

Decided by Martin 2026-12-11 ("Take recommendations"), on GameKnights' differences:

- **Board 23, Welcome**: a visitor sees no nights or links ([FR-001c](../archive/001-first-slice/spec.md) stands). The board's "Coming up" becomes a single line, "Next night: <date>", with no link.
- **Board 11, Club settings**: two optional fields, "Cost" (shown on the welcome page as a fact, for example "Free") and "Map link" ([T247](../archive/001-first-slice/tasks.md)).
- **Board 8, Dashboard**: the self-merge line stays "until dismissed"; it is listed by `list_name_claims` and dismissed by `DELETE /api/members/{id}/claim-notice` and `dismiss_name_claim` ([T234](../archive/001-first-slice/tasks.md)).
- **Board 10, Members**: "Undo merge" is a full undo: each module keeps a MergeRecord, and both people come back whole, with clashing entries kept.
- **Boards 27 and 28, Import and Export**: for system admins only.
- **Board 21, Collection**: at `/collection`, under Nights in the menu, for signed-in members only. Hiding your own collection and showing the organiser the sync's progress or failures are later (plan NM-38).
- **Board 20, Past nights**: a header link on desktop, and in the Me menu on a phone.
- **Board 24, Audit trail**: "What" reads "kind: subject" until the wording of kinds and channels is decided ([TBD], plan NM-38).
- **Want to play** (boards 7, 21, 22): stored in Library, not Tastes (docs/archive/design.md).

Decided by Martin 2026-12-11, on later boards and layout:

- **Board 1, the night's page**: after the host call, its phase pill reads "Host call closed".
- **Every page (layout C)**: the header stays within the page width and its items never wrap or
  overflow; a footer on every page has the "Powered by BGG" logo and a link to the GameKnights
  repository ([FR-055](../archive/001-first-slice/spec.md)).
- **Boards 32 and 32b, Game type**: approved (FR-013, FR-018a, [T248](../archive/001-first-slice/tasks.md)).
- **Boards 20 v2, 33 and 33b, Past nights and the past night page**: approved; `/past-nights` and
  `/past-nights/{date}`, with `GET /api/past-nights/{date}` and the MCP tool `get_past_night`
  ([T235](../archive/001-first-slice/tasks.md)). Every date shows its year.
- **Player count**: a table's player count always includes its host, once (for example, the host and
  3 others is 4 players). This holds on every board that shows a table, seat count or player range.
- **Boards 34 and 34b, Stats**: approved; the stats are stored and recomputed when what they depend on
  changes ([T249](../archive/001-first-slice/tasks.md)).
- **Board 1c, the night's page layout** (approved by Martin 2026-12-16, "Approve as drawn";
  [FR-055c](../archive/001-first-slice/spec.md), [T305](../archive/001-first-slice/tasks.md)): on a phone the
  hero is compact and holds "I'm coming" (or "You're coming ✓" with Change and Host games); a Games / Who's
  coming switch follows, Games first for everyone, remembered per browser; game rows are compact with 1st, 2nd
  and 3rd buttons and a "who" expansion holding the voters' names, video and BGG links; the filters open in a
  bottom sheet from a "Filters (n)" button, hidden when a night has fewer than 8 games (search stays); people
  rows are one line and expand to their picks and Edit; the picks bar is one line and expands on tap; the help
  is one line with a link to How this night works. On desktop the games (filters inline, cards two across)
  and the full Who's coming table sit side by side, with "I'm coming" in the hero. Layout only: no API or MCP
  operation changes (picking from a game row uses the existing picks operation, `set_my_picks`).
- **Board 10b, the Members layout** (approved by Martin 2026-12-16, "Approve as drawn";
  [FR-042](../archive/001-first-slice/spec.md), [T306](../archive/001-first-slice/tasks.md)): the club link is one
  row with Copy, and Reset (with its confirm) in its ⋯ menu on a phone; Accounts and Name-only are tabs on a
  phone, opening on Name-only, and side by side on desktop; a name search covers everyone; Name-only filters
  All, New and "Matches an account", a match being the same full name or the same first name and surname
  initial as an account holder; one row per person, with New and "Matches {name}" badges; on a phone ⋯ opens a
  sheet with the person's actions (merge into an account with the suggested match first and a search of the
  rest, the same confirm; Mark new or Not new; for accounts Make organiser or Step down and Undo merge); on
  desktop Merge… (the same picker) and Mark new stay on each row; 25 a page on a phone, 50 on desktop, with
  "Show more"; "Add a name-only member" is a button that opens the field; the help is one line with a link.
  The suggested match is decided by Membership and returned with the members list (`GET /api/members`, `list_members`); the rest is layout only.
- **Board 16c, Build tables on a phone** (approved by Martin 2026-12-16, "Approve v2";
  [FR-022c](../archive/001-first-slice/spec.md), [T311](../archive/001-first-slice/tasks.md)): supersedes board 16b's
  phone layout. Top bar: the night switcher, Tools and Publish. A status line under it: seated of total, Draft or
  Published, the problem count (opening Checks), tables against the limit and first choices met. Tables are one
  line each (number, game, seats, ⚠ when a hard rule is broken) and open to show points, players, teaching,
  "Watch a video", each person's rank badge and New mark, and rule warnings and hints on the seat. No ✕ beside
  names: a person's sheet has Move to… and Not seated. Each table's ⋯: Focus, Who wants this, Swap game,
  Teaching, Remove table; focusing filters the tray to that game's voters and a tap seats them there. The Not
  seated tray is docked to the tab bar, open while anyone is not seated, each person with their best place and
  "Other table…". "Seat at…" is ranked: their picks with room, other tables with room, then over the limit.
  Every move shows Undo. Tools: How to build (preview, Use these or Keep my tables), Rebuild, Undo, Redo, Games
  by points (games to run, points per rank, voters by game), Add a table, Checks, History, This night's
  policies, On paper, Clear all, Keyboard help; every disabled control says why. Desktop keeps its layout and
  drag and drop and gains the ranked "Seat at…", the status line and Undo after each move.
- **Board 17d, join with one name field** (approved by Martin 2026-12-16, "Approve as drawn"; names stay unique,
  "Keep today's rule"; [FR-055d](../archive/001-first-slice/spec.md), [T314](../archive/001-first-slice/tasks.md)):
  "Join the club" is one name field. From 2 letters a new `suggest_names` operation returns up to 5 club names
  starting with what's typed (first name or surname), each with "last came {date}"; the last line is always
  "I'm new: join as …". Picking a name confirms ("Join as Sam Pike?", That's me / Not me). An exact existing name
  is not added again: "If that's you, pick it; if not, add something to tell you apart". A combobox for keyboard
  and screen readers. The nights view no longer sends every known name. Replaces the separate "Been before? Pick
  your name" drop-down.
- **Board 17c, "I'm coming" on the nights list** (approved by Martin 2026-12-16, "Approve as drawn";
  [FR-055d](../archive/001-first-slice/spec.md), [T313](../archive/001-first-slice/tasks.md)): each open night's card has
  "I'm coming"; one tap signs the person up, the button becomes "You're coming ✓" with "Pick your games →", and a
  message offers Undo. A browser with no name gets the name step in a sheet first. Not open yet: no button; at the
  places limit: "Full"; after Voting closes it signs up a latecomer with no ballot (J27). The person stays on the
  list; hosting actions stay on the night page.
- **Board S4, game list filters on a phone** (approved by Martin 2026-12-16, "Approve as drawn";
  [FR-018a](../archive/001-first-slice/spec.md), [T312](../archive/001-first-slice/tasks.md)): on a phone, Collection
  and Edit picks use board 1c's pattern: search inline and sticky, a "Filters · n" button opening a sheet of 44 px
  toggles (mechanisms under "More filters"), "Show n games", Clear and Cancel, a chip under the search for each filter
  on (tap to remove), and "n of m games". Filters are remembered per browser for each page. New filters: players,
  playing time and teaching on both pages, and "Hide what I've picked" on Edit picks. Desktop keeps its inline filters.
- **Board S3, organiser and admin on a phone** (approved by Martin 2026-12-16 for Dashboard, Admin and Stats;
  Build tables not approved; [FR-055h](../archive/001-first-slice/spec.md), [T310](../archive/001-first-slice/tasks.md)):
  on a phone the Dashboard opens on the current night's next action (Build tables, Close voting or Publish) with
  "Copy reminder for WhatsApp" beside it, the rest below; the Admin side menu is an "Admin page" selector that
  opens the chosen page; Stats draws only the active tab, its first panel open and the rest collapsed. Desktop
  is unchanged. Layout only. The Build tables tray frame is not approved and is not built.
- **Board S2, the shared compact list** (approved by Martin 2026-12-16, "Approve as drawn";
  [FR-055g](../archive/001-first-slice/spec.md), [T309](../archive/001-first-slice/tasks.md)): every long list
  (Audit trail, Collection, Past nights, Nights and series; Members as board 10b) is a search over every item,
  filter chips, a count ("Showing 25 of 212", announced politely), one summary row per item at least 56 px tall
  that expands in place, and "Show more" (25 a page on a phone, 50 on desktop); "Nothing matches" offers Clear
  search. Search, filters and paging run on the server. Desktop keeps a table with the same controls. Audit
  trail filters: All, Nights, Members, Settings. Board 20's ten past nights a page gives way to this.
- **Board S1, the shared save bar** (approved by Martin 2026-12-16, "Approve as drawn";
  [FR-055f](../archive/001-first-slice/spec.md), [T307](../archive/001-first-slice/tasks.md)): every form that saves
  on a button has one bar instead of its own Save buttons. It is hidden until something changes, then reads
  "{n} unsaved changes" with Cancel and Save {thing}, sticky at the bottom of the form (above the tab bar on a
  phone, at the foot of the content column on desktop), with scroll padding so a focused field is never under
  it. Each edited setting shows "Changed". Save saves every changed part of the page together (My account's
  You and Notifications email; Club settings' defaults and welcome page), then shows "Saved ✓" briefly; if a
  part fails, the parts that saved stop counting and the bar stays with the failed parts and their reason, nothing lost. Cancel restores every value. Leaving with unsaved
  changes asks: Save and leave, Leave without saving, or Stay. A changed notifications email still needs
  confirming ("Check your inbox to confirm"). Actions that save at once (Manage pairs, Reset link, Members'
  merges and roles) keep doing so. Every board's own Save buttons on these pages give way to the bar.
- **Boards35–36b, newcomer guidance**: historical source boards; revised R08 remains pending. Attendance first, hidden provenance, configured/manual times and the stable night-ID guide route are settled in design/spec (FR-062/T265).
- **Board 22 v3, My account** (approved by Martin 2026-12-11): sign-in is handled by Auth0 and identified by the
  Auth0 identity, never by email; My account shows it read-only ("Signed in with Google as {name or
  email}"). A separate "Notifications email", which the member sees and changes, is where emails go;
  it defaults to the email from sign-in (decided by Martin 2026-12-11: "Notification email should
  default to the sign-in email"). With no confirmed notification destination, the member gets no emails and the page says so. Confirmation and status-only organiser visibility are required by FR-027b/027c and T261; R06 revised visual states remain pending.
