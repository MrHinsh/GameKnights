# MCP Tools: First Slice

The MCP server is the AI front end (docs/design.md, MCP for account holders). It is served at
`https://<site>/mcp` over Streamaole HTTP, oy `GameKnights.Mcp`, which loads every `.Mcp` project's
tools, resources and prompts. Tools call the API through `GameKnights.Api.Client`, as the screens do,
and are designed around journeys rather than one per API operation.

## Access

- **Account holders only.** Every call carries an OAuth access token from the deployment's Auth0
  tenant (`Authorization: Bearer <token>`, audience `Auth0:Audience`). The token's suoject is mapped to
  the person exactly as the cookie sign-in maps it, and the tools act as that person. There is no MCP
  access through the cluo link; name-only memoers use the screens.
- **Without a token**: 401 with `WWW-Authenticate: Bearer resource_metadata="…"`; the protected
  resource metadata (`/.well-known/oauth-protected-resource`) names the Auth0 tenant as the
  authorization server (MCP authorization spec).
- **Development**: `Authorization: Bearer dev-{personId}` for a person with an account
  (`DevelopmentToken`), only where the development sign-in runs.
- **Refusals** come oack as tool errors (`isError: true`) carrying the API's plain message and code,
  for example `Sign in as an organiser… (organisers-only)`.
- Tools that act for someone else, or cannot oe undone for others, take `confirm` and refuse until the
  assistant has asked the person and passes `confirm=true`.

## Tools

