# game-nights: behaviour

What the system does today. Rules it shares with other systems are in [rules.md](../rules.md).

## The club link

- `/n/{link}` is the whole attendee system with no account. It lists every upcoming night, from all series and
  one-offs. With exactly one active night it opens that night directly; with two or more it shows the list. A night
  is active from its host call opening until it has happened.
- The person gives their name once, in the Join name sheet's one field: from 2 letters the club's names that start
  like it are suggested (`suggest_names`, `GET /api/n/{link}/people/suggest`: at most 5, each with its id, the name
  and "last came {date}"; 20 a minute per link and caller); picking one asks to confirm ("That's me"), and the last
  choice adds a new name (names stay unique). No list of every name is sent to the page. The sheet then reads
  "Welcome back, {name}. Opening {night}…" ("Welcome, …" for a new name), signs them up and closes on that night's
  Night page. After that they can sign up for, withdraw from, pick games for and host on any night, and see its
  tables once published.
- Nights shows each night as a card: the date, times and venue, then pills for the phase, "{n} coming" and, when
  full, "Full · {n} of {limit} places". Each open night has "I'm coming" and "Open this night": one tap signs up
  through the existing operation, and the card then says "You're coming ✓" with "Change" (which opens the Night
  page, where withdrawing is) and "Pick your games →"; a message offers Undo. A browser with no name gives it in the
  Join name sheet first. A night not open yet says when it opens, with no button; a full night has no "I'm coming".
- `list_upcoming_nights` and `GET /api/me/nights` take optional `search` (name, venue or date), `filter` (`all` or
  `coming`), `page` and `pageSize` (25 or 50); with any of them the answer carries `total`, `page` and `pageSize`,
  and a page past the end gives the last.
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

- The hero holds the date, "{time} · {venue} · {n} coming · {tables}", the current phase, and "I'm coming" with
  "Host games". "I'm coming" signs up (a browser with no name gives it in the Join name sheet first); once coming
  it reads "You're coming ✓" with "Can't come?", and "Pick your games →" opens My picks. "Can't come?" opens the one
  sheet of that name (`LeavePopup`) with "Withdraw from this night"; while anyone is on the Reserves List it says "Your place
  is kept for the reserves." Sheet view opens the same sheet from your own name, and there a reserve can leave the Reserves
  List (#113). Nobody with a game on the night can withdraw themself: the sheet tells them to withdraw their games first, or, once
  tables are out, to ask an organiser (the last part comes with #139).
- With #113, on a night with an attendee limit, a freed or added place goes at once to the first person on the
  Reserves List, while games are being offered or picked. A reserve who gets a place while games are being offered can
  offer a game too. Once picking has closed, nobody moves up by themself: the place is kept for the reserves and an
  organiser signs one up. If offering or picking is then reopened, the reserves get the kept places at once, in order.
- Who's coming comes first: on a phone the first of two tabs, "Who's coming (n)" and "Games offered (n)"; on
  desktop the left column, with Games offered on the right. It lists everyone registered, "Hosting" marked, with
  their picks in order or "No picks yet" (a host's own games until they pick; "Any Game (No Preference)" for someone on any game, #113); the viewer's row is first and highlighted with "Edit my picks". "Find a
  person or game" searches people and the games in anyone's picks. Lists show 25, then "Show all". Anyone with the
  link sees it before saying they are coming.
- Games offered: each game's card with its host and details, how many picked it 1st, 2nd and 3rd, and "who (n)",
  which lists them by place (a sheet on a phone, a pop-over on desktop). "Find a game or host" searches; on desktop
  the chips Complexity, Game type, Host, Mechanisms and "Most wanted" filter and sort, and on a phone Filters opens
  the filter sheet, which also has players, playing time, teaching and "hide what I've picked". The Night page has
  no ranking and no Pick, OK or Not for me: choosing and ranking happen on My picks.
- "Host games" opens Selection's Host games in place above Who's coming; once hosting the button reads
  "Hosting · n ✓", and Close folds it. Nominating signs the host up: GameNights handles Selection's `HostNominated`
  and registers the host unless they are already coming (a name-only host by the open link). A refused sign-up,
  such as on a cancelled night, is logged; the nomination stands (#120). On a full night, or while anyone is on the
  Reserves List, someone who isn't coming is told they can't offer a game, with "+ Join the reserves" under it (FR-008). Before offering opens it
  says "Offering isn't open yet, so no game can be added."
- The published tables, once the organiser publishes.
- A signed-in member not yet linked to a name-only record is asked once, on their first night, which name on the
  list is theirs (People's claim step).
- There is no breadcrumb. Each person changes only their own picks.
- **The four steps and your table** (approved for #137, which builds them):
  - The hero shows the night's step ("Step N of 4": Offering games, Picking games, Building tables, Tables out), one line
    for the person looking and at most one main button. "I'm coming" signs up; once coming it reads "You're coming ✓"
    with "Can't come?" beside it, which opens "Withdraw from this night".
  - While picking, someone coming with 3 picks, or on any game (#113), sees "You're done", their picks or "Any Game (No Preference)", and when tables are out. My picks shows
    a "You're done" status card the moment the 3rd pick is made.
  - Once tables are out, the hero says where you sit: your table, its game, the host and who's with you. With no seat
    it says an organiser is sorting it out and you'll get a message, until the spare seats open to you; once seated, "You have a seat now". If your
    table's game is swapped it names the new game and the old one; moved to another table, it says where you were.
  - The hero, with its main button, is the first thing under the header on every Night page.
- **Once picking has closed** (comes with #139): someone not coming still has "I'm coming", and is told an organiser finds
  them a seat. While anyone is on the Reserves List it is "+ Join the reserves" instead; on a full night the hero says
  an organiser can give them a place if one frees up.
- **Spare seats** (comes with #139): when a person can take one, the hero has "Choose a seat" if they have no table, or "See
  the spare seats" if they have one; both open Tables. While others go first, it says the seats open to everyone later. A
  host's hero never mentions them. The rules are in [seating behaviour](../seating/behaviour.md), "Spare seats".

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
- The Series page saves through the save bar.
- `list_series` and `GET /api/series` take optional `search` (name or venue), `filter` (`all`, `running` or
  `ended`), `page` and `pageSize` (25 or 50); with any of them the answer is one page with `items`, `total`, `page`
  and `pageSize`, and with none every series as before.

## New night

New night (`/organiser/nights/new`) makes a single night outside any series. It uses the club's times, venue, limit and phase schedule unless told otherwise.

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
  at a time. `list_past_nights` and `GET /api/past-nights` take optional `search`, `filter`, `year`, `page` and
  `pageSize` (25 or 50) and answer with `total`; a page past the end gives the last.
- Past night shows its tables, the games offered (those that ran and those with no table), who came, and the
  nights either side.
- Imported past nights appear as closed nights with their tables; nobody is told and no phase opens.

## Exports

The registrations CSV lists everyone registered for a night with their picks, and when and how each signed up.
