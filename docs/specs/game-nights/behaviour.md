# game-nights: behaviour

What the system does. Rules it shares with other systems are in [rules.md](../rules.md).

## The club link

`/n/{link}` is the whole system for members with no account.

- **It opens Nights, or the one active night.** With exactly one active night it opens that night directly; with two
  or more it shows the list.
- **Once they have given a name,** a person can sign up for, withdraw from, pick games for and host on any night, and
  see its tables once published.
- **The attendee cookie.** Opening the link sets a first-party cookie (HttpOnly, SameSite=Lax, protected, one year,
  renewed on each visit) holding the link and, once given, the name-only member's id. A later visit to Home goes
  straight back in. Signing out or "Forget me on this device" clears it.
- **Signing in on that browser makes the person a member,** because the browser remembers the link.
- **After a merge into an account,** the pages in that browser show the account's place on the night as theirs.
  Changing anything needs the account's sign-in.
- **Resetting the club link ends every remembered browser,** because the cookie holds the link itself.
- **A browser with neither the cookie nor a link, and not signed in,** sees only Home and how to get the link.
- **A signed-in member** reaches the same pages from Nights in the header; the app resolves the club's current link
  for them.
- **Names show as "Your name",** exactly as stored, for everyone on the night: who's coming and who picked what.

### Giving a name

The Join name sheet is the one place a name is given. It opens first whenever a browser with no name says "I'm coming"
or joins the reserves.

- **One field.** From 2 letters it suggests the club's names that start like what is typed (`suggest_names`,
  `GET /api/n/{link}/people/suggest`): at most 5, each with its id, the name and "last came {date}", and 20 calls a
  minute for each link and caller. The page is never sent a list of every name.
- **Picking a name** asks to confirm ("That's me"). The last choice adds a new name, which must be
  [unique in the club](../rules.md#taking-part). A hint under the box suggests a first name or nickname.
- **It then reads** "Welcome back, {name}. Opening {night}…" ("Welcome, …" for a new name) and signs them up, or puts
  them on the waiting list when that is what they tapped.
- **It closes on that night's Night page.** Opened from Nights, Sheet view or Tables it closes there, and they
  stay where they were.

## Nights

Nights lists every upcoming night, from all series and one-offs, each as a card.

- **The card** shows the date, times and venue, then pills for the phase, "{n} coming" and, when full, "Full · {n} of
  {limit} places". When two phases are open at once it names the later one, as the Night page does.
- **An open night** has "I'm coming" and "Open this night". One tap on "I'm coming" signs the person up, and a message
  with "Close" says so.
- **Once coming,** the card says "You're coming ✓" with "Can't come?", which opens the Night page with its withdraw
  sheet. While voting is open it also has "Pick your games →" ("Edit my picks" once they have three).
- **A full night** has no "I'm coming".
- **A night not open yet** says when it opens, with no button.

## Night page

### The hero

The hero is at the top of every Night page, under the header, the line for the view and, for a browser with no name,
the line for signing in. The page has no breadcrumb.

- **What it holds:** the date, "{time} · {venue} · {n} coming · {tables}", the night's step ("Step N of 4": Offering
  games, Picking games, Building tables, Tables out), one line for the person looking and at most one main button.
