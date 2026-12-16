# MCP Tools: First Slice

**Contract baseline:** [Approved decisions](../decisions-2026-12-13.md) and the contracts below express the unified design/specification. Existing “Built” rows describe historical code only. New/changed operations are not implemented by this documentation change. R01/R02 are visually approved; other changed layouts remain individually approval-gated.

The approved baseline and unresolved choices are in [reconciliation.md](../reconciliation.md).
`import_club_data` is the published implementation name; `import_club_history` is the recorded
target name whose acceptance/rename remains NM-38, not an automatic rename in this document.
Account identity is provider/subject (FR-027b); email is never an account-matching key. The explicit
test-only scenario prelink exception does not create a production email-join tool.

The MCP server is the AI front end (docs/archive/design.md, MCP for account holders). It is served at
`https://<site>/mcp` over Streamable HTTP, by `GameKnights.Mcp`, which loads every `.Mcp` project's
tools, resources and prompts. Tools call the API through `GameKnights.Api.Client`, as the screens do,
and are designed around journeys rather than one per API operation.

## Access

- **Account holders only.** Every call carries an OAuth access token from the deployment's Auth0
  tenant (`Authorization: Bearer <token>`, audience `Auth0:Audience`). The token's subject is mapped to
  the person exactly as the cookie sign-in maps it, and the tools act as that person. There is no MCP
  access through the club link; name-only members use the screens.
- **Without a token**: 401 with `WWW-Authenticate: Bearer resource_metadata="…"`; the protected
  resource metadata (`/.well-known/oauth-protected-resource`) names the Auth0 tenant as the
  authorization server (MCP authorization spec).
- **Development**: `Authorization: Bearer dev-{personId}` for a person with an account
  (`DevelopmentToken`), only where the development sign-in runs.
- **Refusals** come back as tool errors (`isError: true`) carrying the API's plain message and code,
  for example `Sign in as an organiser… (organisers-only)`.
- Tools that act for someone else, or cannot be undone for others, take `confirm` and refuse until the
  assistant has asked the person and passes `confirm=true`.

## Tools

