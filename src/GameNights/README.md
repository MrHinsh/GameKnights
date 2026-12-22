# GameNights

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Series edits must preserve untouched overrides. Ending previews cancellation of future empty nights and preserves signed-up nights. Night configuration/reminder channels are frozen; later parent changes do not silently mutate open-night policies. Guidance starts with attendance and uses stable night-ID route. Accountless browser preference changes require the current eligible attendee capability, never arbitrary person IDs.

[Approved decisions](../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

The club meets on set nights, and people need to say they are coming. GameNights keeps each night and who is coming; the club link anyone can use with just a name opens every night.

## What it owns

Game nights and series, registrations, the reserve list, guests and check-in. The club link is Membership's.

Built so far: game nights and their registrations; series (nights that repeat every 1 to 8 weeks on a weekday, or monthly on a weekday such as the 2nd Monday, with skipped dates and an optional reason for each), whose next night opens by itself; one-off nights; moving and cancelling a night; the registration window (close, reopen, extend; decided 2026-12-09 that there is no registration phase, so it is to be removed: task T197); and the phase schedule, which says when each phase opens and closes, counted back from the night. With no schedule, the default, nothing closes until an organiser closes it. There is no attendee limit unless the club, a series or a night sets one. A full night has a Reserves List (#113): `GameNightReserve` owned by `GameNight` (NightId, PersonId, JoinedAt, Channel: how they joined, kept for the registration they get, and Place: their place on the list, which is ordered by Place; `JoinReserves`, `LeaveReserves`, `PromoteReserves`; `Capacity` stays the attendee limit), and, while voting is open (`INightVotingState`, provided by Selection), the first reserve is signed up at once when a place frees up or the limit is raised or removed (`ReserveGotPlace`); after voting closes reserves stay on the list and a freed place is kept for them (FR-008), and when voting opens or reopens (`VotingOpened`, a GameNights event Selection raises when an organiser opens or reopens voting, closes the phase before it, or its scheduled time comes) the first reserves get the free places at once (`PromoteReservesWhenVotingOpens`); joining is `POST /api/nights/{id}/reserves` (204, no body) and `join_reserves`; a merge moves reserve entries and its undo puts them back. Anyone withdrawing themself while hosting, an organiser included, is refused with 409 `hosting` by the API's composed `WithdrawFromNightScreen`; an organiser can withdraw someone else. `GameNight.NoPlaceFor` says whether a person can take a place themself (`night-full` while the night is full or reserves wait); sign-up uses it, and Selection asks it through `INightPlaces` before it takes an offer to host, so hosts count towards the limit like everyone else. Guests and check-in are not built; nor are changing an open night's venue, times or limit, and telling people when a night is cancelled or moved. Decided 2026-12-09 and not built: a registration's answer of Going, Maybe or Can't make it, with counts against capacity (spec FR-048, task T182).

A host who nominates a game is signed up for the night here: `SignUpNominatedHost` handles Selection's `HostNominated`, skips a host already signed up, signs up a name-only host by the open link and anyone else as signed in, through this capability's own `ISignUpHost` (held to the limit like any sign-up unless an organiser offered the game, `HostNominated.ByOrganiser`), and records the event in this capability's inbox (#120). A refusal, such as a cancelled night, is logged as a warning with the night, the host and the refusal code; the nomination stands, except when the last place went since the offer was taken (`night-full`): then `HostNotSignedUp` tells Selection to take the game back. GameNights uses Selection's Contracts for that event only and reads nothing from Selection.

A night stores the table building strategy and selection mode an organiser chose for it or its series (`GameNight.TableBuilding`, `GameNight.SelectionMode`), and none otherwise; Seating fixes the night's strategy when it opens, and Selection its mode (#117). The club's phase schedule is this capability's own (`ClubPhaseSchedule`, `IGameNightQueries.GetClubPhaseScheduleAsync`, `ISetClubPhaseSchedule`), copied once from Membership by `CopyClubPhaseSchedule`. The night operations' answers still show the night's mode and strategy: the host fills them from Selection and Seating. `FillNightTableBuilding` moved to Seating (#117). `IGameNightQueries.GetOpenAsync` lists every open night whatever its date, for upgrade steps; no operation or tool uses it. `IGameNightQueries.GetOpenOrRestorableAsync` lists every open night and every cancelled night dated today or later, one-off or series, for Seating to fix before the club's defaults change (#117).

Projects: `GameKnights.GameNights` (Domain/, Application/, Data/ and Api/), `GameKnights.GameNights.Contracts` (requests, responses, events, queries and extension point interfaces), and `GameKnights.GameNights.Razor` (screens).

## Extension points

- [Links](Links/README.md): how signed links are made and read.

## Shared screens

Design boards (each screen is built to its board, with the later decisions in [the design canvas README](../../docs/design-canvas/README.md#later-decisions-that-override-the-boards); a screen with no board is not built until Martin approves one): [the Night page](../../docs/design-canvas/game-nights/core/NightPage.html) (Who's coming first, then Games offered; approved 2026-12-17), with hosting in place from [Host games](../../docs/design-canvas/selection/game-offering/host-picks/HostGames.html) and ranking on [My picks](../../docs/design-canvas/selection/participant-choice/ranked-choice/MyPicks.html); Night control [board 14](../../docs/design-canvas/game-nights/core/NightControl.dc.html) and [board 15](../../docs/design-canvas/game-nights/core/NightControlPhone.dc.html) (phone); series [board 12](../../docs/design-canvas/game-nights/core/Series.dc.html); New night [board 13](../../docs/design-canvas/game-nights/core/NewNight.dc.html). The Nights page (`/n/{link}`, anyone with the link) lists the upcoming nights, with search and the All and Coming filter.

- The club link (`/n/{link}`, one link for the club, the same until an organiser resets it): the full attendee system with no account. It lists every upcoming night (all series and one-offs); the person types or picks their name once, then registers for, withdraws from, votes on (the "Players choose" area) and nominates for any night, and sees its tables once published (`/n/{link}/nights/{nightId}`, or `?night=`).
- The attendee cookie: the link is the key. Opening the link sets a first-party cookie (`club_link`: HttpOnly, SameSite=Lax, protected with Data Protection, one year, renewed on each visit) holding the link and, once given, the name-only member id. A later visit to the home page goes straight back in; resetting the link ends that, because the cookie holds the link token itself. "Not you? Forget me on this device" clears it. A browser with neither the cookie nor a link, not signed in, sees only the message to get the link from an organiser.
- Night control (`/organiser/nights`, organisers): the upcoming nights, skipped series dates among them, and Night control for one of them: the host call, then voting, each open, closed or not open yet, with its counts. There is no registration phase: people sign up through the club link in the host call, while voting is open and late, after voting closes (decided 2026-12-10); a late sign-up comes with no picks and table building fits them in. Organisers can still add or remove anyone, audited. The organiser closes a phase now, opens one early, extends it to a time or until closed by hand, reopens it, and moves or cancels the night. Host call and voting can't change once tables are published. The phases themselves are Selection's; this screen is composed in the API (`NightControlScreen`).
- Series (`/organiser/series`, organisers): the list of series and the editor: name, how it repeats (every week, every other week, or monthly on a weekday: first to fourth or last), weekday, times, first and last night, venue, attendee limit and its own phase schedule or the club's; skip a date, with an optional reason shown on its chip ("Monday 21 December (Christmas week)"), or put it back; end the series. Creating a series opens its next night at once. A series' selection mode, table building strategy and table limit are not on this screen (they are set through the series operations and `edit_series`); saving here keeps them as they are (#51).
- New night (`/organiser/nights/new`, organisers): a single night outside any series, using the club's times, venue, limit and phase schedule unless told otherwise.
- The club's defaults for new nights are on Membership's Club settings screen (`/organiser/club`), which uses this capability's phase schedule editor (`PhaseScheduleEditor`); the phase schedule saved there is stored here (#117).
- "Closes soon" reminders (FR-056, T220, decided 2026-12-10): each phase with a scheduled close may carry up to 3 reminders, each its own number of minutes before the close, in the club's, a series' or a night's phase schedule (`remindMinutesBefore`; as text, a third part such as `Voting=/Sun 23:59/1440,180`). None is sent unless set; there is no fixed 3 hours any more. They are set through `PUT /api/club/defaults`, the series operations, `set_club_defaults`, `create_series` and `edit_series`; the phase schedule editor keeps them as they are and has no field for them until a design is approved. Reminders go by email (voting's); browser notifications are not built (NM-25).

## Journeys

Each moment is an API operation, a page and an MCP tool, listed in `tests/Architecture/ParityTests.cs`; the routes and bodies are in [contracts/http-api.md](../../docs/archive/001-first-slice/contracts/http-api.md) (Scheduling, as built).

| Moment | API operation | Page | MCP tool |
| --- | --- | --- | --- |
| See the series | `GET /api/series` | `/organiser/series` | `list_series` |
| Create or edit a series | `POST /api/series`, `PUT /api/series/{id}` | `/organiser/series` | `create_series`, `edit_series` |
| End a series | `POST /api/series/{id}/end` | `/organiser/series` | `end_series` |
| Skip or unskip a series date | `POST /api/series/{id}/skipped`, `DELETE /api/series/{id}/skipped/{date}` | `/organiser/series` | `skip_date`, `unskip_date` |
| Create a one-off night | `POST /api/game-nights` | `/organiser/nights/new` | `create_one_off_night` |
| See each phase of a night | `GET /api/night-control` | `/organiser/nights` | `get_night_control` |
| Close, open, reopen or extend a phase | `POST /api/game-nights/{id}/phases/{kind}/close`, `/open`, `/reopen`, `/extend` | `/organiser/nights` | `close_phase`, `open_phase`, `reopen_phase`, `extend_phase` |
| Move a night | `POST /api/game-nights/{id}/move` | `/organiser/nights` | `move_night` |
| Change an open night's venue, closing time, attendee limit or table limit (M50) | `PUT /api/game-nights/{id}/settings` | none yet (waits on an approved design) | `change_night` |
| Cancel a night | `POST /api/game-nights/{id}/cancel` | `/organiser/nights` | `cancel_night` |
| Join the reserves on a full night (#113) | `POST /api/nights/{nightId}/reserves` | `/n/{link}/nights/{nightId}` (Night page and Sheet view), `/n/{link}` | `join_reserves` |
| Export registrations with votes as CSV | `GET /api/game-nights/{id}/exports/registrations.csv` | `/organiser/nights` | `export_registrations_csv` |

The tables CSV (`export_tables_csv`) and the print view (`/organiser/nights/{id}/print`, no tool) are Seating's moments, and the audit trail (`/organiser/audit`, `get_audit_log`) is Membership's; Night control links to all three exports under "On paper".

The minute worker opens each active series' next night once the series has no open night from today on; running it twice opens nothing more.

## AI assistant tools (MCP)

`GameKnights.GameNights.Mcp` is this capability's MCP front end, served by the MCP server at `/mcp` to people with an account. Its tools call the API through `GameKnights.Api.Client`, like the screens; the full list is in [contracts/mcp-tools.md](../../docs/archive/001-first-slice/contracts/mcp-tools.md).

- `list_upcoming_nights`, `get_night`, `register_for_night`, `withdraw_from_night` (`NightTools`), and the read-only resource `club://nights/upcoming`. `list_upcoming_nights` (and `GET /api/me/nights`) takes the paging contract: optional `search` (name, venue or date), `filter` (`all` or `coming`), `page` and `pageSize` (25 or 50), with `total`, `page` and `pageSize` in the answer; a page past the end gives the last.
- `suggest_names`: club names starting like what is typed, to join by name (`GET /api/n/{link}/people/suggest?q=`; 2 letters or more, at most 5, each with the date they last came).
- `list_past_nights` (`GET /api/past-nights`), `get_past_night`: past nights, with the paging contract (`search`, `filter`, `year`, `page`, `pageSize`, `total`).
- `sign_up_for_member`: organisers sign a member up or take them off a night, and optionally set their picks, at any time and past any limit (`PUT /api/game-nights/{id}/registrations/{personId}`, `PUT …/ballots/{personId}`; proxy, audited). No screen yet: Build tables' Not seated yet list waits for an approved design (T201). (`SignUpForMemberTools`)
- Organisers: `get_organiser_dashboard` (`OrganiserNightTools`).
- Organisers, the night on paper (`ExportTools`): `export_registrations_csv`, everyone registered for a night with their picks, as CSV text (FR-030).
- Organisers, scheduling (`SchedulingTools`): `list_series`, `create_series`, `edit_series`, `end_series`, `skip_date`, `unskip_date`, `create_one_off_night`, `move_night`, `change_night`, `cancel_night`, `get_night_control`, `close_phase`, `open_phase`, `reopen_phase`, `extend_phase`. `end_series` and `cancel_night` need `confirm=true`. `list_series` (`GET /api/series`) takes the optional paging contract: `search`, `filter` (`all`, `running` or `ended`), `page` and `pageSize` (25 or 50); with any of them the answer is one page with `items`, `total`, `page` and `pageSize`, and with none every series. The Series page saves through the save bar.
