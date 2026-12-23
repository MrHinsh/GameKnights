# game-nights: behaviour

What the system does today. Rules it shares with other systems are in [rules.md](../rules.md).

## The club link

- `/n/{link}` is the whole attendee system with no account. It lists every upcoming night, from all series and
  one-offs. With exactly one active night it opens that night directly; with two or more it shows the list. A night
  is active from its host call opening until it has happened.
- The person types a new name ("Add me") or picks an existing one ("That's me") once. After that they can sign up
  for, withdraw from, pick games for and host on any night, and see its tables once published.
- Everyone on the night (who's coming, who picked what) shows by their "Your name", exactly as stored. A hint under the name box suggests a first name or nickname.
- **The attendee cookie.** Opening the link sets a first-party cookie (HttpOnly, SameSite=Lax, protected, one year,
  renewed on each visit) holding the link and, once given, the name-only member's id. A later visit to the home
  page goes straight back in. "Forget me on this device" clears it.
- Resetting the club link ends every remembered browser, because the cookie holds the link itself.
- A browser with neither the cookie nor a link, and not signed in, sees only Home and how to get the
  link.
- A signed-in member reaches the same pages from Nights in the header; the app resolves the club's current link
  for them.

## Night page

- The hero shows the night's step ("Step N of 4": Offering games, Picking games, Building tables, Tables out), one line
  for the person looking and at most one main button. "I'm coming" signs up; once coming it reads "You're coming ✓"
  with "Can't come?" beside it, which opens "Withdraw from this night". Sheet view opens the same sheet from your
  own name, there a reserve can leave the Reserves List, and nobody with a game on the night can withdraw themself (all
  with #113).
- With #113, on a night with an attendee limit, a freed or added place goes at once to the first person on the
  Reserves List, while games are being offered or picked. A reserve who gets a place while games are being offered can
  offer a game too. Once picking has closed, nobody moves up by themself: the place is kept for the reserves and an
  organiser signs one up. If offering or picking is then reopened, the reserves get the kept places at once, in order.
- While picking, someone coming with 3 picks, or on any game (#113), sees "You're done", their picks or "Any Game (No
  Preference)", and when tables are out. My picks shows
  a "You're done" status card the moment the 3rd pick is made.
- Once tables are out, the hero says where you sit: your table, its game, the host and who's with you. With no seat
  it says an organiser is sorting it out and you'll get a message; once seated, "You have a seat now". If your
  table's game is swapped it names the new game and the old one; moved to another table, it says where you were.
- "Who's coming and their picks": everyone registered, the viewer first and hosts marked, searchable by person or
  game.
- "Games offered": each game's card, with search, filters and sorting.
- "Host games": opens Selection's nominating area in place. Nominating signs the host up: GameNights handles
  Selection's `HostNominated` and registers the host unless they are already coming (a name-only host by the open
  link). A refused sign-up, such as on a cancelled night, is logged; the nomination stands (#120).
- The published tables, once the organiser publishes.
- A signed-in member not yet linked to a name-only record is asked once, on their first night, which name on the
  list is theirs (People's claim step).
- Layout (Night page, approved 2026-12-17; steps and your table #137, 2026-12-21): the hero, with its one button, is
  the first thing under the header on every Night page. On a phone a Who's
  coming / Games offered switch opens on Who's coming; on desktop Who's coming is the left column and Games offered
  the right. Who's coming lists everyone, hosts marked, with their picks in order or "No picks yet" (a host's own games until they pick; "Any Game (No Preference)" for someone on any game, #113); search finds a
  person or a game in anyone's picks. Once you're coming your row is first with "Edit my picks", and "Pick your
  games →" appears under the hero. Game cards show how many picked each game 1st, 2nd and 3rd; "who (n)" lists them
  by place. Lists show 25, then "Show all". There is
  no ranking on the Night page: choosing and ranking happen on My picks, which links back with "← Back to {night}".
  Each person changes only their own picks.

## Series

- A series repeats every 1 to 8 weeks on a weekday, or monthly on a weekday (first to fourth, or last).
- It has a name, times, a first and optional last night, a venue, an optional attendee limit, and its own phase
  schedule or the club's.
- It may also have its own selection mode, table building strategy and table limit, from those the club offers;
  empty means the club's. They are set through the API or the `edit_series` tool. The Series screen does not show
  them, and saving a series there keeps them as they are.
- Creating a series opens its next night at once. After that the minute worker opens the next night once the
  series has no open night from today on.
- A date can be skipped, with an optional reason shown beside it, and put back.
- Ending a series needs confirmation.

## One-off nights

A single night outside any series. It uses the club's times, venue, limit and phase schedule unless told otherwise.

## A night's table building strategy

- A night's table building strategy is fixed when it opens: its own, its series', or the club's default as it is then.
  A later change to the club's default reaches only nights opened after it. Seating fixes and keeps it (#117); a night
  stores only a strategy an organiser chose.
- Nights opened before Seating fixed them are given one once, at start-up, by Seating's upgrade step
  `FillNightTableBuilding`: the night's stored strategy, else the club's default; only open nights, whatever their
  date; closed or cancelled nights are never changed, and running it again changes nothing. Seating builds a night
  whose strategy it does not offer By hand.

## Night control

- `/organiser/nights` lists the upcoming nights, skipped series dates among them.
- For one night it shows the host call, then voting, each open, closed or not open yet, with its counts.
- The organiser changes this night's times (each phase's open and close, and tables out by), reopens a closed
  phase, and moves or cancels the night. Closing the current phase now is on Organise, not here.
- Phases cannot change once tables are published.

## Organise

- During a phase, Organise offers to close it now. It asks first; for voting the "Close picking now?" sheet shows
  how many have picked and who hasn't, from the organiser dashboard (`get_organiser_dashboard`). Closing a phase
  early opens the next at once.
- "On paper" links to the registrations CSV, the tables CSV and the print view.
- "Night policies" opens the policies for that night.
- `/organiser/nights?night=<id>` opens Night control on that night; Organise's Night control button uses it.

## Phase schedule

- Says when each phase opens and closes, and the tables out by time, counted back from the night. The club's is
  required, set once in Club settings, and starts as: host call opens 13 days before at 09:00; voting opens and the
  host call closes 5 days before at 20:00; voting closes the day before at 20:00; tables out by 17:00 on the day.
  A series may have its own; an organiser can change one night's times in Night control.
- Every phase opens and closes on it; the worker records each change in the audit trail as "The schedule",
  "Automatic".
- Tables out by is shown to members on the Night page and Home. If tables are not published by then, organisers
  get a reminder.
- A close can carry up to three "closes soon" reminders. They are set through the API and MCP tools; the
  phase schedule editor has no field for them.

## Registrations

- No attendee limit unless the club, a series or a night sets one. With a limit, a sign-up past it is refused; an
  organiser can still add anyone.
- A person who withdraws and signs up again gets their registration back.
- Organisers can add or remove anyone at any time; the change is audited.

## Past nights

- `/past-nights` lists past nights newest first, searched by game, host or player and by year, older nights a page
  at a time.
- Past night shows its tables, the games offered (those that ran and those with no table), who came, and the
  nights either side.
- Imported past nights appear as closed nights with their tables; nobody is told and no phase opens.

## Exports

The registrations CSV lists everyone registered for a night with their picks, and when and how each signed up.
