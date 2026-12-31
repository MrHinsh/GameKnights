# selection: behaviour

What the system does. The phase, hosting and voting rules are in [rules.md](../rules.md); this page says how a
Democracy night runs.

## A Democracy night

It runs [the four steps every night runs](../rules.md#phases):

1. **The host call starts** on its scheduled open, or at once when the night opens after that time.
2. **Members nominate the games they will bring.** Selection raises `HostNominated` with the nomination, and
   GameNights signs the host up. Someone who isn't coming and [has no place](../rules.md#the-attendee-limit) is
   refused before anything is saved, by every route: Sheet view, the Night page, the API and `nominate_game`.
3. **Voting opens on its schedule, which closes the host call,** or at once when an organiser closes the host call
   earlier from Organise. Participants rank the games they want and may mark others OK or "Not for
   me".
4. **Voting closes.** The ballots are kept, and nothing is scored here.
5. **The organiser builds tables** in Seating and publishes them by the tables out by time.

## Sheet view and the Night page

A Democracy night has two views of the same night: Sheet view, its whole-night presentation, and the Night page, its
guided one. Both read and change the same sign-ups, picks and nominations. The Night page is described in
[game-nights](../game-nights/behaviour.md#night-page).

### Which view opens

- **For a visit,** a `?view=` in the Night page's address decides. The page reads it, not the API, and nothing is
  kept. "Can't come?" on Nights and the "You have a place" message open the Night page this way (`?view=guided`).
- **Otherwise it is the person's own presentation** (`whole-night` is Sheet view, `guided` the Night page), else the
  club's.
- **A known person's choice is kept** (`PUT /api/me/night-presentation`, `set_my_night_presentation`, and My account).
  With no name given yet, it lasts for the visit.
- **The view line** "Democracy night · view Sheet view | Night page" sits at the top of Sheet view, the Night page and
  My picks, unless the club turns the view switch off.
- **Switching back to Sheet view always asks** "How can we make the app better?" in a sheet. "Just switch" sends
  nothing; "Send and switch" keeps the answer first, and someone with no name yet gives it first. Switching to the
  Night page asks nothing.

### What Sheet view shows

Sheet view lays the night out like the club's sign-up sheet (its Google Sheet), in four columns:

- **Nominations:** each host's games.
- **Voting:** every participant's card, with their 1st to 3rd Choice and "Also happy to play". On a full night, or
  while anyone is on the waiting list, it ends with the Reserves List.
- **Tables:** filled once published.
- **Useful links:** the club link, with Copy, and the games members want to play, with how to update your own list on
  BoardGameGeek. The games come from Library, in a call of their own. If your own list doesn't load, the column says
  so with "Try again", which asks for that list only and says it is loading meanwhile.

How it opens and what can be changed:

- **It opens at your own card** when it knows who you are, and once you give your name or sign up.
- **"+ Attending this week"** signs you up; with no name on this browser, Join name comes first. On a full night, or
  while anyone is on the waiting list, it is "+ Join the reserves". A night not open yet offers neither, as the Night
  page offers no actions then.
- **Your own cards open sheets** to pick; everyone else's are read-only.
- **A closed phase leaves your cells open to look at:** the ▾ goes, and each sheet is read only and says why. Your own
  name keeps its ▾.
- **A refused change says why,** and the message stays through live updates until the person does something else.
- **From your own name** you withdraw from the night ([Withdrawing](#withdrawing)) or leave the Reserves List; a host
  is told why they can't. The API and the assistant do the same with `withdraw_from_night`, refused with `hosting` for
  a host.

### Choices on Sheet view

- **Each choice stays in the cell it was made in.** A 3rd choice alone is shown 3rd, with the 1st and 2nd empty;
  clearing the 1st leaves the 2nd and 3rd where they are; and a game its host withdraws leaves its own cell empty.
  Everyone's Sheet view, the API and `get_democracy_night` show the same.
- **Three cells, whatever the night ranks.** A night may let people rank more than three games on My picks. Sheet view
  shows and changes the first three, and a game ranked 4th or lower can be chosen into a cell.
- **When picking isn't open,** a Choice or "Also happy to play" sheet says why. Before it opens: "Picking isn't open
  yet. It opens Saturday 26 December at 20:00.", with the night's own date and time; the Choice cells look as they
  will once it is open. After it closes: "Picking has closed."
- **With no other game to tick,** "Also happy to play" says "No other games to tick."

### Host cards on Sheet view

- **Game 1, 2 and 3 keep their cells too.** A game goes into the cell tapped, replacing the one there, and clearing
  the cell withdraws that game. The limit on games does not refuse a replacement.
- **Tapping a cell** opens that game alone, with Clear, then the finder to choose another.
- **A card has a cell for each game the club lets a host bring** (1 to 10), and for any higher number a host's game
  already holds ([A host's games by number](#a-hosts-games-by-number)).
- **Your own Host card** is outlined in blue.
- **"Host games"** opens the shared game finder alone. The game goes into the lowest free cell, which is then the one
  open. A game's players, expansions and tutorial link are set in Host games on the Night page.
- **With no place on the night,** "Host games" says so instead, before asking for a name, and offers "+ Join the
  reserves". It says the night is full only when it is.
- **A hosting link** (`/host-call` and `?host=1`) opens Host games at once, on Sheet view as on the Night page.

### Sheets and the keyboard

Escape closes a sheet after a choice as before one. A choice brings the sheet's top, with the game chosen, into view.
Closing it gives focus back to the cell it was opened from, or to your own card when that cell is new.

## A host's games by number

[The rules](../rules.md#hosting-and-nominations) say how games are numbered and replaced.

- **The host's own list, Sheet view and the API** show a host's games in number order.
- **Nominating with a `number` puts the game there:** `nominate_game`, `nominate_for_member`, and
  `POST …/nominations`, signed in, for a member or through the club link. A number outside the range is refused before
  the game is looked up.
- **Replacing is one step.** Every refusal is checked first, then the old game is withdrawn and the new one saved
  together, and the answer's `replacedNominationId` names the old one. A refused choice costs the host nothing, and a
  game typed in as not on BGG is added to the club's games only when nothing refuses its nomination.
- **The game being replaced does not count towards the limit,** so a host a merge left with more games than the limit
  can still replace one. A preferred game does not pass that mark on.
- **A host's live games never share a number,** however many nominations arrive together. A withdrawn game holds none.
- **With no number** a game never replaces another.
- **When a name is merged into an account,** the account's numbers stay. A game that moves keeps its number if it is
  free there, else takes the lowest free one. Undoing the merge gives the name-only member the game back at the number
  it had if that is free, else at the lowest free one.

## Hosting

Host games opens in place on the Night page, with the other hosts' games still in view. It holds a search ("Find a
game") and the host's nominations.

### Finding a game

- **A game is found by name or by pasting a BGG link.** Each result shows the game card, how many members want to play
  it and which, and how many own it. The search has the shared finder's filters, game type among them.
- **While BGG is asked,** one line above the results says how many games were found and how BGG is getting on. The
  club's own games can be offered and filtered meanwhile. Sheet view's finder is the same.
- **[An add-on can't be nominated](../rules.md#hosting-and-nominations):** `game-not-found`. A nomination already made
  stays.
- **"Not on BGG? Add it yourself"** takes a name, players and playing time, with weight, link, picture and game types
  optional. The game is kept in the club's games; its host can change it later.

### Changing a nomination

- **For each nomination** the host can mark it preferred, set the player range, add or remove expansions (up to 10),
  add a tutorial link, and withdraw it.
- **Each game has one Save,** for its players, expansions and tutorial link together.
- **The games lists keep their order** while the page is open, as
  [Games offered](../game-nights/behaviour.md#games-offered) does.
- **Once offering closes,** "Your games" on the host's own row in Who's coming opens Host games, to read. Through the
  API and the assistant a host can still withdraw a game, or change its players and expansions, until voting closes.
- **Once voting has closed** only an organiser can do either; the host is refused with `voting-closed`.
- **Organisers can nominate or withdraw for a chosen member** at any time, through the API and the assistant.

### A nominated game's card

An offered game's card, on the Night page and in the sheets Sheet view opens, ends its details with "Tutorial ↗" when
its host added a link; it opens in a new tab. It is that host's own link for the night: none shows when they gave
none.

### Audit

Every nomination, preferred mark, change and withdrawal is in the audit trail with who made it and how: signed in, the
club link (by the person signed in, or the name chosen when nobody is), for someone else when an organiser acts for
another host, or the import. An organiser's nomination for a member appears once.

## Voting

### My picks

Voting happens on My picks (`/n/{link}/nights/{nightId}/picks/{personId}`), opened from the Night page's "Pick your
games →" or "Edit my picks". Opening it signs nobody up.

- **The top** has "← Back to {night}" in place of a breadcrumb, then the heading ("My picks · n of N" on a phone, "My
  picks for {night}" on a desktop), how to choose, "Saved as you go." and the page's Help card, closed. How to choose
  reads "Pick up to N and put them in order." where My picks fills places in order, and "Choose your 1st, 2nd and
  3rd." on any other night.
- **The ranked picks come first,** one place for each rank the night allows. On a desktop they sit in the right
  column, which stays in view.
  - ✕ frees a place.
  - Where My picks fills places in order, ↑ and ↓ reorder, by touch and keyboard, and an empty place reads "Empty —
    tap Pick on a game below".
- **Then "Games offered · x of y",** with "Show Not for me (n)" (then "Hide Not for me"), search with the same filters
  as the Night page and "hide what I've picked". The complexity filter there and on the Night page offers Light,
  Medium and Heavy, and Heavy takes in very heavy; a game with no weight matches none of them.
- **The cards** keep their order while the page is open, as on the Night page.
  - Where My picks fills places in order (`picksFillInOrder`; Democracy nights do), each card has Pick, OK and Not for
    me. Pick puts the game after the last pick, or in the first empty place when the last place is taken, and a picked
    card reads "Picked · 1st ✓". With every place filled, Pick is greyed with "You have 3 picks. Remove one to pick
    another."
  - On any other night the person chooses the place, with 1st, 2nd and 3rd buttons, and OK and Not for me beside them.
- **Each choice is saved in the place it holds.** Marking or picking another game moves none of them. Where places
  fill in order the picks are listed one after another. The [voting rules](../rules.md#voting) say when taking one out
  moves the others.
- **Picks and marks save as you go.** A tap here or on Sheet view changes the person's picks as they are at that
  moment, so one made on another device or tab since the page opened stays.
- **A "You're done" status card** shows the moment the 3rd pick is made.

### Once picking has closed

A My picks page left open says picking has closed and how many picks are in. Its buttons go off, and a tap saves
nothing and says so. Someone not coming has "I'm coming" there, or "+ Join the reserves" on a full night or while
anyone is on the Reserves List.

### Who can change picks

- **Each person changes only their own,** while voting is open: the picks API and `set_my_picks` refuse a change to
  anyone else's.
- **`set_my_picks` keeps an empty place** (an all-zeros id) on any night, Democracy included, as Sheet view does.
- **An organiser can set anyone's picks at any time,** audited: `PUT /api/game-nights/{id}/ballots/{personId}`, or
  `sign_up_for_member` with `ballot` (it signs the person up if they aren't coming).
- **On a cancelled night nobody can:** `night-not-open`.

### Marks from last time

OK and Not for me are remembered for each member and game (`RememberedMarks`). Others never see either.

- **OK.** When a later night offers a game the member marked OK, its card says "OK from last time", with OK not
  pressed: it is on the night's ballot only once they tap OK.
- **Not for me.** My picks shows none from last time, because it is on no ballot and Build tables could still offer
  them that game. `get_my_picks` returns it as `rememberedNo`.

### Any game

[Any game](../rules.md#voting) is something the person says in place of picks.

- **Choosing it.** It is chosen on Sheet view, as "Any Game (No Preference)", or with `anyGame` on the picks API and
  `set_my_picks`.
- **What it replaces.** It replaces their picks and OK marks; their "Not for me" marks stay. Picking a game or marking
  one OK replaces it, and the earlier picks do not come back. No remembered OK mark is offered beside it.
- **What is refused.** Sent with a filled place or an OK mark it is refused with `any-game-with-picks`.
- **How heavy.** Choosing it on Sheet view saves at once with no preference. The sheet stays open as "Your 1st choice"
  and asks "How heavy?": No preference, Light or closest, Medium or closest, Heavy or closest. Each saves at once and
  nobody has to answer. The [rules](../rules.md#any-game-how-heavy) say what it means for a seat.
- **Picking a game instead.** While on any game, a game chosen from a cell goes into that cell; straight after
  choosing any game, that is the 1st.
- **How it shows.** The Sheet view cell, the Night page and My picks say "Any Game (No Preference)", or "Any Game
  (Light)", "Any Game (Medium)" or "Any Game (Heavy)", and never "No picks yet". Home's tile for their picks says
  "Change until picking closes", never "0 of 3 picked".
- **`preferredComplexity`.** The picks API and `set_my_picks` take how heavy as `Light`, `Medium` or `Heavy`, and
  every read of a ballot returns it. Left out, it is no preference. Without `anyGame` true it is refused with
  `complexity-without-any-game`, and any other value with `complexity-unknown`.
- **`anyGame` left out.** A ballot saved that way by someone already on any game keeps it if it holds no pick and no
  OK mark.

### A host's default picks

- **They start as the host's own nominations,** the preferred one first and then by number, from the 1st down, and
  count as picks until the host changes one.
- **A host an organiser takes off the night** keeps their games on offer, but those stand in for nobody and score
  nothing until the host comes back. Then they stand in again, whatever the host had chosen before.
- **A night the club import brought in** was never opened for voting, so no default is added.

### Withdrawing

- **Withdrawing removes the person's ballot for the night,** by any route: picks, OK and "Not for me" marks, and any
  game. It counts for nothing from the moment they withdraw, and the audit trail records that it went (`VotesChanged`,
  by the app).
- **Someone who comes back while voting is open** chooses again, however soon they come back: the earlier choices
  never return and the new ones stay. After it closes they have no choices.
- **Their remembered marks are not changed,** so "OK from last time" may be offered to them again, and is on no ballot
  until they tap it.
- **A game its host withdraws** leaves its own place on a ballot empty and moves nothing else. A ballot whose games
  have all gone is not any game.

## Phases and messages

### A night's phases

- **They are the ones its selection mode declares,** set up in that order when the night opens. A night given its own
  mode runs that one; any other runs the club's, as it was when the night opened. An open night saves the settings it
  runs with when it opens or its settings are read.
- **A night that has not opened** previews the club's current settings and saves nothing. Reading a night's phases
  saves nothing.
- **A stored mode that is blank or isn't offered** runs the first mode the host registers
  (`ISelectionQueries.SelectionModeOf`), for a night or the club, and every answer gives that mode's name and how its
  picks fill. The stored value stays. A night keeps the phases it opened with; one its mode doesn't name has no
  purpose.
- **The site does not start** without a registered selection mode.
- **Each night's times are kept once, with its phases:** when the host call and voting open and close, the tables out by
  time and the reminders. A night's `phaseSchedule` and each phase's own open and close are the same stored times. They
  come from `GameNightOpened`, and only Selection changes them, when an organiser does or when the night moves
  (`GameNightMoved`).
- **Publishing.** When Seating's `TablesPublished` arrives, Selection
  [locks the night's phases](../rules.md#phases) (`ClosePhasesWhenTablesPublished`). That lock is how it knows the
  tables are published.
- **Tables out by.** The minute worker finds a night whose tables out by time has passed with no tables published, keeps
  when (`TablesOutByPassedAt`) and publishes `TablesOutByPassed`. Changing the time to one still to come clears it.
- **Teaching.** Every teaching value saved before stays stored, unused: teaching choices, teach answers, the table teach
  switch, the choices for the two teaching rules and the club's teach allowance.

### Messages

- **Each stage strategy declares the messages for the phase it runs.** Open host call declares "offering opens";
  ranked choice declares "picking opens" and up to three "picking closes soon" reminders.
- **When a phase opens or a reminder falls due,** Notifications sends what the night's strategies declare.
  [Its messages](../notifications/behaviour.md#messages) say who is told and when.
- **Two strategies declaring one message kind** stop the app at start-up.

### Live updates

Changes reach open pages without a reload. Selection sends three live topics (`SelectionLiveTopics`) through its own
port, `INightLiveUpdates`, over the [live-updates port](../shared-kernel/README.md). A page watches a night with
`IClubApi.WatchNight`.

- **`BallotSaved`: a saved pick shows on every open page.** It goes to pages inside the app only.
  - The Night page, Sheet view (the sheet open on it included) and My picks put it into the night they have. Night
    control takes how many have picked (`picked`).
  - It carries who, their places, their OK and Not for me marks, any game and how heavy (`preferredComplexity`), when
    it was saved, the ranked counts and how many have picked.
  - On the Night page, Sheet view and My picks each person has `ballotUpdatedAt`, empty for a host's default ballot,
    so a page ignores a message older than the ballot it holds.
  - The Night page reads a host's points again only while Host games is showing. Sheet view, its open sheet included,
    reads nothing after a pick by someone it has.
- **`RankedCounts`** go to `/hubs/votes` after a ballot changes, a game is offered or withdrawn, or who is coming
  changes, and after nothing else.
- **`NightOutOfDate`: any other change** makes those pages and Nights read the night again. These are a withdrawal
  that removes a ballot, the games offered, who is coming, the waiting list, a phase, a night cancelled, put back,
  moved or changed (its venue, end or limits), and the published tables.
- **A phase's scheduled time.** An open page also reads again when it comes, so the page changes at that moment, not
  when the minute worker next runs.
- **A message that arrives while a page is loading** is applied after the load. One about a person the page doesn't
  have makes it read the night.
- **When Sheet view reads its night:** when it opens; when the night or the viewer changes; after the viewer's own
  change other than a pick; after a pick by someone it doesn't have; when a phase's scheduled time comes; and on
  `NightOutOfDate`. The Night page drawing it again is not a reason to read.

## Settings

- **The club's settings** are the selection mode, which Club settings changes, and the most games a host may nominate
  and a voter may rank, each 3 to start with.
- **[A change of the club's selection mode](../architecture.md#data) leaves open nights as they are.** When the mode
  stays as it is, Selection reads no nights.
- **`list_strategies`** returns every selection strategy by stage with its settings and whether it can be chosen, and
  each selection mode with its phases in order and what each is for (`modePhases`, each with its `purpose`: `HostCall`
  or `Voting`).
