# game-nights: behaviour

What the system does today; anything marked "With #137, not built yet" or "With #139, not built yet" is approved and still to come. Rules it shares
with other systems are in [rules.md](../rules.md).

## The club link

- `/n/{link}` is the whole system for members with no account. It lists every upcoming night, from all series and
  one-offs. With exactly one active night it opens that night directly; with two or more it shows the list. A night
  is active from its host call opening until it has happened; a cancelled night is not. When two phases are open at once, Nights
  names the later one, as the Night page does.
- The person gives their name once, in the Join name sheet's one field: from 2 letters the club's names that start
  like it are suggested (`suggest_names`, `GET /api/n/{link}/people/suggest`: at most 5, each with its id, the name
  and "last came {date}"; 20 a minute per link and caller); picking one asks to confirm ("That's me"), and the last
  choice adds a new name (names stay unique). No list of every name is sent to the page. The sheet then reads
  "Welcome back, {name}. Opening {night}…" ("Welcome, …" for a new name), signs them up (or puts them on
  the waiting list, when that is what they tapped) and closes on that night's Night page; opened from Nights or Sheet view it closes there, and they stay where they were. After that they can sign up for, withdraw from, pick games for and host on any night, and see its
  tables once published.
- Nights shows each night as a card: the date, times and venue, then pills for the phase, "{n} coming" and, when
  full, "Full · {n} of {limit} places". Each open night has "I'm coming" and "Open this night": one tap signs up
  through the existing operation, and the card then says "You're coming ✓" with "Can't come?" (which opens the Night
  page with its withdraw sheet, as you can withdraw from your own name on Sheet view) and "Pick your games →" (with #137, not built yet: "Edit my picks" once they have three); a message says so, with "Close". A browser with no name gives it in the
  Join name sheet first. A night not open yet says when it opens, with no button; a full night has no "I'm coming".
- `list_upcoming_nights` and `GET /api/me/nights` take optional `search` (name, venue or date), `filter` (`all` or
  `coming`), `page` and `pageSize` (25 or 50); with any of them the answer carries `total`, `page` and `pageSize`,
  and a page past the end gives the last. `list_upcoming_nights` gives each night's current phase as `phase`, `phaseState`
  and `phasePurpose` (HostCall or Voting).
- Everyone on the night (who's coming, who picked what) shows by their "Your name", exactly as stored. A hint under the name box suggests a first name or nickname.
- **The attendee cookie.** Opening the link sets a first-party cookie (HttpOnly, SameSite=Lax, protected, one year,
  renewed on each visit) holding the link and, once given, the name-only member's id. A later visit to the home
  page goes straight back in. "Forget me on this device" clears it. When that member was merged into an account, the pages show
  the account's place on the night as theirs; changing anything needs the account's sign-in.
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
  is kept for the reserves." Once tables are out it says "Your seat is freed for someone else. You can come back, but
  not always to the same seat." or, with people on the Reserves List, "Your seat is freed, and your place is kept for the reserves." Sheet view opens the same sheet from your own name. A reserve leaves the Reserves List in it too,
  from "Leave the Reserves List" here or their own name there (#113). On a full night, or while anyone is on the Reserves List, someone
  not coming reads "Join the reserves and you get the next place that frees up." while the host call or voting is open. Nobody with a game on the night can withdraw themself: the sheet tells them to withdraw their games first or ask an
  organiser, or, once offering closes, only to ask an organiser (the last part: With #137, not built yet).
- Who's coming comes first: on a phone the first of two tabs, "Who's coming (n)" and "Games offered (n)"; on
  desktop the left column, with Games offered on the right. It lists everyone registered, "Hosting" marked, with
  their picks in order or "No picks yet" (a host's own games until they pick; "Any Game (No Preference)" for someone on any game, or "Any Game (Light)" and so on where they said how heavy); the viewer's row is first and highlighted, with "Edit my picks" (only while picking is open, and in the hero too; and once offering closes, a host's own row has "Your games", which opens Host games in place, to read). "Find a
  person or game" searches people and the games in anyone's picks. Lists show 25 on a phone and 50 on a desktop, with "Showing 25 of 42" and "Show more". Anyone with the
  link sees it before saying they are coming.
- Games offered: each game's card with its host and details, how many picked it 1st, 2nd and 3rd, and "who (n)",
  which lists them by place (a sheet on a phone, a pop-over on desktop). "Find a game or host" searches; on desktop
  the chips Game type, Players, Playing time, Complexity, Host, Mechanisms and "Most wanted" filter and sort, and on a phone Filters opens
  the filter sheet with the same, and teaching (built today; #137 removes it). The Night page has
  no ranking and no Pick, OK or Not for me: choosing and ranking happen on My picks.
- "Host games" (its words are in [Hosting](../selection/behaviour.md#hosting)) opens Selection's Host games in place above Who's coming; once hosting the button reads
  "Hosting · n ✓", and Close folds it. Nominating signs the host up: GameNights handles Selection's `HostNominated`
  and registers the host unless they are already coming (a name-only host by the open link). A refused sign-up,
  such as on a cancelled night, is logged; the nomination stands (#120). On a full night, or while anyone is on the
  Reserves List, someone who isn't coming is told they can't offer a game, with "+ Join the reserves" under it (#113, FR-008). Before offering opens it
  says "Offering isn't open yet, so no game can be added."
- The published tables, once the organiser publishes.
- A signed-in member not yet linked to a name-only record is asked once, on their first night, which name on the
  list is theirs (People's claim step).
- **The padlock.** A padlock follows the name of everyone with an account, and says "has an account" to a screen
  reader. It means only they can change what is theirs, signed in.
- **The estimate.** Until tables are out the hero says "13 tables of about 3", only with enough people coming for tables of two or more, and
  not on a full night. It promises nobody a seat. With #137, not built yet: it starts "Estimate:".
- There is no breadcrumb. Each person changes only their own picks.
- **The four steps and your table.**
  - The hero shows the night's step ("Step N of 4": Offering games, Picking games, Building tables, Tables out), one line
    for the person looking and at most one main button. "I'm coming" signs up; once coming it reads "You're coming ✓"
    with "Can't come?" beside it, which opens "Withdraw from this night".
  - While picking, someone coming with 3 picks, or on any game, sees "You're done", their picks or "Any Game (No Preference)" (or "Any Game (Light)" and so on where they said how heavy), and when tables are out. My picks shows
    a "You're done" status card the moment the 3rd pick is made.
  - Once tables are out, the hero says where you sit: your table, its game, the host and who's with you. With no seat
    it says an organiser is sorting it out and you'll get a message, until the spare seats open to you; once seated, "You have a seat now". If your
    table's game is swapped it names the new game and the old one; moved to another table, it says where you were. These messages stay until the night ends, and Home says the same to someone with no table.
  - The hero, with its main button, is at the top of every Night page: under the header, the line for the view and, for a browser with no name, the line for signing in.
- **My picks once picking has closed.** A page left open says picking has closed, its buttons go off and a tap
  saves nothing and says so. It says how many picks are in; someone not coming has "I'm coming" there, or "+ Join the reserves" on a full night or while anyone is on the Reserves List.
- **Once picking has closed.** Someone not coming still has "I'm coming", and is told an organiser finds
  them a seat. While anyone is on the Reserves List it is "+ Join the reserves" instead; on a full night the hero says
  an organiser can give them a place if one frees up.
- **Spare seats.** With #139, not built yet: when a person can take one, the hero has "Choose a seat" if they have no table, or "See
  the spare seats" if they have one; both open Tables. While others go first, it says the seats open to everyone later. A
  host's hero never mentions them. The rules are in [seating behaviour](../seating/behaviour.md), "Spare seats".

## Series

- A series repeats every 1 to 8 weeks on a weekday, or monthly on a weekday (first to fourth, or last). The Series screen offers
  every week, every other week and monthly; any other number of weeks is set through the API or the assistant.
- It has a name, times, a first and optional last night, a venue, and an optional attendee limit. Its nights run on the club's phase schedule.
- It may also have its own selection mode, table building strategy and table limit, from those the club offers;
  empty means the club's. They are set through the API or the `edit_series` tool. The Series screen does not show
  them, and saving a series there keeps them as they are.
- The minute worker opens a series' next night when its host call is due, even while an earlier night is open. A new series whose next
  host call is already due opens that night at once.
- A date can be skipped, with an optional reason shown beside it, and put back.
- Ending a series needs confirmation. Its open nights after today are cancelled when nobody has signed up or is on the waiting
  list; a night with anyone on either is kept, and an organiser can cancel it.
- An ended series keeps its pattern, marked "(ended)", and its venue. With #137, not built yet: before ending, the question lists which nights
  are cancelled, as nobody has signed up or is waiting, and which are kept, with how many are coming.
- The Series page saves through the save bar.
- `list_series` and `GET /api/series` take optional `search` (name or venue), `filter` (`all`, `running` or
  `ended`), `page` and `pageSize` (25 or 50); with any of them the answer is one page with `items`, `total`, `page`
  and `pageSize`, and with none every series as before.

## New night

New night (`/organiser/nights/new`) makes a single night outside any series. It uses the club's times, venue and limit unless told otherwise, and always the club's phase schedule; its times are changed in Night control.
Its Participant limit starts as the club's; emptied, the night has no limit (0 in the API and `create_one_off_night`, where leaving `capacity` out takes the club's). While the club's settings can't be read, it says why and Create night can't be pressed.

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
- For one night it shows the host call, then voting, each open, closed or not open yet, with its counts, which follow
  sign-ups, picks and phase changes while the page is open.
- The organiser changes this night's times (each phase's open and close, and tables out by), reopens a closed
  phase, and moves or cancels the night. Closing the current phase now is on Organise, not here. The nights are the shared compact list.
- After moving or cancelling there is a message for the WhatsApp group. With #137, not built yet: that message has a Copy button, and moving or
  cancelling asks first, saying how many are coming and that those with an account are told, as they chose on Notifications.
- Phases cannot change once tables are published.
- "On paper" links to the registrations CSV, the tables CSV and the print view.
- "Night policies" opens the policies for that night.

## Organise

- Organise shows the soonest night's card: its step, how many are coming and have picked, the games offered, one main button for the next
  step, and the WhatsApp reminder to copy.
- During a phase, Organise offers to close it now. It asks first; for voting the "Close picking now?" sheet shows
  how many have picked and who hasn't, read when the question opens; an assistant gets it from `close_phase`. Closing a phase
  early opens the next at once. Names claimed come below the card, until dismissed, and say the merge has happened.
- `/organiser/nights?night=<id>` opens Night control on that night; Organise's "Change the times" link uses it.

## Phase schedule

- Says when each phase opens and closes, and the tables out by time, counted back from the night. It is required, set once in Club settings
  for every series and night, and starts as: host call opens 13 days before at 09:00; voting opens and the host call closes 5 days
  before at 20:00; voting closes the day before at 20:00; tables out by 17:00 on the day.
- GameNights keeps no list of phases: a schedule may name only the phases the selection mode declares. Club settings shows a row for each
  phase of the club's selection mode, from the club defaults answer (`modePhases`).
- Every phase opens and closes on its time. The worker records each change in the audit trail as "The schedule", "Automatic".
- An organiser can change one night's times still to come in Night control: when offering and picking open, when picking closes, and tables
  out by. Times must be in order (offering opens, picking opens, picking closes, tables out by, the night), and one that isn't is refused,
  with the reason under it.
- A closing time that has already passed when a night is made or moved is not applied. The phase stays open until an organiser closes it or
  gives it a time, and Nights, Night page, Home, Organise and Night control say so.
- Two nights can be open at once. Organise's card is for the soonest night; a
  later one is run from Night control.
- Tables out by is shown to members on the Night page and Home. If tables are not published by then, organisers
  get a reminder.
- A close can carry up to three "closes soon" reminders. Club settings, Schedule sets up to three before voting closes, each a number of minutes, hours or
  days before, at different times and after voting opens. A change is for nights set up after it. The rules are in [rules.md](../rules.md).

## Registrations

- No attendee limit unless the club, a series or a night sets one. With a limit, a sign-up past it is refused; an
  organiser can still add anyone.
- On a full night (a limit set and reached) a member joins the waiting list, which the screens call the Reserves List, instead ("+ Join the reserves" on Sheet
  view, the Night page and Nights; `wait_for_place`). The list keeps the order people joined.
- **Who gets a free place (#113, FR-008).** While games are being offered or picked (the host call or voting is open), a freed or
  added place goes at once to the first on the waiting list: after a withdrawal, a raised or removed limit, or a merge of two people who are
  both coming. They are signed up in the same change and get the "You have a place" message by email and in the browser, as they
  chose on Notifications. Someone on the waiting list who gets a place while games are being offered can nominate a game too. At any other time, and so
  once picking has closed, nobody moves up by themself, and every page says an organiser can give someone on the waiting list a place: the people waiting stay on the list in order, the place is kept for them and an
  organiser signs one up. Whenever the host call or voting opens or reopens (by an organiser, by more time after it closed, by the
  phase before it closing, or on its schedule), the people waiting get the kept places at once, in order. So they do when a skipped date
  is put back while one of them is open. On a cancelled night nobody moves up.
- While anyone is on the waiting list, the list stays on show, "+ Join the reserves" replaces "I'm coming" and "+ Attending this week" even
  with a place free, and a sign-up (`register`, or joining by name) by anyone, someone on the waiting list included, is refused with
  `night-full` while the night is full; when it has room, someone on the waiting list is refused `already-waiting` and anyone else `people-waiting`: the people waiting move up in order, so only an organiser signs anyone up then. Once the list is empty, anyone may take a free place. Lowering
  the limit keeps everyone already in. A night that never had a limit has no waiting list; one whose limit is removed
  while neither the host call nor voting is open keeps the list it has, until one of them opens or the list empties. Someone a
  merge leaves coming is taken off the list.
- Joining the waiting list, leaving it and being taken off it are each in the audit trail (`WaitingListChanged`), with who
  did it and how; someone on the waiting list who gets a place is there once, as registered. Coming off the list has a reason: `Stopped` (they
  left it themselves), `TakenOff` (an organiser took them off) or `GotPlace` (a place is theirs, an organiser's sign-up included, and they get the message); joining has none.
- Withdrawing, by any route, removes the person's choices for that night: picks, OK and "Not for me" marks, teach answers (built today; #137 removes them) and
  any game. Someone who comes back while voting is open chooses again; after it closes they come back with no choices. Once
  tables are out, their published seat is freed. How: [Selection, Voting](../selection/behaviour.md#voting).
- Requests that arrive together take turns, each seeing what the one before it saved: the last place goes to one person, nobody is
  on the waiting list twice, every freed place is given, and a game nominated while its host withdraws leaves either the host
  coming or no game nominated.
- Undoing a merge puts the two people's sign-ups and waits back as they were, keeps the place of one who joined the waiting list
  since, and takes no place from anyone given one since,
  so the night may stand over its limit, as when a limit is lowered. A place it leaves free while the host call or
  voting is open goes to the first on the waiting list.
- Someone on the waiting list who withdraws leaves it. A person withdrawing themself while they have a game nominated on the night
  is refused (409 `hosting`), an organiser included; an organiser can always withdraw someone else.
- Hosts count towards the limit: while the night is full, or anyone is on the waiting list, a person who isn't coming
  can't nominate a game (`night-full`, `already-waiting` or `people-waiting` as for a sign-up, nothing saved). An organiser can still sign a host up. In the rare case that the
  last place goes between a nomination and its sign-up, GameNights raises `HostRegistrationRefused` and Selection takes the nomination back.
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

The registrations CSV lists everyone registered for a night with when and how each signed up, and their picks, each in the
column of the place it holds (a 3rd choice alone is under 3rd), or "Yes" under Any game. Where they said how heavy, that
column says "Any Game (Light)", "Any Game (Medium)" or "Any Game (Heavy)" instead of "Yes".
