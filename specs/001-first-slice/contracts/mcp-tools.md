# MCP Tools: First Slice

The MCP server is the AI front end (docs/design.md, MCP for account holders). It is served at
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
| `who_am_i` | People | Your person id, name and role | `GET /api/me` |
| `list_upcoming_nights` | GameNights | Upcoming nights, whether you're coming, which stage is open | `GET /api/me/nights` |
| `get_night` | GameNights | One night in full: games offered, who's coming and their picks, tables | `GET /api/me/nights/{id}` |
| `register_for_night` | GameNights | Register yourself for a night | `PUT /api/me/nights/{id}/registration` |
| `withdraw_from_night` | GameNights | Withdraw yourself from a night | `DELETE /api/me/nights/{id}/registration` |
| `get_organiser_dashboard` | GameNights | Organisers: the current night at a glance and the WhatsApp reminder | `GET /api/dashboard` |
| `list_series` | GameNights | Organisers: the club's series (nights that repeat): how each repeats, its skipped dates, phase schedule and next night | `GET /api/series` |
| `create_series`, `edit_series` | GameNights | Organisers: set up or change nights that repeat every 1 to 8 weeks on a weekday; empty venue, attendee limit or phase schedule use the club's; a new series' next night opens at once, and nights already open keep their settings | `POST /api/series`, `PUT /api/series/{id}` |
| `end_series` (confirm) | GameNights | Organisers: end a series, so no more of its nights open | `POST /api/series/{id}/end` |
| `skip_date`, `unskip_date` | GameNights | Organisers: no night on a date of a series (a night already open then is cancelled and the next date opens), or put the date back | `POST /api/series/{id}/skipped`, `DELETE /api/series/{id}/skipped/{date}` |
| `create_one_off_night` | GameNights | Organisers: a single night outside any series; empty times, venue and attendee limit use the club's | `POST /api/game-nights` |
| `move_night` | GameNights | Organisers: move a night to another date; sign-ups and votes stay | `POST /api/game-nights/{id}/move` |
| `cancel_night` (confirm) | GameNights | Organisers: cancel a night; it leaves the club link | `POST /api/game-nights/{id}/cancel` |
| `get_night_control` | GameNights | Organisers: the upcoming nights (skipped dates too) and, for one night (default: the next), each phase: open, closed or not open yet, when, and its counts | `GET /api/night-control` |
| `close_phase` | GameNights | Organisers: close the host call, voting or registration of a night now; closing the host call opens voting | `POST /api/game-nights/{id}/phases/{kind}/close` |
| `open_phase` | GameNights | Organisers: open a phase that has not opened yet, now | `POST …/phases/{kind}/open` |
| `reopen_phase` | GameNights | Organisers: reopen a closed phase until a time, or until closed by hand; not after tables are published | `POST …/phases/{kind}/reopen` |
| `extend_phase` | GameNights | Organisers: give an open phase a new closing time, or keep it open until closed by hand | `POST …/phases/{kind}/extend` |
| `list_offered_games` | Selection | The games offered on a night, with BGG details and ranked counts | `GET /api/me/nights/{id}` |
| `get_my_picks` | Selection | Your ranked and OK games for a night | `GET /api/me/nights/{id}/ballot` |
| `set_my_picks` | Selection | Replace your picks while voting is open | `PUT /api/me/nights/{id}/ballot` |
| `search_games` | Selection | Find a game by name or BGG link (cache, then BGG) | `GET /api/games/search` |
| `get_my_nominations` | Selection | The current night's host call and your nominations | `GET /api/host-call` |
| `nominate_game` | Selection | Offer to host a game (host call open, within the limit) | `POST /api/game-nights/{id}/nominations` |
| `withdraw_nomination` | Selection | Take back one of your nominations | `DELETE /api/game-nights/{id}/nominations/{nid}` |
| `mark_preferred_nomination` | Selection | Mark the game you'd most like to run | `POST …/nominations/{nid}/preferred` |
| `set_nomination_players` | Selection | Set the players a nomination runs for | `PUT …/nominations/{nid}/players` |
| `add_expansion`, `remove_expansion` | Selection | Expansions you'll bring | `POST`/`DELETE …/nominations/{nid}/expansions` |
| `where_am_i_sitting` | Seating | Your table once published (default: your next night) | `GET /api/me/nights/{id}/table` |
| `get_build_tables` | Seating | Organisers: the current night's Build tables: points and voters by game, strategies, draft tables, not seated yet | `GET /api/seating/current` |
| `choose_table_building_strategy` | Seating | Organisers: run By hand, Borda or STV, optionally with the number of games | `POST /api/game-nights/{id}/seating/build` |
| `set_games_that_run` | Seating | Organisers: the offers that run, one table each | `PUT /api/game-nights/{id}/seating/games-that-run` |
| `seat_person` | Seating | Organisers: seat, move or unseat a person in the draft | `PUT /api/game-nights/{id}/seating/draft` |
| `save_tables_draft` | Seating | Organisers: confirm the saved draft (every change is saved as made) | `GET /api/seating/current` |
| `publish_tables` | Seating | Organisers: publish the draft; later publishes tell only people whose seat changed | `POST /api/game-nights/{id}/seating/publish` |
| `export_registrations_csv` | GameNights | Organisers: everyone registered for a night with their picks, as CSV text (FR-030) | `GET /api/game-nights/{id}/exports/registrations.csv` |
| `export_tables_csv` | Seating | Organisers: a night's published tables as CSV text, one row per player (FR-030). The print view has no tool: an assistant gets the same lists as CSV | `GET /api/game-nights/{id}/exports/tables.csv` |
| `get_club_link`, `reset_club_link` (confirm) | Membership | Organisers: the club link, and resetting it | `GET /api/club-link`, `POST /api/club-link/reset` |
| `list_members` | Membership | Organisers: accounts and name-only members | `GET /api/members` |
| `get_audit_log` | Membership | Organisers: the audit trail, newest first, filtered by night, person, kind and dates, a page at a time (FR-031) | `GET /api/audit` |
| `add_name_only_member` | Membership | Organisers: add a name-only member | `POST /api/people/name-only` |
| `merge_name_only_member` (confirm) | Membership | Organisers: merge a name-only member into an account | `POST /api/people/{id}/merge` |
| `make_organiser`, `step_down_organiser` (confirm) | Membership | Organisers: who organises (FR-042) | `POST /api/members/{id}/make-organiser`, `/step-down` |
| `set_club_theme` | Membership | Organisers: the club's theme | `PUT /api/club/theme` |
| `get_club_defaults`, `set_club_defaults` | Membership | Organisers: the club's defaults for new nights: name, venue, usual weekday, times, table limit, attendee limit (empty is none) and phase schedule (empty means every phase closes by hand); read them first and change only what was asked | `GET`/`PUT /api/club/defaults` |
| `get_my_emails`, `set_my_email` | Notifications | Which club emails you get | `GET`/`PUT /api/me/channels` |

The scheduling tools (`SchedulingTools` in `GameKnights.GameNights.Mcp`) and the club defaults tools
(`ClubDefaultsTools` in `GameKnights.Membership.Mcp`) were added on 2026-12-09 (94597c4). A phase is
`HostCall`, `Voting` or `Registration`; dates are `yyyy-MM-dd` and a closing time carries its UTC
offset. The bodies and refusals are in contracts/http-api.md, Scheduling, as built.


## Resources

| URI | What it holds |
| --- | --- |
| `club://nights/upcoming` | The upcoming nights and whether you're coming (as `list_upcoming_nights`), JSON |

## Parity

Every journey moment is listed in `tests/Architecture/ParityTests.cs` with its API operation, its page
and its tool, or the reason a front end cannot serve it (for example, joining by name on the club link
has no tool: the MCP server needs an account). The test fails when a page or tool exists that no moment
names.
