# selection: behaviour

What the system does today. The phase, hosting and voting rules are in [rules.md](../rules.md); this page says how
a Democracy night runs.

## A Democracy night

1. The night opens and the host call starts.
2. Members nominate the games they will bring. Nominating makes a person a host and signs them up: Selection raises
   `HostNominated` with the nomination, and GameNights signs the host up (#120).
3. The host call closes (by hand, or on its schedule) and voting opens.
4. Participants rank the games they want and may mark others OK or "Not for me".
5. Voting closes. The ballots are kept; nothing is scored here.
6. The organiser builds and publishes the tables in Seating. Publishing closes and locks both phases.

## Sheet view and the Night page

A Democracy night has two views of the same night (#113). Neither adds a fact of its own: both read and change the
same sign-ups, picks and nominations.

- **Sheet view** lays the night out like the club's paper sign-up sheet: Nominations (each host's games), Voting
  (every Participant's card with their 1st to 3rd Choice and "Also happy to play"), Tables (filled once published)
  and Useful links. "+ Attending this week" signs you up; with no name on this browser, Join name comes first. Your
  own cards open popups to pick; everyone else's are read-only. It is composed in one call (`GET
  /api/nights/{nightId}/sheet`, `get_sheet_view`). On a full night the Voting column ends with the Reserves List and
  "+ Join the reserves" in place of "+ Attending this week".
- **The Night page** is the other view, unchanged.
- **Which view opens:** a `?view=` for the visit, else the person's own Democracy view, else the club's Default view.
  A known person's choice is kept (`PUT /api/me/democracy-view`, `set_my_democracy_view`, and My account); a
  visitor's lasts for the visit.
- **The view line** "Democracy night · view  Sheet view | Night page" sits at the top of Sheet view, the Night page
  and My picks, unless the club turns the view switch off.
- **Switching back to Sheet view always asks** "How can we make the app better?" (a bottom sheet on a phone, a
  dialog on desktop). "Just switch" sends nothing; "Send and switch" keeps the answer first, and a visitor gives
  their name first. Switching to the Night page asks nothing.
## Hosting

- "Host games" on the Night page opens a search and the host's nominations in place, with the other hosts' games
  still in view.
- A game is found by name or by pasting a BGG link. Each result shows the game card and how many members want to
  play it, which, and how many own it. Results can be filtered by game type.
- "Not on BGG? Add it yourself" takes a name, players and playing time, with weight, link, picture and game types
  optional. The game is kept in the club's games; its host can change it later.
- For each nomination the host can mark it preferred, set the player range, add or remove expansions (up to 10),
  choose how it is learned, add a tutorial link, and withdraw it.
- A host sees how many voters need a teach for each of their games, with no names.
- A host can turn table teach on or off for their own table.
- Organisers can nominate or withdraw for a chosen member at any time, through the API and the assistant.
- Every nomination, preferred mark, change and withdrawal is in the audit trail with who made it and how: signed in,
  the club link (by the person signed in, or the name chosen when nobody is), for someone else when an organiser acts
  for another host, or the import. An organiser's nomination for a member appears once.

## Voting

- The vote area lists the offered games with search, filters (including game type) and sorting.
- "Your ranked picks" is a panel in the page, above the games and never laid over them. Each game has Pick, which adds it as the next rank (pressing it again takes it out; a full list takes no more).
- Picks are ranked best first, by dragging or with Move up, Move down and Remove, on every pick at any count; on a phone the three buttons sit in a row under the name. OK and "Not for me" mark other
  games. Changes are kept with Save picks or dropped with Cancel.
- For each game listed, the voter may answer "Needs a teach" or "Knows the game".
- The picks screen is headed with the person's "Your name", exactly as stored ("Sky's picks"); the viewer's own picks are headed "Your picks".
- Picks can be changed while voting is open. An organiser can set anyone's picks at any time.
- A host's picks start as their own nominations, preferred first. A night the club import brought in was never opened
  for voting, so it counts only the ballots cast on the sheet; no default is added.
- Everyone with the club link sees who picked what. Teach answers are shown only to the voter and organisers.

## Phases and messages

- Selection owns each phase's times and state. The minute worker announces phases that open or close on a schedule
  and sends "closes soon" reminders; it never closes a phase that closes by hand.
- A night's phases are the ones its selection mode declares, set up in that order when the night opens (Democracy:
  the host call, then voting). A night whose mode is no longer offered gets the default mode's phases.
- Each stage strategy declares the messages for the phase it runs: open host call declares "nominations open",
  ranked choice "voting open" and the three "voting closes soon" reminders. When a phase opens or a reminder falls
  due, Notifications sends what the night's strategies declare. A reopened phase is not announced again. Two
  strategies declaring one message kind stop the app at start-up.
- Live vote counts reach open pages through the live-updates port.

## Settings

- The club's defaults (Club settings): the selection mode, the most games a host may nominate (default 3) and the
  most games a voter may rank (default 3).
- `list_strategies` returns every selection strategy by stage with its settings and whether it is built.
