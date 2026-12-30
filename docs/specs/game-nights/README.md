# game-nights

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/GameNights/` ([README](../../../src/GameNights/README.md)). Behaviour: [behaviour.md](behaviour.md).

## What it owns

Game nights and the series they come from, each night's registrations, the phase schedule (when each phase opens
and closes, counted back from the night), and the read of past nights. It also holds the club link's
pages, though the link itself is Membership's and the phases are Selection's. It owns the club's phase schedule
(`ClubPhaseSchedule`). A night stores only the table building strategy and selection mode an organiser chose;
Seating fixes the night's strategy when it opens and reads it, and every open night, through `IGameNightQueries`
(`GetOpenAsync` lists open nights whatever their date, for upgrade steps; no operation or tool uses it;
`GetOpenOrRestorableAsync` adds every cancelled night dated today or later, one-off or series, for Selection and Seating to fix
before the club's defaults change, each with its id and its own
selection mode and table building). The night
operations' answers show the night's mode and strategy: the host fills them from Selection and Seating.

A full night has a waiting list (the screens call it the Reserves List): `WaitingListEntry` (NightId, PersonId, AskedAt, Channel: how they asked, kept for the registration they get, and
Sequence: their place in the order the list keeps), owned by the night, with
`WaitForPlace`, `LeaveWaitingList` and `GiveFreePlaces` on `GameNight`; `Capacity` stays the attendee limit, with no new
column. `WaitingListChanged` says who went on the list or came off it (`Change`: `Joined`, `Left`) and, for someone who came off it, why (`Reason`: `Stopped`, `TakenOff`, `GotPlace`; none on joining); it audits all but `GotPlace`, whose audit is the registration. `GameNight.NoPlaceFor` is the one rule for who can
take a place themself; signing up asks it, and Selection asks it through `INightPlaces` before it takes a nomination
(`night-full`; or, when the night has room that is kept for the waiting list, `already-waiting` for someone on it and `people-waiting` for anyone else). `HostRegistrationRefused` is raised when the last place went before a nominating host was signed up, with the refusal's code as its `Reason`.

Not here: guests, check-in and the Going, Maybe, Can't make it answer.

## Screens

| Page | Route | Who |
| --- | --- | --- |
| Nights (the club link) | `/n/{link}` | Club members, and anyone not signed in who has the link |
| Night page | `/n/{link}/nights/{nightId}` (a Democracy night may open as Sheet view, see [selection](../selection/behaviour.md)) | Club members, and anyone not signed in who has the link |
| My picks (hosts Selection's vote area) | `/n/{link}/nights/{nightId}/picks/{personId}` | Club members, and anyone not signed in who has the link |
| Past nights | `/past-nights` | Club members |
| Past night | `/past-nights/{date}` | Club members |
| Night control | `/organiser/nights` | Organisers |
| Series | `/organiser/series` | Organisers |
| New night | `/organiser/nights/new` | Organisers |

Organise (`/organiser`) is in the Web host and is composed from this and other systems.

## API and MCP tools

Operations are under `/api`; the checked list is `tests/Architecture/ParityTests.cs`.

| Moment | API | MCP tool |
| --- | --- | --- |
| See upcoming nights; open one | the club link's and members' night reads; `GET /api/me/nights` takes the paging contract (`search`, `filter` all or coming, `page`, `pageSize`, `total`) | `list_upcoming_nights` (same parameters), `get_night`; resource `club://nights/upcoming` |
| Register, withdraw (anyone withdrawing themself while hosting, an organiser included: 409 `hosting`; never for an organiser withdrawing someone else) | registration operations | `register_for_night`, `withdraw_from_night` |
| Wait for a place on a full night | `PUT /api/nights/{nightId}/wait` | `wait_for_place` |
| Join by name through the club link | join and register by name | none (name-only members have no account) |
| Find my name to join: club names starting like what is typed | `GET /api/n/{link}/people/suggest?q=` (2 letters or more, at most 5, each with the date they last came, 20 calls a minute per link and caller) | `suggest_names` |
| Past nights; Past night | `GET /api/past-nights` with the paging contract (`search`, `filter`, `year`, `page`, `pageSize`, `total`); past-night read | `list_past_nights` (same parameters), `get_past_night` |
| The night at a glance (during voting: how many have picked) | `GET /api/night-control`, Organise read | `get_organiser_dashboard`, `get_night_control` |
| See, create, edit, end a series | `GET /api/series` (optional paging contract: `search`, `filter` all, running or ended, `page`, `pageSize`; then `items` and `total`), `POST /api/series`, `PUT /api/series/{id}`, `POST /api/series/{id}/end` | `list_series`, `create_series`, `edit_series`, `end_series` |
| Skip or unskip a date | `POST /api/series/{id}/skipped`, `DELETE /api/series/{id}/skipped/{date}` | `skip_date`, `unskip_date` |
| Create a one-off night | `POST /api/game-nights` | `create_one_off_night` |
| Close the current phase now (Organise, which asks first; opens the next at once). Without `confirm` it changes nothing and answers with what the question shows: for offering, how many games and hosts; for picking, how many have picked and who hasn't | `POST /api/game-nights/{id}/phases/{kind}/close` | `close_phase` |
| Change one night's times: each phase's open and close, and tables out by (Night control) | `PUT /api/game-nights/{id}/phase-schedule` | `set_night_phase_schedule` |
| Reopen a closed phase (Night control) | `POST /api/game-nights/{id}/phases/{kind}/reopen` | `reopen_phase` |
| Open a phase now (no screen) | `POST /api/game-nights/{id}/phases/{kind}/open` | `open_phase` |
| Move or cancel a night | `POST /api/game-nights/{id}/move`, `/cancel` | `move_night`, `cancel_night` |
| Change an open night's venue, end time or limits | `PUT /api/game-nights/{id}/settings` | `change_night` (no screen) |
| Sign a member up or off, set their picks (`picks`: ranked games only) | `PUT /api/game-nights/{id}/registrations/{personId}`, `PUT …/ballots/{personId}` | `sign_up_for_member` (no screen) |
| Export registrations as CSV | `GET /api/game-nights/{id}/exports/registrations.csv` | `export_registrations_csv` |