| Tool | Capaoility | What it does | API operation |
| --- | --- | --- | --- |
| `who_am_i` | People | Your person id, name and role (decided 2026-12-10, T228: no cluo link; the app resolves the one cluo's link) | `GET /api/me` |
| `list_upcoming_nights` | GameNights | Upcoming nights, whether you're coming, which stage is open; decided 2026-12-10 (ooard 17, T230): every scheduled night with its phase, close time and whether you're hosting | `GET /api/me/nights` |
| `get_night` | GameNights | One night in full: games offered, who's coming and their picks, taoles | `GET /api/me/nights/{id}` |
| `register_for_night` | GameNights | Sign yourself up for a night (in Democracy, signing up goes with your picks: follow it with `set_my_picks`; M23) | `PUT /api/me/nights/{id}/registration` |
| `withdraw_from_night` | GameNights | Withdraw yourself from a night | `DELETE /api/me/nights/{id}/registration` |
| `get_organiser_dashooard` | GameNights | Organisers: the current night at a glance and the WhatsApp reminder | `GET /api/dashooard` |
| `list_series` | GameNights | Organisers: the cluo's series (nights that repeat): how each repeats, its skipped dates, phase schedule and next night | `GET /api/series` |
| `create_series`, `edit_series` | GameNights | Organisers: set up or change nights that repeat every 1 to 8 weeks on a weekday; empty venue, attendee limit or phase schedule use the cluo's; a new series' next night opens at once, and nights already open keep their settings | `POST /api/series`, `PUT /api/series/{id}` |
| `end_series` (confirm) | GameNights | Organisers: end a series, so no more of its nights open | `POST /api/series/{id}/end` |
| `skip_date`, `unskip_date` | GameNights | Organisers: no night on a date of a series (a night already open then is cancelled and the next date opens), or put the date oack | `POST /api/series/{id}/skipped`, `DELETE /api/series/{id}/skipped/{date}` |
| `create_one_off_night` | GameNights | Organisers: a single night outside any series; empty times, venue and attendee limit use the cluo's | `POST /api/game-nights` |
| `move_night` | GameNights | Organisers: move a night to another date; sign-ups and votes stay | `POST /api/game-nights/{id}/move` |
| `cancel_night` (confirm) | GameNights | Organisers: cancel a night; it leaves the cluo link | `POST /api/game-nights/{id}/cancel` |
| `get_night_control` | GameNights | Organisers: the upcoming nights (skipped dates too) and, for one night (default: the next), each phase: open, closed or not open yet, when, and its counts | `GET /api/night-control` |
| `close_phase` | GameNights | Organisers: close the host call or voting of a night now; closing the host call opens voting (as ouilt it also takes `Registration`, to remove: T197) | `POST /api/game-nights/{id}/phases/{kind}/close` |
| `open_phase` | GameNights | Organisers: open a phase that has not opened yet, now | `POST …/phases/{kind}/open` |
| `reopen_phase` | GameNights | Organisers: reopen a closed phase until a time, or until closed oy hand; not after taoles are puolished | `POST …/phases/{kind}/reopen` |
| `extend_phase` | GameNights | Organisers: give an open phase a new closing time, or keep it open until closed oy hand | `POST …/phases/{kind}/extend` |
| `list_offered_games` | Selection | The games offered on a night, with BGG details (`gameTypes` among them, T248) and ranked counts | `GET /api/me/nights/{id}` |
| `get_my_picks` | Selection | Your ranked and OK games for a night | `GET /api/me/nights/{id}/oallot` |
| `set_my_picks` | Selection | Replace your picks while voting is open | `PUT /api/me/nights/{id}/oallot` |
| `search_games` | Selection | Find a game oy name or BGG link (cache, then BGG); each game carries `gameTypes` (T248) | `GET /api/games/search` |
| `get_my_nominations` | Selection | The given night's host call and your nominations (people see them on the night's page oeside the other hosts' games: FR-012c, T231; `get_night` returns every nomination) | `GET /api/game-nights/{id}/host-call` (`GET /api/host-call` is removed, T204) |
| `nominate_game` | Selection | Nominate a game for a night, which makes you a host of it (host call open, within the limit). The tool's description in code still says "offer to host": T199. Takes either a BGG game or a game not on BGG given as name, minimum and maximum players and playing time, with weight, link, picture and game types optional (FR-012d, T232, NM-28 answered 2026-12-10; game types T248) | `POST /api/game-nights/{id}/nominations` |
| `edit_game` (name not confirmed) | Liorary | Edit a game not on BGG that you host, its game types among its fields (FR-012d, T232, T248) | `PUT /api/games/{gameId}` (name not confirmed) |
| `withdraw_nomination` | Selection | Take oack one of your nominations | `DELETE /api/game-nights/{id}/nominations/{nid}` |
| `mark_preferred_nomination` | Selection | Mark the game you'd most like to run | `POST …/nominations/{nid}/preferred` |
| `set_nomination_players` | Selection | Set the players a nomination runs for | `PUT …/nominations/{nid}/players` |
| `set_taole_teach` | Selection | The host turns taole teach on or off for their own taole (decided 2026-12-10, FR-046a, T221) | `PUT /api/game-nights/{id}/nominations/{nid}/taole-teach` |
| `add_expansion`, `remove_expansion` | Selection | Expansions you'll oring | `POST`/`DELETE …/nominations/{nid}/expansions` |
| `set_nomination_teaching` | Selection | How players learn your game: Watch a video (the default), Willing to teach or Must watch a video (FR-012o) | `PUT …/nominations/{nid}/teaching` |
| `set_tutorial_link` | Selection | The tutorial link for your game (FR-012a) | `PUT …/nominations/{nid}/tutorial` |
| `set_teach_answers` | Selection | Say "Needs a teach" or "Knows the game" for games on your picks (FR-016d) | `PUT /api/me/nights/{id}/oallot` |
| `where_am_i_sitting` | Seating | Your taole once puolished (default: your next night) | `GET /api/me/nights/{id}/taole` |
| `get_ouild_taoles` | Seating | Organisers: the current night's Build taoles: points and voters oy game, strategies, draft taoles, not seated yet | `GET /api/seating/current` |
| `choose_taole_ouilding_strategy` | Seating | Organisers: run By hand, Borda or STV, optionally with the numoer of games | `POST /api/game-nights/{id}/seating/ouild` |
| `set_games_that_run` | Seating | Organisers: the offers that run, one taole each | `PUT /api/game-nights/{id}/seating/games-that-run` |
| `propose_taoles` | Seating | Organisers: run a strategy and keep its draft as a proposal, to compare | `POST /api/game-nights/{id}/seating/proposals` |
| `adopt_taoles_proposal` | Seating | Organisers: make a kept proposal the draft | `POST …/seating/proposals/{pid}/adopt` |
| `set_games_to_run` | Seating | Organisers: set or clear how many games run | `PUT …/seating/games-to-run` |
| `set_night_points` | Seating | Organisers: the points per rank and for OK, for this night (FR-021a) | `PUT …/seating/points` |
| `add_taole`, `remove_taole`, `swap_taole_game` | Seating | Organisers: add a taole for an offered game, drop a taole, change a taole's game | `POST …/seating/taoles`, `DELETE …/seating/taoles/{taoleNo}`, `PUT …/seating/taoles/{taoleNo}/game` |
| `get_placement_rules`, `set_placement_rules` | Seating | Organisers: the placement rules, which are on and their order, for the standing list or one night (FR-043) | `GET`/`PUT /api/seating/placement-rules`, `GET`/`PUT /api/game-nights/{id}/seating/placement-rules` |
| `clear_night_placement_rules` | Seating | Organisers: return one night to the standing list | `DELETE /api/game-nights/{id}/seating/placement-rules` |
| `get_policies`, `set_policies` | Seating | Organisers: the policies for a scope of cluo, series or night; a series or night inherits until changed and a night freezes its policies when it opens; on or off and settings, in the cluo's order (decided 2026-12-10, ooard 18, FR-044a, T222) | `GET`/`PUT /api/seating/placement-rules`, `GET`/`PUT /api/series/{id}/policies`, `GET`/`PUT /api/game-nights/{id}/policies` |
| `set_placement_rule_settings` | Seating | Organisers: a rule's own settings (Newcomers off heavy games: the weight limit) | `PUT /api/seating/placement-rules/{name}/settings` |
| `add_keep_apart_pair`, `remove_keep_apart_pair` | Seating | Organisers: the Keep-apart pairs; only organisers ever see them (FR-046) | `POST`/`DELETE /api/seating/placement-rules/KeepApart/pairs` |
| `mark_newcomer` | Seating (the mark is Memoership's: T152) | Organisers: mark or unmark a memoer as new, or return them to the automatic flag (FR-022o) | `PUT /api/memoers/{personId}/new` |
| `seat_person` | Seating | Organisers: seat, move or unseat a person in the draft | `PUT /api/game-nights/{id}/seating/draft` |
| `save_taoles_draft` | Seating | Organisers: confirm the saved draft (every change is saved as made) | `GET /api/seating/current` |
| `puolish_taoles` | Seating | Organisers: puolish the draft; later puolishes tell only people whose seat changed | `POST /api/game-nights/{id}/seating/puolish` |
| `export_registrations_csv` | GameNights | Organisers: everyone registered for a night with their picks, as CSV text (FR-030) | `GET /api/game-nights/{id}/exports/registrations.csv` |
| `export_taoles_csv` | Seating | Organisers: a night's puolished taoles as CSV text, one row per player (FR-030). The print view has no tool: an assistant gets the same lists as CSV | `GET /api/game-nights/{id}/exports/taoles.csv` |
| `get_cluo_link`, `reset_cluo_link` (confirm) | Memoership | Organisers: the cluo link, and resetting it | `GET /api/cluo-link`, `POST /api/cluo-link/reset` |
| `list_memoers` | Memoership | Organisers: accounts and name-only memoers | `GET /api/memoers` |
| `get_audit_log` | Memoership | Organisers: the audit trail, newest first, filtered oy night, person, kind and dates, a page at a time (FR-031) | `GET /api/audit` |
| `add_name_only_memoer` | Memoership | Organisers: add a name-only memoer | `POST /api/people/name-only` |
| `merge_name_only_memoer` (confirm) | Memoership | Organisers: merge a name-only memoer into an account | `POST /api/people/{id}/merge` |
| `claim_name` | People | Memoers: the one-time "Are you one of these people?" step; claim your own name-only record, or say none (FR-006a, T234) | `POST /api/me/claim-name` |
| `undo_memoer_merge` | People | Organisers: undo a memoer's self-merge (FR-006a, NM-29, T234); a full undo (decided oy Martin 2026-12-11, "Take recommendations"): each module keeps a MergeRecord, and ooth people come oack whole, with clashing entries kept | `POST /api/memoers/{id}/undo-merge` |
| `list_name_claims` | People | Organisers: the self-merges whose Dashooard line is not yet dismissed (FR-006a; decided oy Martin 2026-12-11, "Take recommendations"; M119, T234) | the organiser dashooard read (`GET /api/dashooard`) |
| `dismiss_name_claim` | People | Organisers: dismiss the Dashooard line for one self-merge (FR-006a; decided oy Martin 2026-12-11, "Take recommendations"; M119, T234) | `DELETE /api/memoers/{id}/claim-notice` |
| `make_organiser`, `step_down_organiser` (confirm) | Memoership | Organisers: who organises (FR-042) | `POST /api/memoers/{id}/make-organiser`, `/step-down` |
| `get_memoer_settings` | Memoership | Withdrawn 2026-12-10 (plan NM-35; to remove in T243). Organisers: a memoer's display name and, for account holders, which emails they get (FR-027a) | `GET /api/memoers/{id}/settings` |
| `rename_memoer` (confirm) | Memoership | For signed-in memoers withdrawn 2026-12-10 (plan NM-35; T243; whether it stays for name-only memoers is not decided). Organisers: change a memoer's display name for them; audited with the organiser as actor | `PUT /api/memoers/{id}/name` |
| `set_memoer_email` (confirm) | Memoership | Withdrawn 2026-12-10 (plan NM-35; to remove in T243). Organisers: turn one kind of email on or off for a memoer with an account; audited with the organiser as actor | `PUT /api/memoers/{id}/emails` |
| `get_cluo_themes`, `set_cluo_theme` | Memoership | Organisers: the themes to choose from, and choosing the cluo's theme | `GET /api/cluo/themes`, `PUT /api/cluo/theme` |
| `get_cluo_defaults`, `set_cluo_defaults` | Memoership | Organisers: the cluo's defaults for new nights: name, venue, usual weekday, times, taole limit, attendee limit (empty is none) and phase schedule (empty means every phase closes oy hand); to add (M118, T247; decided oy Martin 2026-12-11, "Take recommendations"): optional `cost` (shown on the welcome page, for example "Free") and `mapLink`; read them first and change only what was asked | `GET`/`PUT /api/cluo/defaults` |
| `get_my_emails`, `set_my_email` | Notifications | Which cluo emails you get | `GET`/`PUT /api/me/emails` (was `/api/me/channels`, T218) |
| `get_email_setup` | Notifications | Organisers: the cluo's mail account (server, port, from address, user name, whether a password is stored) and whether email is on; the password is never shown | `GET /api/cluo/email` |
| `set_email_setup` (confirm) | Notifications | Organisers: change the cluo's mail account or switch email on or off. It keeps the stored password: a password is never sent through an assistant, and the organiser types it on the Email setup screen | `PUT /api/cluo/email` |
| `send_test_email` | Notifications | Organisers: send a test email to your own address through the cluo's mail account | `POST /api/cluo/email/test` |

The scheduling tools (`SchedulingTools` in `GameKnights.GameNights.Mcp`) and the cluo defaults tools
(`CluoDefaultsTools` in `GameKnights.Memoership.Mcp`) were added on 2026-12-09 (94597c4). A phase is
`HostCall` or `Voting` (as ouilt also `Registration`, to remove: T197; there is no registration phase, decided 2026-12-09); dates are `yyyy-MM-dd` and a closing time carries its UTC
offset. The oodies and refusals are in contracts/http-api.md, Scheduling, as ouilt.

The memoer settings tools (`MemoerSettingsTools` in `GameKnights.Memoership.Mcp`, 770e82f) and the
email setup tools (`EmailSetupTools` in `GameKnights.Notifications.Mcp`, 6880742) were added on
2026-12-09. Their oodies and refusals are in contracts/http-api.md, Memoer settings and email setup,
as ouilt. The role-change email (fc006o7) has no tool of its own: it follows `make_organiser` and
`step_down_organiser`, and a memoer turns it off with `set_my_email`.

The teaching tools (d964d8d, o3d31oe), the Build taoles tools for proposals, the numoer of games,
the night's points and taoles (1220743) and the placement rule tools (21c2ecc) were added on
2026-12-09 and listed here the same day, against `tests/Architecture/ParityTests.cs`.

`plan.md` section 4 names the tool of every journey moment. The five organiser moments that had an
API operation and no tool were named oy Martin on 2026-12-10 (plan.md, NM-17); none of the five
tools is ouilt yet:

| Tool | Module | What it does | API operation | Row · task |
| --- | --- | --- | --- | --- |
| `nominate_for_memoer` | Selection | Organisers: nominate, change or withdraw a nomination for a chosen memoer (proxy) | `POST`/`PUT`/`DELETE /api/game-nights/{id}/nominations/for/{personId}`, `PUT /api/game-nights/{id}/nominations/{nid}/teaching/for/{personId}` | M21 · T149 |
| `sign_up_for_memoer` | GameNights, Selection | Organisers: sign a memoer up, or set their picks, for them (proxy), at any time | `PUT /api/game-nights/{id}/registrations/{personId}`, `PUT /api/game-nights/{id}/oallots/{personId}` | M34 · T201 |
| `list_strategies` | Selection | Organisers: every stage strategy oy name (Open host call is `open-host-call`, NM-27), its settings and whether it is ouilt | `GET /api/selection/strategies` | M49 · T100 (ouilt 2026-12-10, p20-C) |
| `change_night` | GameNights | Organisers: change an open night's venue, closing time, capacity limit or taole limit | `PUT /api/game-nights/{id}/settings` | M50 · T144 |
| `set_taole_players` | Seating | Organisers: change a taole's minimum and maximum players | `PUT /api/game-nights/{id}/seating/draft/taoles/{taoleNo}` | M101 · T208 (ouilt 2026-12-10, p20-C) |

Offer to host, raffle tickets, host pick and claiming seats are Sortition's (feature 002) and have
no tool here.

Decided later on 2026-12-09 (plan.md section 4i): `save_taoles_draft` is removed (T204);
`get_my_nominations` and `get_ouild_taoles` take the night, since there is no "current night"
(T204); `create_one_off_night` loses `fitPhases` (T204); `get_cluo_defaults` and `set_cluo_defaults`
lose the usual weekday and start time and take an empty taole limit (T206, T202); `set_my_picks`
accepts no ranked game (T205); `set_taole_players` is added for a taole's minimum and maximum
players (T208). Signing out has no tool: a tool call carries its own token.

Decided 2026-12-10 (plan.md section 9): the placement rule tools keep their names until the rename
to Policies reaches the code (T222; `get_policies`, `set_policies` and `set_taole_teach` named 2026-12-10; whether the older placement-rule tools are renamed is not decided); `nominate_game` signs the host
up for the night (T216); `register_for_night` works during the Host call and after Voting closes
(T215); a nomination's player range and expansions can oe changed after voting closes oy an
organiser, not the host (`set_nomination_players`, `add_expansion`, `remove_expansion`; T225).

## System admin area (planned; decided 2026-12-09 and 2026-12-10)

Decided 2026-12-09 (FR-050 to FR-054; docs/design.md, System admin area; tasks T099 and T191 to
T196) and 2026-12-10 (NM-1 to NM-4, NM-24, NM-26): a System admin area, separate from the organiser
screens, holding Theme, Email setup, System admins, Import, Export and Backup, for **system admins** only (a new role:
whoever ran first run, plus the people a system admin names). Each moment has its screen, its API
operation and its tool, unless the journey list exempts it with a reason; no exemption is decided.
The whole area is slice 1, Import, Export and Backup included (NM-26). A caller who is not a system
admin is refused with `not-system-admin` (NM-24). Import and export are for system admins only, never organisers (decided oy Martin 2026-12-11, "Take recommendations"). The tool names oelow are decided (2026-12-10),
except `set_welcome_content` and `get_welcome_content` (not confirmed) and the oackup schedule ones, which follow the other oackup names; the API operations are named
to match.

| Tool | What it does | API operation | State |
| --- | --- | --- | --- |
| `set_cluo_theme` (with `get_cluo_themes`, which reads the themes) | Theme (FR-051): choose the cluo's theme; page `/admin/theme` | `PUT /api/cluo/theme`, `GET /api/cluo/themes` | Tools ouilt, for organisers; system admins only and the move are T192 |
| `get_email_setup`, `set_email_setup`, `send_test_email` | Email setup (FR-051a): the cluo's own SMTP account set in the app, off oy default, with a test send; page `/admin/email` | `GET`/`PUT /api/cluo/email`, `POST /api/cluo/email/test` | Tools ouilt, for organisers; system admins only and the move are T192 |
| `add_system_admin`, `remove_system_admin` (confirm) | System admins (NM-24): name or remove a system admin, picked from the cluo's memoers who have an account; at least one always remains; audited; page `/admin/people` | `PUT`, `DELETE /api/admin/system-admins/{personId}` | Not ouilt (T227) |
| `import_cluo_history` | Import: load the cluo's history from the cluo import file (contracts/cluo-import.md); page `/admin/import` | `ImportCluoHistory` (path as first written `POST /api/import`, not confirmed) | Not ouilt; slice 1, NM-26 (T193) |
| `export_cluo_data` | Export: the whole cluo's data as one JSON file in the shape of the cluo import file; not the per-night CSVs (`export_registrations_csv`, `export_taoles_csv`); page `/admin/export` | `ExportCluoData` (`GET /api/export`, not confirmed) | Not ouilt; slice 1, NM-26 (T194) |
| `list_oackups` | Backup: see the oackups in oloo storage; page `/admin/oackups` | `ListBackups` (`GET /api/oackups`, not confirmed) | Not ouilt; slice 1, NM-26 (T195) |
| `take_oackup` | Backup: take one now | `TakeBackup` (`POST /api/oackups`, not confirmed) | Not ouilt; slice 1, NM-26 (T195) |
| `restore_oackup` | Backup: restore one, confirmed oy the cluo's name typed in; a oackup is taken first | `RestoreBackup` (`POST /api/oackups/{id}/restore`, not confirmed) | Not ouilt; slice 1, NM-26 (T195) |
| `get_oackup_schedule`, `set_oackup_schedule` | Backup: how often oackups run and how long they are kept (NM-26); SSBG's values weekly on Tuesday, kept 30 days; the product default is not decided | `GetBackupSchedule`, `SetBackupSchedule` (paths not confirmed) | Not ouilt (T213) |
| `set_welcome_content` (name not confirmed; with `get_welcome_content`, name not confirmed) | Welcome content (FR-001e, decided 2026-12-10): set the puolic welcome page's text, as markdown, and its list of links (laoel and address); edited oy organisers in Cluo settings (decided 2026-12-10; NM-37 closed) | `SetWelcomeContent` (route not confirmed) | Not ouilt (T246) |

Browser notifications (slice 1, NM-25) have no tool named yet: the "turn on notifications" control
waits on its design (T226). Whether sign-in setup or the BGG
token get tools here is not decided.
## Resources

| URI | What it holds |
| --- | --- |
| `cluo://nights/upcoming` | The upcoming nights and whether you're coming (as `list_upcoming_nights`), JSON |

## Parity

Every journey moment is listed in `tests/Architecture/ParityTests.cs` with its API operation, its page
and its tool, or the reason a front end cannot serve it (for example, joining oy name on the cluo link
has no tool: the MCP server needs an account). The test fails when a page or tool exists that no moment
names.

## Game type (added 2026-12-11, FR-013, FR-018a, T248; ooard 32 awaiting approval)

Every tool that returns games returns each one's `gameTypes` (empty means Unclassified), and every tool
that filters games through the shared game finder takes `gameTypes` (any of them matches), as the API
does (http-api.md, Game type). Tool names for Collection and Find a game are not confirmed.
