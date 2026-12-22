# selection: behaviour

What the system does today. The phase, hosting and voting rules are in [rules.md](../rules.md); this page says how
a Democracy night runs.

## A Democracy night

Every night runs the same four steps in every mode; a Democracy night:

1. The night opens and the host call starts on its scheduled open.
2. Members nominate the games they will bring. Nominating makes a person a host and signs them up: Selection raises
   `HostNominated` with the nomination, and GameNights signs the host up (#120).
3. The host call closes on its schedule, or early from Organise, and voting opens at once.
4. Participants rank the games they want and may mark others OK or "Not for me".
5. Voting closes on its schedule, or early from Organise. The ballots are kept; nothing is scored here.
6. Only then can the organiser build tables in Seating, and publish them by the tables out by time. Publishing
   closes no phase; after it, phases are locked.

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
- On Sheet view (#113) each choice stays in the cell it was put in: a 3rd choice stays 3rd with the 1st and 2nd empty, and
  clearing a cell moves nothing else. Game 1, 2 and 3 on a Host card do the same: a game goes into the cell tapped,
  replacing the one there, and clearing the cell withdraws that game.
- Any game (#113) is a state of the person's attendance, not a game on their ballot: they have any game or picks, never both.
  It is chosen on Sheet view, as "Any Game (No Preference)", and replaces their picks and OK marks; picking a game or
  marking one OK replaces it, and the earlier picks do not come back.
- An offered game's card ends its details with "Tutorial ↗" when its host added a link; it opens in a new tab.
- Picks can be changed while voting is open. An organiser can set anyone's picks at any time.
- A host's picks start as their own nominations, preferred first. A night the club import brought in was never opened
  for voting, so it counts only the ballots cast on the sheet; no default is added.
- Everyone with the club link sees who picked what. Teach answers are shown only to the voter and organisers.

## Phases and messages

- Selection owns each phase's times and state. The minute worker opens and closes each phase at its scheduled time,
  records it in the audit trail as "The schedule", "Automatic", and sends "closes soon" reminders. People are told
  when a phase opens, not when it closes.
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