`end_series`, `cancel_night`, `close_phase` and `sign_up_for_member` need `confirm`.

### What the queries give

- A night read through `IGameNightQueries` comes without its people or how many there are. `CountRegistrationsAsync` gives
  how many are coming to a night, which Home shows; a reader that has who is coming counts from that.
  `GetRegistrationsAsync` gives who, and `GetWaitingListAsync` who is waiting, each for one night or many.
  The answers to creating, moving, changing, cancelling and putting back a night, and their tools' answers, don't give how
  many are coming.
- A member reads the current night's id and date with `GET /api/game-nights/current` (`GetCurrentNightAsync`, a
  `CurrentNightView`: `gameNightId`, `date`), and anyone else is refused with `members-only`; every Build tables tool except `get_build_tables`, and `/host-call`, use it.
- `GET /api/me/nights/next` (`GetMyNextNightAsync`, a `MyNextNightView`: `gameNightId`, `date`) gives a member the next
  night they are registered for, else the current night, from `GetNextNightOfAsync`. Anyone else is refused with
  `members-only`. `where_am_i_sitting` uses it.
- With no night coming up, a read that is about the current night alone is refused with `night-not-found`: these two,
  Organise, Build tables and the host's nominations among them. A read with more to give, such as Night control, Home or
  the welcome text, answers with no current night.
- `GetWithdrawalsOnTheirWayAsync` gives, for one night or many, who has withdrawn when Selection has not yet heard; only
  Selection reads it, to leave their ballots out.
- A night's answer gives its waiting list and its published tables only when asked (`includeWaitingList`,
  `includeTables`); `get_night` always asks. The Night page opens the night with `openAs`, and only then
  does the answer give how many tables are published (`publishedTableCount`, empty until they are), which is all the
  Night page shows of them. Each CSV export reads only what it writes.
- A night's answer gives which marks are used and how Democracy nights are presented to the caller only when asked:
  `includeShownMarks`, which My picks and `get_night` ask for, and `includeNightPresentation`, which `get_night` asks for.
- Nights (`GET /api/n/{link}/nights`) gets the waiting lists, and neither hosts nor whether tables are published.
  `GET /api/me/nights`, which `list_upcoming_nights` uses, gets the hosts and whether tables are published, and no waiting
  lists. Both count how many are coming from who is coming. With a search, a filter or a page, the night's own details and,
  for `coming`, who is coming choose the nights, and the rest is read only for the nights on the page.
- Organise and Night control give whether tables are published only when asked (`includeTablesPublished`), as `get_organiser_dashboard` and `get_night_control` do.
- The Night page asks `GET /api/n/{link}/nights/{id}` to open the night (`openAs`: `whole-night` or `guided`, as this visit
  asked or this browser remembers, or `default`, the caller's own choice, else the club's). The API works out how it opens
  and says so (`opensAs`); only a Democracy night opens as `whole-night`, which is Sheet view. The answer then holds the
  night's heading alone: its name, date, times, venue, limit, phases, mode, whether it is cancelled, and how many tables it
  has and has published. The offered games, who is coming and how many, their picks and the waiting list are neither
  read nor given, and Sheet view reads its own. When the browser turns out to remember another presentation, the page asks once more.
- Each nomination in a night's answer names its host by id (`hostId`), so the "Hosting · n ✓" button counts the viewer's own
  from the night while nominations are open. The page reads their details (`GetHostCallAsync`) only while Host games is open.
- `IGameNightQueries.GetAllSeriesAsync` gives every series, ended ones included, running ones first and then by name, each as a `GameNightSeriesSummaryDto`: its id, name, weekday, start and closing times, venue, skipped dates and whether it has ended. It leaves out the next night, which takes a read of the open nights. Night control, the audit trail, the club export and the club import use it, and each checks its own caller's role. `ListSeriesAsync`, for organisers, gives the next night too.
- `GetSeriesNameAsync` gives one series' name, `GetUpcomingNightAsync` one night if it is upcoming, `IsRegisteredAsync`
  whether one person is coming, `GetPastNightAsync` one past night by its date, with the dates either side,
  `GetLastNightAsync` the last night held, `CountSeriesAsync` how many series are running, and `CountNightsAsync`
  how many nights the club has held, together with the open nights to come that are in no running series: the counts the club export shows.
- `FindPastAsync` gives a page of past nights by year and cancelled only. The years that have past nights are given only
  when asked (`includeYears`): Past nights asks once, in the call that fills its first page, and `list_past_nights` always
  asks.

## Extension points

- Signed links (`src/GameNights/Links/`): Data Protection.

## Related

- Rules: [Taking part and Phases](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (Game nights, attendance and reserves).
