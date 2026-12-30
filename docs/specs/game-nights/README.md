# game-nights

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/GameNights/` ([README](../../../src/GameNights/README.md)). Behaviour: [behaviour.md](behaviour.md).

## What it owns

- Game nights and the series they come from.
- Each night's registrations and its waiting list.
- The club's phase schedule (`ClubPhaseSchedule`), from which it works out a new night's times.
- The read of past nights.
- The club link's pages. The link itself is Membership's.

Selection owns each night's phases, with their times and state. A night stores only the selection mode and the table
building strategy an organiser chose; Seating fixes the night's strategy when it opens. The night operations' answers
show the night's mode and strategy, which the host fills in from Selection and Seating.

A night has no guests, no check-in, and no Going, Maybe or Can't make it answer.

### Data and events

- **`WaitingListEntry`** is one person on a night's waiting list: `NightId`, `PersonId`, `AskedAt`, `Channel` (how
  they asked, kept for the registration they get) and `Sequence` (their place in the order the list keeps). The night
  owns it, through `WaitForPlace`, `LeaveWaitingList` and `GiveFreePlaces` on `GameNight`.
- **`Capacity`** is a night's attendee limit.
- **`GameNight.NoPlaceFor`** is the one rule for who can take a place themself
  ([the attendee limit](../rules.md#the-attendee-limit)). Signing up asks it, and Selection asks it through
  `INightPlaces` before it takes a nomination.
- **`WaitingListChanged`** says who went on the list or came off it (`Change`: `Joined` or `Left`) and, for someone
  who came off, why (`Reason`): `Stopped` (they left it themselves), `TakenOff` (an organiser took them off) or
  `GotPlace` (they have a place, by an organiser's sign-up included, and get the message). What is audited is in
  [rules.md](../rules.md#audit).
- **`HostRegistrationRefused`** is raised when the last place went before a nominating host was signed up, and Selection
  takes the nomination back. Its `Reason` is the refusal's code.

## Screens

| Page | Route | Who |
| --- | --- | --- |
| Nights | `/n/{link}` | Members |
| Night page | `/n/{link}/nights/{nightId}` | Members |
| My picks | `/n/{link}/nights/{nightId}/picks/{personId}` | Members |
| Past nights | `/past-nights` | Members with an account |
| Past night | `/past-nights/{date}` | Members with an account |
| Night control | `/organiser/nights` | Organisers |
| Series | `/organiser/series` | Organisers |
| New night | `/organiser/nights/new` | Organisers |

A Democracy night may open as [Sheet view](../selection/behaviour.md#sheet-view-and-the-night-page) at the Night
page's address. My picks holds Selection's [voting](../selection/behaviour.md#voting). Organise (`/organiser`) is in
the Web host and is composed from this and other systems.

## API and MCP tools

Operations are under `/api`; the checked list is `tests/Architecture/ParityTests.cs`. Lists take the
[paging contract](../lexicon.md#screens).

| Moment | API | MCP tool |
| --- | --- | --- |
| See upcoming nights; open one | The club link's and members' night reads; `GET /api/me/nights` ([paged](#lists)) | `list_upcoming_nights` (same parameters), `get_night`; resource `club://nights/upcoming` |
| Register, with an optional [`ballot`](behaviour.md#registering-with-a-ballot); withdraw (409 `hosting` for [a host withdrawing themself](../rules.md#withdrawing)) | `PUT /api/me/nights/{id}/registration`; through the club link `POST /api/n/{link}/nights/{nightId}/registrations`; the withdraw operations | `register_for_night`, `withdraw_from_night` |
| Wait for a place on a full night | `PUT /api/nights/{nightId}/wait` (optional `link`, the club link) | `wait_for_place` |
| Join by name through the club link | Join and register by name | None: name-only members have no account |
| Find my name to join: club names starting like what is typed | `GET /api/n/{link}/people/suggest?q=` ([limits](behaviour.md#giving-a-name)) | `suggest_names` |
| Past nights; Past night | `GET /api/past-nights` ([paged](#lists)); past-night read | `list_past_nights` (same parameters), `get_past_night` |
| The night at a glance (during voting: how many have picked) | `GET /api/night-control`, Organise read | `get_organiser_dashboard`, `get_night_control` |
| See, create, edit, end a series | `GET /api/series` ([paged](#lists)), `POST /api/series`, `PUT /api/series/{id}`, `POST /api/series/{id}/end` | `list_series`, `create_series`, `edit_series`, `end_series` |
| The nights ending a series would cancel (`nightsCancelled`) and keep (`nightsKept`), a `SeriesEndingDto`; organisers only | `GET /api/series/{id}/ending` | `end_series`, without `confirm` |
| Skip or unskip a date | `POST /api/series/{id}/skipped`, `DELETE /api/series/{id}/skipped/{date}` | `skip_date`, `unskip_date` |
| Create a one-off night | `POST /api/game-nights` | `create_one_off_night` |
| Close the current phase (Organise, which asks first); the answer is the closed phase only | `POST /api/game-nights/{id}/phases/{kind}/close` | `close_phase`, with `confirm` |
| What closing this phase now would leave, a `PhaseClosingView`; organisers only | `GET /api/game-nights/{id}/phases/{kind}/closing` (`GetPhaseClosingAsync`) | `close_phase`, without `confirm` |
| Change one night's times (Night control) | `PUT /api/game-nights/{id}/phase-schedule` | `set_night_phase_schedule` |
| Reopen a closed phase (Night control) | `POST /api/game-nights/{id}/phases/{kind}/reopen` | `reopen_phase` |
| Open a phase early (no screen) | `POST /api/game-nights/{id}/phases/{kind}/open` | `open_phase` |
| Move or cancel a night | `POST /api/game-nights/{id}/move`, `/cancel` | `move_night`, `cancel_night` |
| Change an open night's venue, end time or limits | `PUT /api/game-nights/{id}/settings` | `change_night` (no screen) |
| Sign a member up or off, set their ballot (`ballot`) | `PUT /api/game-nights/{id}/registrations/{personId}`, `PUT …/ballots/{personId}` | `sign_up_for_member` (no screen) |
| Export registrations as CSV | `GET /api/game-nights/{id}/exports/registrations.csv` | `export_registrations_csv` |

- **`end_series`, `cancel_night`, `close_phase` and `sign_up_for_member` need `confirm`.**
- **`end_series` and `close_phase` without `confirm`** change nothing and answer with what the question shows.
- **What closing a phase would leave:** for the host call, how many games are `offered` and how many `hosts`; for voting,
  how many have `picked`, and who has not (`notPicked`: the people coming with no picks who did not choose any game).
  It is read only when an organiser asks to close.

### Lists

| List | `search` matches | `filter` | With no `page` or `pageSize` |
| --- | --- | --- | --- |
| `GET /api/me/nights` | Name, venue or date | `all` or `coming` | Every night, or every one that matches a search or filter |
| `GET /api/past-nights` | Game, host or player | `all`, a year or `cancelled` | Every past night that matches |
| `GET /api/series` | Name or venue | `all`, `running` or `ended` | Every series; with a search or filter, the first 25 |

- **A page is 25 when `page` is given without `pageSize`.** Each page of series is `items`, `total`, `page` and
  `pageSize`.
- **`GET /api/past-nights` also takes `year`.**
- **`list_upcoming_nights` gives each night's current phase** as `phase`, `phaseState` and `phasePurpose` (`HostCall`
  or `Voting`).

### What the queries give

**One night**

- A night read through `IGameNightQueries` comes without its people or how many there are. `CountRegistrationsAsync`
  gives how many are coming to a night, which Home shows; a reader that has who is coming counts from that.
  `GetRegistrationsAsync` gives who, and `GetWaitingListAsync` who is waiting, each for one night or many.
- The answers to creating, moving, changing, cancelling and putting back a night, and their tools' answers, don't give
  how many are coming.
- `GetUpcomingNightAsync` gives one night if it is upcoming, and `IsRegisteredAsync` whether one person is coming.
- `GetWithdrawalsOnTheirWayAsync` gives, for one night or many, who has withdrawn while that event is still to be
  delivered. Selection reads it to leave their ballots out, and Seating to leave their seats empty.
- `LastNightRegisteredAsync` gives the last night each person came to, in one query, for the members list.
- Each nomination in a night's answer names its host by id (`hostId`), so the "Hosting · n ✓" button counts the
  viewer's own from the night while the host call is open. The page reads their details (`GetHostCallAsync`) only
  while Host games is open.
- Each CSV export reads only what it writes.

**Given only when asked**

| Answer | Parameter | Gives | Who asks |
| --- | --- | --- | --- |
| A night | `includeWaitingList` | Its waiting list | `get_night` |
| A night | `includeTables` | Its published tables | `get_night` |
| A night | `includePreviousSeat` | Where the caller sat before the latest publish ([`previousSeat`](../seating/README.md#what-the-queries-give)) | The Night page |
| A night | `includeShownMarks` | Which marks are used | My picks, `get_night` |
| A night | `includeNightPresentation` | How Democracy nights are presented to the caller | `get_night` |
| Organise, Night control | `includeTablesPublished` | Whether tables are published | `get_organiser_dashboard`, `get_night_control` |
| Past nights | `includeYears` | The years that have past nights | Past nights, once, in the call that fills its first page; `list_past_nights` |

**Opening the Night page**

- The page asks `GET /api/n/{link}/nights/{id}` to open the night with `openAs`: `whole-night` or `guided`, as this
  visit asked or this browser remembers, or `default`, the caller's own choice, else the club's.
- The API works out how it opens and says so (`opensAs`). Only a Democracy night opens as `whole-night`, which is
  Sheet view.
- Only an answer to `openAs` gives how many tables are published (`publishedTableCount`, empty until they are), which
  is all the Night page shows of them.
- An answer that opens as `whole-night` holds the night's heading alone: its name, date, times, venue, limit, phases,
  mode, whether it is cancelled, and how many tables it has and has published. The offered games, who is coming and
  how many, their picks and the waiting list are neither read nor given, and Sheet view reads its own.
- When the browser turns out to remember another presentation, the page asks once more.

**The current night and the next one**

- `GET /api/game-nights/current` (`GetCurrentNightAsync`, a `CurrentNightView`: `gameNightId`, `date`) gives a member
  with an account the current night. Every Build tables tool except `get_build_tables` uses it, and so does
  `/host-call`.
- `GET /api/me/nights/next` (`GetMyNextNightAsync`, a `MyNextNightView`: `gameNightId`, `date`) gives a member with an
  account the next night they are registered for, else the current night, from `GetNextNightOfAsync`.
  `where_am_i_sitting` uses it.
- Anyone else is refused both with `members-only`.
- With no night coming up, a read that is about the current night alone is refused with `night-not-found`: these two,
  Organise, Build tables and the host's nominations among them. A read with more to give, such as Night control, Home
  or the welcome text, answers with no current night.

**Lists of nights**

- Nights (`GET /api/n/{link}/nights`) gets the waiting lists, and neither hosts nor whether tables are published.
  `GET /api/me/nights` gets the hosts and whether tables are published, and no waiting lists. Both count how many are
  coming from who is coming.
- With a search, a filter or a page, the night's own details and, for `coming`, who is coming choose the nights. The
  rest is read only for the nights on the page.
- `GetOpenAsync` lists open nights whatever their date, for upgrade steps only. `GetOpenOrRestorableAsync` adds every
  cancelled night dated today or later, one-off or series, each with its id and its own selection mode and table
  building. Selection and Seating read it before [the club's defaults change](../architecture.md#data).
- `FindPastAsync` gives a page of past nights by year and cancelled only. `GetPastNightAsync` gives one by its date,
  with the dates either side, and `GetLastNightAsync` the last night held.

**Series and counts**

- `GetAllSeriesAsync` gives every series, ended ones included, running ones first and then by name, each a
  `GameNightSeriesSummaryDto`: its id, name, weekday, start and closing times, venue, skipped dates and whether it has
  ended. Night control, the audit trail, the club export and the club import use it, and each checks its own caller's
  role.
- `ListSeriesAsync`, for organisers, also gives the next night, which takes a read of the open nights.
  `GetSeriesNameAsync` gives one series' name.
- `CountSeriesAsync` gives how many series are running, and `CountNightsAsync` how many nights the club has held,
  together with the open nights to come that are in no running series: the counts the club export shows.

## Extension points

- Signed links (`src/GameNights/Links/`): Data Protection.

## Related

- Rules: [Taking part and Phases](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (Game nights, attendance and reserves).