- **"I'm coming"** signs up. Once coming it reads "You're coming ✓" with "Can't come?" beside it.
- **"Pick your games →"** opens My picks, only while voting is open.
- **While voting is open,** someone coming with 3 picks, or on any game, sees "You're done", their picks or
  [any game](../selection/behaviour.md#any-game), and when tables are out.
- **The estimate.** Until tables are out it says "Estimate: 13 tables of about 3", only with enough people coming for
  tables of two or more, and not on a full night. It promises nobody a seat.
- **Once tables are out** it says where you sit: your table, its game, the host and who's with you.
  - With no seat it says an organiser is sorting it out and you'll get a message, until the spare seats open to you.
    Once seated it says "You have a seat now".
  - If your table's game is swapped it names the new game and the old one. If you are moved to another table it says
    where you were (`previousSeat`).
  - These messages stay until the night ends, and Home says the same to someone with no table.

### Withdrawing

"Can't come?" opens the one sheet of that name, with "Withdraw from this night". Sheet view opens the same sheet from
your own name.

- **What it says:**
  - While anyone is on the Reserves List: "Your place is kept for the reserves."
  - Once tables are out: "Your seat is freed for someone else. You can come back, but not always to the same seat."
  - Once tables are out, with people on the Reserves List: "Your seat is freed, and your place is kept for the
    reserves."
- **A reserve** leaves the Reserves List in it too, from "Leave the Reserves List" here or their own name on Sheet view.
- **[A host can't withdraw themself](../rules.md#withdrawing),** and the sheet tells them what to do instead.

### Who's coming

Who's coming comes first: on a phone the first of two tabs, "Who's coming (n)" and "Games offered (n)"; on a desktop
the left column, with Games offered on the right. Every member sees it before saying they are coming.

- **Everyone registered,** "Hosting" marked, with their picks in order or "No picks yet". A host shows their own games
  until they pick, and someone on any game shows
  [their any-game choice](../selection/behaviour.md#any-game) in place of picks.
- **The viewer's row** is first and highlighted, with "Edit my picks" while voting is open, as the hero has. Once
  offering closes, a host's own row has "Your games", which opens Host games in place, to read.
- **"Find a person or game"** searches people and the games in anyone's picks.
- **Lists show 25 on a phone and 50 on a desktop,** with "Showing 25 of 42" and "Show more".
- **The padlock.** A padlock follows the name of everyone with an account, and says "has an account" to a screen
  reader. It means only they can change what is theirs, signed in.

### Games offered

- **Each game's card** shows its host and details, how many picked it 1st, 2nd and 3rd, and "who (n)", which lists
  them by place (a sheet on a phone, a pop-over on a desktop).
- **Search and filters.** "Find a game or host" searches. On a desktop the chips Game type, Players, Playing time,
  Complexity, Host, Mechanisms and "Most wanted" filter and sort; on a phone Filters opens the filter sheet with the
  same.
- **The list keeps the order it had when the page was opened,** while points and who picked each game still update as
  people pick. A game offered while the page is open goes at the end. The list sorts again when the sort, search or
  filters change, or the page is opened again.
- **Choosing and ranking happen on My picks.**

### Offering a game

- **"Offer a game"** opens [Host games](../selection/behaviour.md#hosting) in place above Who's coming. Once hosting,
  the button reads "Hosting · n ✓", and Close folds it.
- **Before offering opens** it says "Offering isn't open yet, so no game can be added."
- **On a full night, or while anyone is on the Reserves List,** someone who isn't coming is told they can't offer a
  game, with "+ Join the reserves" under it.
- **Nominating signs the host up.** GameNights handles Selection's `HostNominated` and registers the host unless they
  are already coming (a name-only host by the club link). A refused sign-up, such as on a cancelled night, is logged
  and the nomination stands, except when the night has no place for the host: then
  [the nomination is taken back](../rules.md#the-attendee-limit).

### On a full night

On a full night, or while anyone is on the Reserves List, someone not coming reads "Join the reserves and you get the
next place that frees up." while the host call or voting is open.

### Once picking has closed

- **Someone not coming still has "I'm coming",** and is told an organiser finds them a seat.
- **While anyone is on the Reserves List** it is "+ Join the reserves" instead. On a full night the hero says an
  organiser can give them a place if one frees up.

### Tables

- **The published tables** show once the organiser publishes.
- **[Spare seats](../seating/behaviour.md#spare-seats).** When a person can take one, the hero has "Choose a seat" if
  they have no table, or "See the spare seats" if they have one; both open Tables. While others go first, it says the
  seats open to everyone later. A host's hero never mentions them.

### Claiming a name

A signed-in member not yet linked to a name-only record is asked once, on their first night, which name on the list is
theirs ([People](../people/README.md), Claim my name).

## Series

- **It repeats** every 1 to 8 weeks on a weekday, or monthly on a weekday (first to fourth, or last). The Series page
  offers every week, every other week and monthly; any other number of weeks is set through the API or the assistant.
- **It has** a name, times, a first and optional last night, a venue, and an optional attendee limit. Every series
  follows the club's phase schedule; the column that held a series' own stays, unused.
- **It may have its own selection mode, table building strategy and table limit,** from those the club offers; empty
  means the club's. They are set through the API or `edit_series`. The Series page does not show them, and saving a
  series there keeps them as they are.
- **[Its next night opens by itself](../rules.md#phases).** A new series whose next host call is already due opens
  that night at once. Until then it reads "Not open yet: offering opens …".
- **A date can be skipped,** with an optional reason shown beside it, and put back.
- **Ending a series asks first.** Its open nights after today are cancelled when nobody has signed up or is on the
  waiting list. A night with anyone on either is kept, and an organiser can cancel it. The question lists which nights
  are cancelled and which are kept, with how many are coming.
- **An ended series** keeps its pattern, marked "(ended)", and its venue.
- **The Series page saves through the save bar.**

## New night

New night (`/organiser/nights/new`) makes a single night outside any series.

- **It uses the club's times, venue and limit** unless told otherwise, and always the club's phase schedule. Its phase
  times are changed in Night control.
- **Its Participant limit starts as the club's.** Emptied, the night has no limit. In the API and
  `create_one_off_night` that is 0, and leaving `capacity` out takes the club's.
- **While the club's settings can't be read,** it says why and Create night can't be pressed.

## Night control

`/organiser/nights` lists the upcoming nights, skipped series dates among them, as a compact list.
`/organiser/nights?night=<id>` opens it on that night; Organise's "Change the times" link uses it.

- **For one night** it shows the four steps, offering games, picking games, building tables and tables out, each with
  its state and when it opens, closes or is due. The first two have their counts, which follow sign-ups, picks and phase
  changes while the page is open.
- **The organiser can** change this night's times, reopen a closed phase, and move or cancel the night. Phases and times
  cannot change once tables are published. Night control asks Seating whether they are before any such change, and
  refuses it (`tables-published`), because Selection locks its phases only when `TablesPublished` reaches it.
- **The times** are when offering opens, when picking opens and closes, and tables out by. Only times still to come can
  change. [Their order](../rules.md#phases) is checked, and one that breaks it is refused, with the reason under it.
- **Moving or cancelling asks first,** saying how many are coming and that those with an account are told, as they
  chose on Notifications. Afterwards there is a message for the WhatsApp group, with a Copy button.
- **"On paper"** links to the registrations CSV, the tables CSV and the print view.
- **"Night policies"** opens the policies for that night.

## Organise

- **The current night's card** shows its step, how many are coming and have picked, the games offered, one main button
  for the next step, and the WhatsApp reminder to copy. When two nights are open at once, the later one is run from
  Night control.
- **During a phase** Organise offers to close it. It asks first; for voting the "Close picking now?" sheet shows how
  many have picked and who hasn't, read when the question opens. Once the phase is closed, Organise reads its own view
  again.
- **The reminder to copy** (`DashboardScreen`) links to the Night page of its night, and the host call's opens it with hosting open.
- **Names claimed** come below the card, until dismissed, and say the merge has happened.
- **Spare seats** are opened, followed and closed here ([Seating](../seating/behaviour.md#spare-seats)).

## Phase schedule

What the schedule is, its starting times and its reminders are in [rules.md](../rules.md#phases).

- **It fits every selection mode,** because its times are for the host call and voting by purpose, and every mode has one
  phase for each.
- **The club's** (`ClubPhaseScheduleDto`) has `hostCallOpens`, `votingOpens` and `votingCloses`, each a `DaysBeforeDto`
  (`days` before the night and a `time`); `tablesOutBy`, a time on the day; and `hostCallReminders` and
  `votingReminders`, in minutes before the close.
- **A night's** (`NightPhaseScheduleDto`) has `hostCallOpensAt`, `votingOpensAt`, `votingClosesAt` and `tablesOutBy`, as
  dates and times, and the same reminders. GameNights works out a new night's from the club's, and `GameNightOpened`
  carries it to Selection as `phaseSchedule`. An event stored by an older version, with its list of phase times, is
  still read.
- **When a night moves,** its times to come move with it.
- **"Closes soon" reminders.** Club settings, Schedule sets each of voting's as a number of minutes, hours or days before.
- **A phase left open** because its closing time had already passed is shown as open until an organiser closes it or
  gives it a time, on Nights, the Night page, Home, Organise and Night control.
- **Tables out by** is shown to members on the Night page and Home.

## Registrations

Who may sign up, who waits and who gets a free place are in [rules.md](../rules.md#taking-part): the attendee limit,
the waiting list and withdrawing.

### Registering with a ballot

- **A person can register with their ballot in one step** (`ballot`, a `BallotInput`): both are saved, or neither and the
  reason is given. The Night page, `register_for_night` and `sign_up_for_member` do the same.
- **Through the club link,** only the person themself can send choices when registering.

### The Reserves List

- **"+ Join the reserves"** on Sheet view, the Night page and Nights puts a member on a full night's waiting list
  (`wait_for_place`).
- **While anyone is on the list** it stays on show, and "+ Join the reserves" replaces "I'm coming", and Sheet view's
  "+ Attending this week", even with a place free. A sign-up (`register`, or joining by name) is
  [refused](../rules.md#the-attendee-limit) for everyone but an organiser.
- **Someone who gets a free place** is signed up in the same change and gets the "You have a place" message, as they
  chose on Notifications. If they get it while the host call is open they can nominate a game too.
- **A merge of two people who are both coming** frees a place, which goes to the list like any other. Someone a merge
  leaves coming is taken off the list.
- **While neither the host call nor voting is open,** every page says an organiser can give someone on the list a
  place. The organiser signs them up through the API or `sign_up_for_member`.
- **On a cancelled night** nobody moves up.
- **A night that never had a limit has no waiting list.** One whose limit is removed while neither the host call nor
  voting is open keeps the list it has, until one of them opens or the list empties.

### Withdrawing and coming back

- **Someone who withdraws and signs up again** gets their registration back. What happens to their choices is in
  [Selection](../selection/behaviour.md#withdrawing).
- **Once tables are out,** withdrawing [frees their published seat](../seating/behaviour.md#withdrawing) at once.

### Changes that arrive together

Requests that arrive together take turns, each seeing what the one before it saved:

- the last place goes to one person
- nobody is on the waiting list twice
- every freed place is given
- a game nominated while its host withdraws leaves either the host coming or no game nominated.


### Undoing a merge

- **The name-only member gets their sign-ups and waits back,** one that lost a clash included. The account keeps what it
  has done since and what came with another name still merged. One who joined the waiting list since keeps their place on
  it.
- **It takes no place from anyone given one since,** so the night may stand over its limit, as when a limit is lowered.
- **A place it leaves free** while the host call or voting is open goes to the first on the waiting list.

## Past nights

- **`/past-nights`** lists past nights newest first, searched by game, host or player and by year, older nights a page
  at a time.
- **Past night** shows its tables, the games offered (those that ran and those with no table), who came, and the
  nights either side.
- **Imported past nights** appear as closed nights with their tables; nobody is told and no phase opens.

## Exports

The registrations CSV lists everyone registered for a night, with when and how each signed up, and their picks.

- **Each pick is in the column of the place it holds:** a 3rd choice alone is under 3rd.
- **Any game** has its own column, which says "Yes", or "Any Game (Light)", "Any Game (Medium)" or "Any Game (Heavy)"
  where they said how heavy.