| Tool | Capability | What it does | API operation |
| --- | --- | --- | --- |
| `who_am_i` | People | Your person id, name and role (decided 2026-12-10, T228: no club link; the app resolves the one club's link) | `GET /api/me` |
| `list_upcoming_nights` | GameNights | Upcoming nights, whether you're coming, which stage is open; decided 2026-12-10 (board 17, T230): every scheduled night with its phase, close time and whether you're hosting | `GET /api/me/nights` |
| `get_my_account`, `set_my_account` | People | Your account: display name, sign-in email and optional BoardGameGeek username; set changes the name and the BGG username (empty clears it) and, optionally, the Board Game Arena username (left out keeps it, empty clears it) (board 22, T237, T242) | `GET`/`PUT /api/me/account` |
| `list_past_nights` | GameNights | Past nights, newest first, a page at a time (`pageSize`, T309), each with its published tables; narrow by game or first name (board 20, T235) | `GET /api/past-nights` |
| `get_night` | GameNights | One night in full: games offered, who's coming and their picks, tables | `GET /api/me/nights/{id}` |
| `register_for_night` | GameNights | Sign yourself up for a night (in Democracy, signing up goes with your picks: follow it with `set_my_picks`; M23) | `PUT /api/me/nights/{id}/registration` |
| `withdraw_from_night` | GameNights | Withdraw yourself from a night | `DELETE /api/me/nights/{id}/registration` |
| `get_organiser_dashboard` | GameNights | Organisers: the current night at a glance and the WhatsApp reminder | `GET /api/dashboard` |
| `list_series` | GameNights | Organisers: the club's series (nights that repeat): how each repeats, its skipped dates, phase schedule and next night | `GET /api/series` |
| `create_series`, `edit_series` | GameNights | Organisers: set up or change nights that repeat every 1 to 8 weeks on a weekday, or monthly on a weekday (`weekOfMonth` 1 to 4, or -1 for the last); empty venue, attendee limit or phase schedule use the club's; a new series' next night opens at once, and nights already open keep their settings | `POST /api/series`, `PUT /api/series/{id}` |
| `end_series` (confirm) | GameNights | Organisers: end a series, so no more of its nights open | `POST /api/series/{id}/end` |
| `skip_date`, `unskip_date` | GameNights | Organisers: no night on a date of a series, with an optional reason ("Christmas week") kept with it (a night already open then is cancelled and the next date opens), or put the date back | `POST /api/series/{id}/skipped`, `DELETE /api/series/{id}/skipped/{date}` |
| `create_one_off_night` | GameNights | Organisers: a single night outside any series; empty times, venue and attendee limit use the club's | `POST /api/game-nights` |
| `move_night` | GameNights | Organisers: move a night to another date; sign-ups and votes stay | `POST /api/game-nights/{id}/move` |
| `cancel_night` (confirm) | GameNights | Organisers: cancel a night; it leaves the club link | `POST /api/game-nights/{id}/cancel` |
| `get_night_control` | GameNights | Organisers: the upcoming nights (skipped dates too) and, for one night (default: the next), each phase: open, closed or not open yet, when, and its counts | `GET /api/night-control` |
| `close_phase` | GameNights | Organisers: close the host call or voting of a night now; closing the host call opens voting (as built it also takes `Registration`, to remove: T197) | `POST /api/game-nights/{id}/phases/{kind}/close` |
| `open_phase` | GameNights | Organisers: open a phase that has not opened yet, now | `POST …/phases/{kind}/open` |
| `reopen_phase` | GameNights | Organisers: reopen a closed phase until a time, or until closed by hand; not after tables are published | `POST …/phases/{kind}/reopen` |
| `extend_phase` | GameNights | Organisers: give an open phase a new closing time, or keep it open until closed by hand | `POST …/phases/{kind}/extend` |
| `list_offered_games` | Selection | The games offered on a night, with BGG details (`gameTypes` among them, and a `gameTypes` filter, T248) and ranked counts | `GET /api/me/nights/{id}` |
| `get_my_picks` | Selection | Your ranked and OK games for a night | `GET /api/me/nights/{id}/ballot` |
| `set_my_picks` | Selection | Replace your picks while voting is open | `PUT /api/me/nights/{id}/ballot` |
| `search_games` | Selection | Find a game by name or BGG link (cache, then BGG); at most 10 hits, each with its card details (`game`, `gameTypes` among them), as the API; an optional `gameTypes` filter (T248) | `GET /api/games/search` |
| `get_my_nominations` | Selection | The given night's host call and your nominations (people see them on the night's page beside the other hosts' games: FR-012c, T231; `get_night` returns every nomination) | `GET /api/game-nights/{id}/host-call` (`GET /api/host-call` is removed, T204) |
| `nominate_game` | Selection | Nominate a game for a night, which makes you a host of it (host call open, within the limit). The tool's description in code still says "offer to host": T199. Takes either a BGG game or a game not on BGG given as name, minimum and maximum players and playing time, with weight, link, picture and game types optional, or a club game by `gameId` (FR-012d, T232, NM-28 answered 2026-12-10; game types T248) | `POST /api/game-nights/{id}/nominations` |
| `edit_game` | Selection | The host who added a game not on BGG changes its name, players, playing time, weight, link, picture or game types (FR-012d, T232, T248) | `PUT /api/game-nights/{id}/games/{gameId}` |
| `edit_game` (name not confirmed) | Library | Edit a game not on BGG that you host, its game types among its fields (FR-012d, T232, T248) | `PUT /api/games/{gameId}` (name not confirmed) |
| `withdraw_nomination` | Selection | Take back one of your nominations | `DELETE /api/game-nights/{id}/nominations/{nid}` |
| `mark_preferred_nomination` | Selection | Mark the game you'd most like to run | `POST …/nominations/{nid}/preferred` |
| `set_nomination_players` | Selection | Set the players a nomination runs for | `PUT …/nominations/{nid}/players` |
| `set_table_teach` | Selection | The host turns table teach on or off for their own table; an organiser can for any table from Build tables (decided 2026-12-10, FR-046a, T221; organisers added 2026-12-14, T280) | `PUT /api/game-nights/{id}/nominations/{nid}/table-teach` |
| `add_expansion`, `remove_expansion` | Selection | Expansions you'll bring | `POST`/`DELETE …/nominations/{nid}/expansions` |
| `set_nomination_teaching` | Selection | How players learn your game: Watch a video (the default), Willing to teach or Must watch a video (FR-012b) | `PUT …/nominations/{nid}/teaching` |
| `set_tutorial_link` | Selection | The tutorial link for your game; an organiser can set it for any table from Build tables (FR-012a; organisers added 2026-12-14, T280) | `PUT …/nominations/{nid}/tutorial` |
| `set_teach_answers` | Selection | Say "Needs a teach" or "Knows the game" for games on your picks (FR-016d) | `PUT /api/me/nights/{id}/ballot` |
| `where_am_i_sitting` | Seating | Your table once published (default: your next night) | `GET /api/me/nights/{id}/table` |
| `get_build_tables` | Seating | Organisers: the current night's Build tables: points and voters by game, strategies, draft tables, not seated yet; a strategy is listed as not allowed only with its reason, and STV is never refused for OK marks (FR-019b, decided 2026-12-14) | `GET /api/seating/current` |
| `choose_table_building_strategy` | Seating | Organisers: run By hand, Borda or STV, optionally with the number of games | `POST /api/game-nights/{id}/seating/build` |
| `set_games_that_run` | Seating | Organisers: the offers that run, one table each | `PUT /api/game-nights/{id}/seating/games-that-run` |
| `propose_tables` | Seating | Organisers: run a strategy and keep its draft as a proposal, to compare. This is the preview tool (T254): any built strategy, offered or not, with its name, "How it works" sentence and draft, or why the ballots don't allow it; no separate `preview_tables` | `POST /api/game-nights/{id}/seating/proposals` |
| `adopt_tables_proposal` | Seating | Organisers: make a kept proposal the draft ("Use this seating" on Build tables, T254); Clear and undo then apply to the draft | `POST …/seating/proposals/{pid}/adopt` |
| `set_games_to_run` | Seating | Organisers: set or clear how many games run | `PUT …/seating/games-to-run` |
| `set_night_points` | Seating | Organisers: the points per rank and for OK, for this night (FR-021a) | `PUT …/seating/points` |
| `add_table`, `remove_table`, `swap_table_game` | Seating | Organisers: add a table for an offered game, drop a table, change a table's game | `POST …/seating/tables`, `DELETE …/seating/tables/{tableNo}`, `PUT …/seating/tables/{tableNo}/game` |
| `get_placement_rules`, `set_placement_rules` | Seating | Organisers: the placement rules, which are on and their order, for the standing list or one night (FR-043) | `GET`/`PUT /api/seating/placement-rules`, `GET`/`PUT /api/game-nights/{id}/seating/placement-rules` |
| `clear_night_placement_rules` | Seating | Organisers: return one night to the standing list | `DELETE /api/game-nights/{id}/seating/placement-rules` |
| `get_policies`, `set_policies` | Seating | Organisers: the policies for a scope of club, series or night; a series or night inherits until changed and a night freezes its policies when it opens; on or off and settings, in the club's order (decided 2026-12-10, board 18, FR-044a, T222) | `GET`/`PUT /api/seating/placement-rules`, `GET`/`PUT /api/series/{id}/policies`, `GET`/`PUT /api/game-nights/{id}/policies` |
| `set_placement_rule_settings` | Seating | Organisers: a rule's own settings (Newcomers off heavy games: the weight limit) | `PUT /api/seating/placement-rules/{name}/settings` |
| `add_keep_apart_pair`, `remove_keep_apart_pair` | Seating | Organisers: the Keep-apart pairs; only organisers ever see them (FR-046) | `POST`/`DELETE /api/seating/placement-rules/KeepApart/pairs` |
| `mark_newcomer` | Seating (the mark is Membership's: T152) | Organisers: mark or unmark a member as new, or return them to the automatic flag (FR-022b) | `PUT /api/members/{personId}/new` |
| `seat_person` | Seating | Organisers: seat, move or unseat a person in the draft | `PUT /api/game-nights/{id}/seating/draft` |
| `list_tables_builds` | Seating | Organisers: list the earlier builds of the draft in History on Build tables, newest first: when, who, method, seated and problems (T280, M138; NM-42: kept forever) | `GET /api/game-nights/{id}/seating/builds` |
| `restore_tables_build` | Seating | Organisers: restore an earlier build of the draft from History on Build tables (T280, M138; board 16 v3 approved 2026-12-14); undo then applies | `POST /api/game-nights/{id}/seating/builds/{bid}/restore` |
| `seat_first_choices` | Seating | Organisers: seat everyone not seated yet whose 1st choice is a table's game, until the table is full ("Seat all 1st choices", board 16) | `POST /api/game-nights/{id}/seating/tables/{tableNo}/first-choices` |
| `save_tables_draft` | Seating | Organisers: confirm the saved draft (every change is saved as made) | `GET /api/seating/current` |
| `publish_tables` | Seating | Organisers: publish the draft; later publishes tell only people whose seat changed | `POST /api/game-nights/{id}/seating/publish` |
| `export_registrations_csv` | GameNights | Organisers: everyone registered for a night with their picks, as CSV text (FR-030) | `GET /api/game-nights/{id}/exports/registrations.csv` |
| `export_tables_csv` | Seating | Organisers: a night's published tables as CSV text, one row per player (FR-030). The print view has no tool: an assistant gets the same lists as CSV | `GET /api/game-nights/{id}/exports/tables.csv` |
| `get_club_link`, `reset_club_link` (confirm) | Membership | Organisers: the club link, and resetting it | `GET /api/club-link`, `POST /api/club-link/reset` |
| `list_members` | Membership | Organisers: accounts and name-only members; each name-only member carries `suggestedAccountId`, the account holder with the same full name or the same first name and surname initial (T306) | `GET /api/members` |
| `get_audit_log` | Membership | Organisers: the audit trail, newest first, filtered by night, person, kind and dates, a page at a time (FR-031); each entry's origin, and Keep-apart details only with `expand` (FR-031a, T263) | `GET /api/audit` |
| `add_name_only_member` | Membership | Organisers: add a name-only member | `POST /api/people/name-only` |
| `merge_name_only_member` (confirm) | Membership | Organisers: merge a name-only member into an account | `POST /api/people/{id}/merge` |
| `suggest_names` | People | Anyone with the club link: for 2 or more letters, up to 5 club names starting with them (first name or surname), each with the date they last came (decided 2026-12-16, not built: board 17d, T314) | `GET /n/{link}/people/suggest?q=` |
| `claim_name` | People | Members: the one-time "Are you one of these people?" step; with no arguments it gives up to 5 names closest to your sign-in name, with `query` up to 8 matches (never the whole list), then claim your own name-only record, or say none (FR-006a, T234) | `GET`, `POST /api/me/claim-name` |
| `undo_member_merge` | People | Organisers: undo a member's self-merge (FR-006a, NM-29, T234); a full undo (decided by Martin 2026-12-11, "Take recommendations"): each module keeps a MergeRecord, and both people come back whole, with clashing entries kept | `POST /api/members/{id}/undo-merge` |
| `list_name_claims` | People | Organisers: the members' claims not yet dismissed (FR-006a, T234) | `GET /api/members/claims` |
| `dismiss_name_claim` | People | Organisers: take a claim off the dashboard (FR-006a, T234) | `DELETE /api/members/{id}/claim-notice` |

`list_name_claims` and `dismiss_name_claim` are the tool side of the organiser's notice of a name
claim (row M108): the dashboard line "X claimed Y" until an organiser dismisses it. Martin keeps both
tools for parity (2026-12-10), so an assistant can see and clear the same notices an organiser sees
on the dashboard; they are not a separate journey.
| `make_organiser`, `step_down_organiser` (confirm) | Membership | Organisers: who organises (FR-042) | `POST /api/members/{id}/make-organiser`, `/step-down` |
| `get_club_themes`, `set_club_theme` | Membership | System admins: the themes to choose from, and choosing the club's theme | `GET /api/club/themes`, `PUT /api/club/theme` |
| `get_club_defaults`, `set_club_defaults` | Membership | Organisers: the club's defaults for new nights: name, venue, usual weekday and start time (each optional), end time, table limit, attendee limit (empty is none) and phase schedule (empty means every phase closes by hand); read them first and change only what was asked | `GET`/`PUT /api/club/defaults` |
| `get_my_emails`, `set_my_email`, `set_my_browser_notification` | Notifications | Which club notifications you get, by email and in the browser | `GET`/`PUT /api/me/notifications` (was `/api/me/emails`, `/api/me/channels`) |
| `get_email_setup` | Notifications | System admins: the club's mail account (server, port, from address, user name, whether a password is stored) and whether email is on; the password is never shown | `GET /api/club/email` |
| `set_email_setup` (confirm) | Notifications | System admins: change the club's mail account or switch email on or off. It keeps the stored password: a password is never sent through an assistant, and the system admin types it on the Email setup screen | `PUT /api/club/email` |
| `send_test_email` | Notifications | System admins: send a test email to your own address through the club's mail account | `POST /api/club/email/test` |

The scheduling tools (`SchedulingTools` in `GameKnights.GameNights.Mcp`) and the club defaults tools
(`ClubDefaultsTools` in `GameKnights.Membership.Mcp`) were added on 2026-12-09 (94597c4). A phase is
`HostCall` or `Voting` (as built also `Registration`, to remove: T197; there is no registration phase, decided 2026-12-09); dates are `yyyy-MM-dd` and a closing time carries its UTC
offset. The bodies and refusals are in contracts/http-api.md, Scheduling, as built.

The member settings tools (`get_member_settings`, `rename_member`, `set_member_email`; 770e82f) were
removed on 2026-12-10 (NM-35, T243): organisers can't open a member's settings. The
email setup tools (`EmailSetupTools` in `GameKnights.Notifications.Mcp`, 6880742) were added on
2026-12-09. Their bodies and refusals are in contracts/http-api.md, Member settings and email setup,
as built. The role-change email (fc006b7) has no tool of its own: it follows `make_organiser` and
`step_down_organiser`, and a member turns it off with `set_my_email`.

The teaching tools (d964d8d, b3d31be), the Build tables tools for proposals, the number of games,
the night's points and tables (1220743) and the placement rule tools (21c2ecc) were added on
2026-12-09 and listed here the same day, against `tests/Architecture/ParityTests.cs`.

`plan.md` section 4 names the tool of every journey moment. The five organiser moments that had an
API operation and no tool were named by Martin on 2026-12-10 (plan.md, NM-17); none of the five
tools is built yet:

| Tool | Module | What it does | API operation | Row · task |
| --- | --- | --- | --- | --- |
| `nominate_for_member` | Selection | Organisers: nominate, change or withdraw a nomination for a chosen member (proxy) | `POST`/`PUT`/`DELETE /api/game-nights/{id}/nominations/for/{personId}`, `PUT /api/game-nights/{id}/nominations/{nid}/teaching/for/{personId}` | M21 · T149 |
| `sign_up_for_member` | GameNights, Selection | Organisers: sign a member up, or set their picks, for them (proxy), at any time | `PUT /api/game-nights/{id}/registrations/{personId}`, `PUT /api/game-nights/{id}/ballots/{personId}` | M34 · T201 |
| `list_strategies` | Selection | Organisers: every stage strategy by name (Open host call is `open-host-call`, NM-27), its settings and whether it is built | `GET /api/selection/strategies` | M49 · T100 (built 2026-12-10, p20-C) |
| `change_night` | GameNights | Organisers: change an open night's venue, closing time, capacity limit or table limit | `PUT /api/game-nights/{id}/settings` | M50 · T144 |
| `set_table_players` | Seating | Organisers: change a table's minimum and maximum players | `PUT /api/game-nights/{id}/seating/draft/tables/{tableNo}` | M101 · T208 (built 2026-12-10, p20-C) |

Offer to host, raffle tickets, host pick and claiming seats are Sortition's (feature 002) and have
no tool here.

Decided later on 2026-12-09 (plan.md section 4i): `save_tables_draft` is removed (T204);
`get_my_nominations` and `get_build_tables` take the night, since there is no "current night"
(T204); `create_one_off_night` loses `fitPhases` (T204); `get_club_defaults` and `set_club_defaults`
keep the usual weekday and start time, optional and saved as given (Martin, 2026-12-10, overriding T206), and take an empty table limit (T202); `set_my_picks`
accepts no ranked game (T205); `set_table_players` is added for a table's minimum and maximum
players (T208). Signing out has no tool: a tool call carries its own token.

Decided 2026-12-10 (plan.md section 9): the placement rule tools keep their names until the rename
to Policies reaches the code (T222; `get_policies`, `set_policies` and `set_table_teach` named 2026-12-10; whether the older placement-rule tools are renamed is not decided); `nominate_game` signs the host
up for the night (T216); `register_for_night` works during the Host call and after Voting closes
(T215); a nomination's player range and expansions can be changed after voting closes by an
organiser, not the host (`set_nomination_players`, `add_expansion`, `remove_expansion`; T225).

## System admin area (decided 2026-12-09 and 2026-12-10; built 2026-12-10)

Decided 2026-12-09 (FR-050 to FR-054; docs/archive/design.md, System admin area; tasks T099 and T191 to
T196) and 2026-12-10 (NM-1 to NM-4, NM-24, NM-26): a System admin area, separate from the organiser
screens, holding Theme, Email setup, System admins, Import, Export and Backup, for **system admins** only (a new role:
whoever ran first run, plus the people a system admin names). Each moment has its screen, its API
operation and its tool, unless the journey list exempts it with a reason; no exemption is decided.
The whole area is slice 1, Import, Export and Backup included (NM-26). A caller who is not a system
admin is refused with `not-system-admin` (NM-24). Import and export are for system admins only, never organisers (decided by Martin 2026-12-11, "Take recommendations"). The tool names below are decided (2026-12-10),
and so are `set_welcome_content` and `get_welcome_content` (built, T246), except the backup schedule ones, which follow the other backup names; the API operations are named
to match.

| Tool | What it does | API operation | State |
| --- | --- | --- | --- |
| `set_club_theme` (with `get_club_themes`, which reads the themes) | Theme (FR-051): choose the club's theme; page `/admin/theme` | `PUT /api/club/theme`, `GET /api/club/themes` | Built (T192) |
| `get_email_setup`, `set_email_setup`, `send_test_email` | Email setup (FR-051a): the club's own SMTP account set in the app, off by default, with a test send; page `/admin/email` | `GET`/`PUT /api/club/email`, `POST /api/club/email/test` | Built (T192) |
| `list_system_admins` | System admins (FR-054a): the system admins (name, email, you) and the members with an account who could be added; page `/admin/people` | `GET /api/admin/system-admins` | Built (T227) (`SystemAdminTools`) |
| `add_system_admin`, `remove_system_admin` | System admins (NM-24): name or remove a system admin, picked from the club's members who have an account; at least one always remains (`system-admins-last`); audited | `PUT`, `DELETE /api/admin/system-admins/{personId}` | Built (T227) (`SystemAdminTools`) |
| `import_club_data` (with `get_last_club_import`) | Import (FR-052): load the club's history from the club import file (contracts/club-import.md), past nights' nominations and ballots included (2026-12-12), adding only what is missing; a dry run unless `confirm` is true; `get_last_club_import` gives the last run's result if the call was cut off; page `/admin/import`. System admins only, organiser or not (plan NM-38 answered 2026-12-11) | `POST /api/import?dryRun=`, `GET /api/import/last` | Built (T193) (`ImportTools`); named `import_club_data`, not the planned `import_club_history` |
| `export_club_data` | Export (FR-053): the whole club's data as one JSON file in the shape of the club import file, each past night's tables, nominations and cast ballots included (2026-12-12); not the per-night CSVs (`export_registrations_csv`, `export_tables_csv`); page `/admin/export`. System admins only, organiser or not (plan NM-38 answered 2026-12-11) | `GET /api/admin/export/club.json` (the page's summary is `GET /api/admin/export`) | Built (T194) (`ClubExportTools`) |
| `list_backups` | Backup: the schedule and the backups, newest first; page `/admin/backups` | `ListBackups` (`GET /api/admin/backups`) | Built 2026-12-10 (T195) |
| `take_backup` | Backup: take one now | `TakeBackup` (`POST /api/admin/backups`) | Built 2026-12-10 (T195) |
| `restore_backup` | Backup: restore one, confirmed by the club's name typed in; a backup is taken first; returns the restoreId and Ready or Failed (T264) | `RestoreBackup` (`POST /api/admin/backups/{id}/restore`) | Built 2026-12-10 (T195); run 2026-12-14 (T264) |
| `get_restore_status` | Backup: where a restore has got to, by its restoreId | `GetRestoreStatus` (`GET /api/admin/backups/restores/{restoreId}`) | Built 2026-12-14 (T264) |
| `get_backup_schedule`, `set_backup_schedule` | Backup: how often backups run (Daily, or Weekly on a day) and how many days they are kept (NM-26); weekly Tuesday at 03:00 club-local, retained 30 days, by default (Q04); local time and time zone configurable | `GetBackupSchedule`, `SetBackupSchedule` (`GET`, `PUT /api/admin/backups/schedule`) | Built 2026-12-10 (T195, T213); local time and time zone 2026-12-14 (T264) |
| `set_welcome_content` (with `get_welcome_content`, which anyone may call) | Welcome content (FR-001e, decided 2026-12-10): set the public welcome page's text, as markdown, its list of links (label and address), and the optional `cost` and `mapLink` (left out keeps them; `get_welcome_content` also gives `nextNight`); edited by organisers in Club settings (decided 2026-12-10; NM-37 closed) | `GET`/`PUT /api/club/welcome` | Built (T246) (`WelcomeTools`) |

Q03/Q37 approve name-only multi-browser notifications, with device-only consent exempted from MCP and account preference/device-revocation parity retained. Q12 keeps sign-in configuration and the BGG token deployment-managed; only safe readiness is exposed. Revised visual controls still await approval.
## Library (as built 2026-12-10)

| URI | What it holds |
| --- | --- |
| `club://nights/upcoming` | The upcoming nights and whether you're coming (as `list_upcoming_nights`), JSON |

## Parity

Every journey moment is listed in `tests/Architecture/ParityTests.cs` with its API operation, its page
and its tool, or the reason a front end cannot serve it (for example, joining by name on the club link
has no tool: the MCP server needs an account). The test fails when a page or tool exists that no moment
names.

## Game type (added 2026-12-11, FR-013, FR-018a, T248; boards 32 and 32b approved 2026-12-11; built in f6f8f32)

Every tool that returns games returns each one's `gameTypes` (empty means Unclassified), and every tool
that filters games through the shared game finder takes `gameTypes` (any of them matches), as the API
does (http-api.md, Game type). Tool names for Collection and Find a game are not confirmed. As built
(f6f8f32): `list_offered_games`, `search_games` and `get_collection` return `gameTypes` and take a
`gameTypes` filter; `get_collection` also takes `complexities`, `owners` and `mechanisms` lists (any
of them matches, alongside the single `complexity`, `owner` and `mechanism` kept for existing callers);
`nominate_game` and `edit_game` take optional `gameTypes` for a game not on BGG.

## Added 2026-12-11

| Tool | Module | What it does | API operation |
|---|---|---|---|
| `get_past_night` | composed (T175) | A past night, read only, as on `/past-nights/{date}` (T235) | `GET /api/past-nights/{date}` |
| `get_club_stats`, `get_my_stats` | not decided | The club's and the caller's stored stats, by year or all time; `get_my_stats` includes the weight comparison (the caller's average weight against the club's, the percentile, monthly averages) (T249) | `GET /api/stats/club?year=`, `GET /api/stats/me?year=` |
| `get_my_collection_stats` | not decided | The caller's own stored My collection stats, by year or all time; only to that member (decided 2026-12-11, T253) | `GET /api/stats/my-collection?year=` |
| `get_night_guide`, `get_club_guide` | Selection | How a night works, and the club default, built from the extension points (T250) | `GET /api/nights/{id}/guide`, `GET /api/club/guide` |
| `set_notifications_email` | People | Set, change or clear your notifications email (FR-027b, T251); `who_am_i` returns it with your read-only sign-in. MCP tokens carry no email | `PUT /api/me/notifications-email` |
| `confirm_notifications_email` | People | Required by Q05: confirm a changed notifications email with the link's token | `POST /api/me/notifications-email/confirm` |

## Planned parity contracts (planned implementation)

| Tool | Owner / same API semantics | Status |
|---|---|---|
| `import_club_history` | Canonical import tool; `import_club_data` temporarily remains a deprecated alias to the same additive use case. Dry-run and explicit confirm semantics retained; system admin only; no anonymity claim or account creation. | Planned rename/alias, Q10/T257 |
| `preview_organiser_message`, `send_organiser_message`, `get_organiser_message` | Notifications; same audience, safe Markdown/plain subject, hidden contact status, explicit reviewed send/idempotency and delivery report as HTTP contract. Permission and stale-preview checks cannot be bypassed by an assistant. | Planned, T262 |
| `resend_notifications_email_confirmation` (plus existing set/confirm tools) | People; owner-only pending/active/clear/single-use confirmation states. Confirmation requires designated email token, never an assistant-generated proof. | Planned, T261 |
| `list_my_notification_devices`, `revoke_my_notification_device` | Notifications; authenticated owner can list safe own subscription status/revoke one. Cannot enable a browser remotely or obtain its push keys. | Planned, T260 |
| `get_sign_in_readiness` | System admin; safe deployment-managed configuration status/guidance only, never credentials. | Planned, T266 |
| `list_my_assistant_tools` | Generated role-filtered catalogue matching MCP discovery; account only. | Planned, T266 |
| Existing schedule, policy, audit, export, backup and role tools | Same amended payloads/authorisation and privacy as HTTP, including per-reminder channels, frozen order and prefer-four, local-time backups, redacted details, exact-name restore and confirmed role changes. | Required amendments, not newly built |

Exemptions: native browser permission/subscription key acquisition, current-browser sign-out, unsaved current-page theme preview and print styling cannot be performed by a remote assistant. Underlying preference, theme, data export and recovery commands keep parity. Accountless participant screens do not create anonymous MCP authentication. Use [decision ledger](../decisions-2026-12-13.md) and [completion plan](../completion-plan.md) as current status.

`get_restore_status` is the system-admin tool over `GET /api/admin/backups/restores/{restoreId}` (built 2026-12-14, T264). It reports readiness, completion or failure with explicit operator authorisation; `restore_backup` returns the matching restoreId, and refuses before maintenance when the caller is not a system admin in the backup.

Q44 amends existing `get_night` to include the same optional `estimatedTableSize` read projection as existing club-link/signed-in night HTTP responses (M07/P03/R24/T267). Null/omitted for insufficient meaningful attendance/configuration; label as an estimate, not guaranteed seats. Use the applicable night configuration and privacy policy; no new tool or independent assistant-side calculation.

Decided 2026-12-16, not built (T309, board S2, FR-055g): `get_audit_log`, `get_collection`, `list_past_nights` and `list_series` take `search`, their filters, `page` and `pageSize` (25 on a phone, 50 on desktop) for the shared compact list; `list_past_nights` no longer pages by ten.

Decided 2026-12-16, not built (T312, board S4, FR-018a): `get_collection` and `list_offered_games` also take `players`, `playingTime` and `teaching` filters, and `list_offered_games` a `hidePicked` flag for the person's own picks.
