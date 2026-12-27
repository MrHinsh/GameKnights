# selection: behaviour

What the system does today; anything marked "With #137, not built yet" or "(#149, not built yet)" is approved and still to come. The phase, hosting and voting rules are in [rules.md](../rules.md); this page says how
a Democracy night runs.

## A Democracy night

Every night runs the same four steps in every mode; a Democracy night:

1. The night opens and the host call starts on its scheduled open, or at once when it has none.
2. Members nominate the games they will bring. Nominating makes a person a host and signs them up: Selection raises
   `HostNominated` with the nomination, and GameNights signs the host up (#120). Hosts count towards the night's limit:
   on a full night, or while anyone is on the waiting list, a nomination from someone who isn't coming is refused with
   `night-full`, or, in the moment before someone on the waiting list has been given their free place, `already-waiting` (you are one of them) or `people-waiting`, before anything is saved, by every route (Sheet view, the Night page, the API and `nominate_game`).
3. The host call closes on its schedule, or when an organiser closes it in Night control (with #137, not built yet, from
   Organise). Closed by hand, voting opens at once; on its schedule, voting opens then, or at its own time when the schedule
   gives it one.
4. Participants rank the games they want and may mark others OK or "Not for me".
5. Voting closes on its schedule, or when an organiser closes it, as the host call does. The ballots are kept; nothing is
   scored here.
6. The organiser builds tables in Seating and publishes them. Publishing closes a phase that is still open or hasn't opened
   yet; after it, phases are locked. With #137, not built yet: only once voting has closed can the organiser build tables in Seating, and publish them
   by the tables out by time. Publishing closes no phase; after it, phases are locked.

## Sheet view and the Night page

A Democracy night has two views of the same night (#113). Neither adds a fact of its own: both read and change the
same sign-ups, picks and nominations.

- **Sheet view** lays the night out like the club's sign-up sheet (its Google Sheet): Nominations (each host's games), Voting
  (every Participant's card with their 1st to 3rd Choice and "Also happy to play"), Tables (filled once published)
  and Useful links. "+ Attending this week" signs you up; with no name on this browser, Join name comes first. Your
  own cards open popups to pick; everyone else's are read-only. It is read in one call (`GET
  /api/nights/{nightId}/democracy`, `get_democracy_night`), and refuses the same nights as the Night page: a past night, or one
  that isn't a Democracy night, is 404 `night-not-found`. The answer's `refusals` holds the code a change would be refused with (`sign-in-or-name-required` for a visitor nobody knows yet), or null for a change the caller may make now. With #45, not built yet: `refusals` is given only when asked for (`includeRefusals`), as `get_democracy_night` does, and is otherwise left out. For a nomination null does not cover the most games per host: at that limit one with no number is refused `nomination-limit`, and one with a number in use replaces that game. Useful links holds the
  club link, with Copy, and the games members want to play, with how to update your own list on BoardGameGeek; the games
  come from Library, not from this call (design requests 31 and 32). If your own list doesn't load, the column says so with "Try again", which asks for that list only (approved 2026-12-26, #113; not built). On a full night, or while anyone is on the list, the Voting column ends with the Reserves List and
  "+ Join the reserves" in place of "+ Attending this week". A night not open yet (its Host call has not started)
  offers neither, as the Night page offers no actions then (`nightOpened` is false).
- **On Sheet view each choice stays in the cell it was made in** (#113). A 3rd choice alone is shown 3rd, with the 1st
  and 2nd empty; clearing the 1st leaves the 2nd and 3rd where they are; and a game its host withdraws leaves its own
  cell empty. Everyone's sheet, the API and `get_democracy_night` show the same: `ranks` has one entry a place, null
  where it is empty. A choice counts as the place it holds, on every kind of night: scoring, table building, stats and exports
  read the ballot's `places`, so a 3rd choice alone earns a 3rd's points. A ballot's `ranks` are the same games in order with the
  empty places left out. My picks saves each choice in the place it holds too: marking
  another game, answering a teach question (built today; #137 removes it) or picking another game moves none of them. Where My picks fills places in order it lists the
  picks one after another; taking one out moves the later ones up only when no place was empty.
- **Game 1, 2 and 3 on a Host card do the same** (#113): a game goes into the cell tapped, replacing the one there, and
  clearing the cell withdraws that game. Tapping a cell opens that game alone, with Clear, then the finder to choose another; the
  limit on games does not refuse a replacement. Your own Host card is outlined in blue. A card has a cell for each
  game the club lets a host bring (1 to 10), and for any higher number a host's game already holds. See "A host's games by number".
- **From your own name** you withdraw from the night, which removes your choices for it (see Voting), or leave the Reserves List; a host is told why they can't. The API and
  the assistant do the same with the existing withdraw (`withdraw_from_night`), refused `hosting` for a host.
- **A closed phase** leaves your cells open to look at: the ▾ goes, and each popup is read only and says why. Your own name keeps
  its ▾. Before picking opens, your Choice cells look as they will then, and their popups say it isn't open.
- **When picking isn't open** (approved, not built yet, #113; today it says "Picking is closed until an organiser opens it." both before and after), a
  Choice or "Also happy to play" popup says why. Before it opens: "Picking isn't open yet. It opens Saturday 26 December at 20:00.", with
  the night's own date and time, or only the first sentence if none is set. After it closes: "Picking has closed." With no
  other game to tick, "Also happy to play" says "No other games to tick."
- **A popup keeps the keyboard.** Escape closes it after a choice as before one; a choice brings its top, with the game chosen,
  into view; and closing it gives focus back to the cell it was opened from (or to your own card, when that cell is new).
- **The sheet opens at your own card** when it knows who you are, and once you give your name or sign up.
- **"Host games"** opens the shared game finder alone; the game goes into the lowest free cell (Game 1), which is then the one open. A
  game's players, expansions, teaching (built today; #137 removes it) and tutorial are set in Host games on the Night page. With no place on the night it says so instead, before asking a
  visitor for a name, and offers "+ Join the reserves": it says the night is full only when it is. The hosting links (`/host-call` and `?host=1`) open it
  at once, on Sheet view as on the Night page.
- **Three cells, whatever the night ranks.** A night may let people rank more than three games (My picks); the sheet
  shows and changes the first three, and a game ranked 4th or lower can be chosen into a cell.
- **A refused change says why**, and the message stays through live updates until the person does something else.
- **The Night page** is the guided presentation.
- **Which view opens:** a `?view=` in the Night page's address for the visit (the page reads it, not the API), else the
  person's own presentation (`whole-night` is Sheet view, `guided` the Night page), else the club's. "Can't come?" on Nights and the "You have a place" message open the
  Night page this way (`?view=guided`), for that visit; nothing is kept.
  A known person's choice is kept (`PUT /api/me/night-presentation`, `set_my_night_presentation`, and My account); a
  visitor's lasts for the visit.
- **The view line** "Democracy night · view  Sheet view | Night page" sits at the top of Sheet view, the Night page
  and My picks, unless the club turns the view switch off.
- **Switching back to Sheet view always asks** "How can we make the app better?" (a bottom sheet on a phone, a
  dialog on desktop). "Just switch" sends nothing; "Send and switch" keeps the answer first, and a visitor gives
  their name first. Switching to the Night page asks nothing.

## A host's games by number

- A host's games are numbered 1 to the most a host may bring (#113). A game keeps its number when another is withdrawn or
  marked preferred; the host's own list, Sheet view and the API show them in that order.
- Nominating with a `number` puts the game there (`nominate_game`, `nominate_for_member`, `POST …/nominations`, signed in, for a
  member or through the club link). A number in use replaces the game there: every refusal is checked first, then the
  old game is withdrawn and the new one saved in one step, and the answer's `replacedNominationId` names it. So a refused choice
  costs the host nothing, and a game typed in as not on BGG is added to the club's games only when nothing refuses its nomination. The game being replaced does not count towards the limit, so a host a merge left with more games than the limit can still
  replace one, and a preferred one does not pass that mark on. Once voting has closed only an organiser can replace one, as with withdrawing.
- A host's live games never share a number, however many nominations arrive together; a withdrawn game holds none.
- With no number the game takes the lowest free one and never replaces a game. A number outside 1 to the most is refused
  `nomination-number-invalid`, before the game is looked up.
- When a name is merged into an account, the account's numbers stay; a game that moves keeps its number if it is free there,
  else takes the lowest free one, and undoing the merge gives it back.

## Hosting

- "Host games" on the Night page opens Host games in place above Who's coming: a search ("Find a game") with every
  filter its board draws, and the host's nominations, with the other hosts' games still in view. Once hosting the
  button reads "Hosting · n ✓"; Close folds it. With #137, not built yet: the button reads "Offer a game" while games are being offered.
  Once offering closes, "Your games" on the host's own row in Who's coming opens it, to read.
- A game is found by name or by pasting a BGG link. Each result shows the game card and how many members want to
  play it, which, and how many own it. Results can be filtered by game type.
- **While BGG is asked** (#149, not built yet), one line above the results says how many games were found and how BGG is getting on. The club's
  own games can be offered and filtered meanwhile. The board for Host games has the words; Sheet view's finder is the same.
- An add-on can't be nominated: `game-not-found`, from `AddOn` on Library's `GameDto`. A nomination already made stays, and
  the club import brings in the ones its file holds (#149, not built yet).
- "Not on BGG? Add it yourself" takes a name, players and playing time, with weight, link, picture and game types
  optional. The game is kept in the club's games; its host can change it later.
- For each nomination the host can mark it preferred, set the player range, add or remove expansions (up to 10),
  choose how it is learned (built today; #137 removes it), add a tutorial link, and withdraw it.
  With #137, not built yet: each game has one Save, for its players, expansion and tutorial link together.
- A host sees how many voters need a teach for each of their games, with no names (built today; #137 removes it).
- A host can turn table teach on or off for their own table (built today; #137 removes it).
- Organisers can nominate or withdraw for a chosen member at any time, through the API and the assistant.
- Every nomination, preferred mark, change and withdrawal is in the audit trail with who made it and how: signed in,
  the club link (by the person signed in, or the name chosen when nobody is), for someone else when an organiser acts
  for another host, or the import. An organiser's nomination for a member appears once.

## Voting

- Voting happens on My picks (`/n/{link}/nights/{nightId}/picks/{personId}`), opened from the Night page's "Pick
  your games →" or "Edit my picks"; opening it signs nobody up. It has no breadcrumb: "← Back to {night}" is at the
  top, then the heading ("My picks · n of N" on a phone, "My picks for {night}" on desktop), how to choose, "Saved
  as you go." (where My picks fills places in order, "Pick up to N and put them in order."; on any other night, "Choose
  your 1st, 2nd and 3rd.") and the page's Help card, closed.
- The ranked picks come first, one place per rank the night allows (3 by default): ✕ frees a place, and
  where My picks fills places in order ↑ and ↓ reorder, by touch and keyboard, with no drag grip (FR-016); there, an empty
  place reads "Empty — tap Pick on a game below" (not built yet). On desktop they sit in the right column, which stays in view.
- Below, "Games offered · x of y" with "Show Not for me (n)" (then "Hide Not for me"), search with the same filters
  as the Night page (players, playing time, teaching, built today until #137 removes it, and "hide what I've picked" among them), then the cards. Where
  My picks fills places in order (with #115, not built yet, `picksFillInOrder`; Democracy nights do), each card has Pick, OK and Not for me; Pick puts the game after the last pick, or in the first empty place when the last place is taken, and a picked card reads
  "Picked · 1st ✓". With every place filled, Pick is greyed with "You have 3 picks. Remove one to pick another."
  On any other night the person chooses the place, with 1st, 2nd and 3rd buttons, and OK and Not for me beside them.
- Picks and marks save as you go; there is no Save or Cancel. A tap here or on Sheet view changes the person's picks as they
  are now, so one made on another device or tab since the page opened stays.
- OK and Not for me are remembered per member and game (`RememberedMarks`): when a later night offers a game the
  member marked OK, its card says "OK from last time", with OK not pressed: it is on the night's ballot only once they tap OK.
  My picks shows no "Not for me" from last time, as it is on no ballot and Build tables could still offer them that game;
  `get_my_picks` returns it as `rememberedNo`. Others never see either.
- "Do you know these games?" (the teach card) follows the games: for each pick, "I know it" or "I need a teach",
  saved as you go. Built today; #137 removes it.
- Picks can be changed while voting is open, each person only their own: the picks API and `set_my_picks` refuse a
  change to anyone else's. On any night, Democracy included, `set_my_picks` keeps an empty place (an all-zeros id), as
  Sheet view does. An organiser can set anyone's picks at any time, audited: `PUT /api/game-nights/{id}/ballots/{personId}`, or
  `sign_up_for_member` with `picks` (ranked games only; it signs the person up if they aren't coming). On a cancelled night nobody can: `night-not-open`.
- `get_my_picks` returns the places, the marks and the remembered marks. With #115, not built yet, it also returns
  `picksFillInOrder`, which the night's own answer and `set_my_picks` give too; both tools leave it out when the night can't be read. `list_offered_games` (and
  `GET /api/me/nights/{id}`) takes optional `players`, `playTime` (`short`, `medium` or `long`), `teaching` (built today; #137 removes it) and
  `hidePicked`. `list_offered_games` also takes `complexity` (Light, Medium, Heavy or Very heavy) and gives each game's. On the
  pages the complexity filter offers Light, Medium and Heavy, and Heavy takes in very heavy. With #113, not built yet: a game
  with no weight is "Not rated" in `list_offered_games`, which takes that as a `complexity` too, and matches no choice on the pages.
- Any game (#113) is something the person says in place of picks, not a game on their ballot: they have any game or picks, never both.
  It is chosen on Sheet view, as "Any Game (No Preference)", or with `anyGame` on the picks API and `set_my_picks`, and replaces
  their picks, OK marks and teach answers (built today; #137 removes them); their "Not for me" marks stay. Sent with a filled place or an OK mark it is refused
  `any-game-with-picks`. Picking a game or marking one OK replaces it, and the earlier picks do not come back. No remembered OK mark is offered beside it. It counts as having picked and adds no points.
- Any game, how heavy (approved, not built yet, #113). Choosing any game on Sheet view saves at once with no preference; the popup stays open as "Your 1st
  choice" and asks "How heavy?": No preference, Light or closest, Medium or closest, Heavy or closest. Each saves at once and nobody has
  to answer. The cell, the Night page and My picks then say "Any Game (Light)", "Any Game (Medium)" or "Any Game (Heavy)". What it means
  for a seat is in [rules.md](../rules.md). While on any game, a game chosen from a cell goes into that
  cell; straight after choosing any game, that is the 1st. The picks API and `set_my_picks` take how heavy, and every read of a ballot
  returns it, as `preferredComplexity`.
- Withdrawing from the night, by any route, removes the person's ballot for it (#113, FR-022): picks, OK and "Not for me" marks, teach
  answers (built today; #137 removes them) and any game. It counts for nothing from the moment they withdraw, and the audit trail records that it went
  (`VotesChanged`, by the app). Someone who comes back while voting is open chooses again, however soon they come back: the earlier choices never
  return and the new ones stay. After it closes they have no choices. Their
  remembered marks are not changed, so "OK from last time" may be offered to them again, and is on no ballot until they tap it.
- A game its host withdraws leaves its own place on a ballot empty and moves nothing else. A ballot whose games have all gone is
  not any game.
- An offered game's card, on the Night page and in Sheet view's popups, ends its details with "Tutorial ↗" when its host added a
  link; it opens in a new tab. It is that host's own link for the night: none shows when they gave none.
- Someone on any game shows "Any Game (No Preference)" (or "Any Game (Light)" and so on, as above) in place of picks on the Night page, never "No picks yet", and Home's tile
  for their picks says "Change until picking closes", never "0 of 3 picked".
- A host's picks start as their own nominations, the preferred one first and then by number, from the 1st down, and count as picks until they change one. A host an organiser takes off the night
  keeps their games on offer, but those stand in for nobody and score nothing until the host comes back; then they stand in again, whatever the host had chosen before. A night the club import brought in was never opened
  for voting, so it counts only the ballots cast on the sheet; no default is added.
- Everyone with the club link sees who picked what. Teach answers are shown only to the voter and organisers (built today; #137 removes them).

## Phases and messages

- Selection owns each phase's times and state. The minute worker opens and closes each phase at its scheduled time,
  and sends "closes soon" reminders. With #137, not built yet: it records each change in the audit trail as "The schedule", "Automatic". People are told
  when a phase opens, not when it closes.
- A night's phases are the ones its selection mode declares, set up in that order when the night opens (Democracy:
  the host call, then voting). A night given its own mode runs that one; any other runs the club's, as it was when the
  night opened. A night whose mode isn't offered gets the default mode's phases.
- With #115, not built yet, in place of the last sentence above:
  - A night or club whose stored mode is blank or isn't offered runs the first mode the host registers
    (`ISelectionQueries.SelectionModeOf`), and every answer gives that mode's name and how its picks fill. The stored value
    stays. A night keeps the phases it opened with; one its mode doesn't name has no purpose.
  - A night that has not opened previews the club's current settings and saves nothing; an open one saves the settings it
    runs with when it opens or its settings are read. Reading a night's phases saves nothing. The site does not start
    without a registered selection mode.
- Each stage strategy declares the messages for the phase it runs: open host call declares "nominations open",
  ranked choice "voting open" and the three "voting closes soon" reminders. When a phase opens or a reminder falls
  due, Notifications sends what the night's strategies declare. A reopened phase is not announced again. Two
  strategies declaring one message kind stop the app at start-up.
- Live vote counts reach open pages through the live-updates port. The pages then read the night again, so changes to the
  games offered, who is coming, the waiting list, a phase, a night cancelled, put back, moved or changed (its venue, end or limits) and the published tables show without a reload on
  Sheet view (the popup open on it included), the Night page, My picks and Nights. An open page also reads again when a phase's scheduled
  time comes, so it changes at that moment, not when the minute worker next runs.
- With #45, not built yet, in place of the entry above, Selection sends three live topics (`SelectionLiveTopics`):
  `RankedCounts`, `BallotSaved` and `NightOutOfDate`:
  - A saved pick shows on every open page without a reload (`BallotSaved`): the Night page, Sheet view (the popup open on
    it included) and My picks put it into the night they have, and Night control takes how many have picked (`picked`). It
    carries who, their places, their OK and Not for me marks, any game and how heavy (`preferredComplexity`), when it was saved, the ranked counts
    and how many have picked; never teach answers. It goes to pages inside the app only. Each person on the first three
    has `ballotUpdatedAt`, empty for a host's default ballot, so a page ignores a message older than the ballot it holds.
    The Night page reads that host's points again only while Host games is showing; Sheet view, its popup included, reads
    nothing after a pick by someone it has.
  - A message that arrives while a page is loading is applied after the load. One about a person the page doesn't have
    makes it read the night.
  - Ranked counts go to `/hubs/votes` after a ballot changes, a game is offered or withdrawn, or who is coming changes,
    and after nothing else.
  - Any other change makes those pages and Nights read the night again (`NightOutOfDate`): a withdrawal that removes a
    ballot, the games offered, who is coming, the waiting list, a phase, a night cancelled, put back, moved or changed (its
    venue, end or limits) and the published tables. An open page also reads again when a phase's scheduled time comes.
  - Sheet view reads its night when it opens, when the night or the viewer changes, after the viewer's own change other than
    a pick, after a pick by someone it doesn't have, when a phase's scheduled time comes, and on `NightOutOfDate`. The Night
    page drawing it again is not a reason to read.
  - Selection sends all three through its own port, `INightLiveUpdates`, over the live-updates port. A page watches a
    night with `IClubApi.WatchNight`.
  - The offered games (`GetOfferedGamesAsync`) and how many people ranked each (`GetRankedCountsAsync`) are separate
    queries. The offered games, the ballots (`GetBallotsAsync`) and the phases (`GetPhasesAsync`) are read for one night
    or many. `GetHostsAsync` gives nights' hosts, `GetPeopleWhoHaveChosenAsync` who has picks or any game, and
    `GetBallotAsync` one person's ballot.

## Settings

- The club's defaults (Club settings): the selection mode, the most games a host may nominate (default 3) and the
  most games a voter may rank (default 3).
- With #115, not built yet: before the club's selection mode changes, every open night, and every cancelled night dated
  today or later, without its own saved settings saves the ones it runs with (`IGameNightQueries.GetOpenOrRestorableAsync`),
  so none changes mode. When the mode stays as it is, Selection reads no nights.
- `list_strategies` returns every selection strategy by stage with its settings and whether it is built. With #115, not
  built yet, it also returns each selection mode with its phases in order and what each is for (`modePhases`, each with its
  `purpose`: HostCall or Voting).
