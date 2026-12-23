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

- "Host games" on the Night page opens Host games in place above Who's coming: a search ("Find a game") with every
  filter its board draws, and the host's nominations, with the other hosts' games still in view. Once hosting the
  button reads "Hosting · n ✓"; Close folds it.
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

- Voting happens on My picks (`/n/{link}/nights/{nightId}/picks/{personId}`), opened from the Night page's "Pick
  your games →" or "Edit my picks"; opening it signs nobody up. It has no breadcrumb: "← Back to {night}" is at the
  top, then the heading ("My picks · n of N" on a phone, "My picks for {night}" on desktop), "Pick up to N and put
  them in order. Saved as you go." and the page's Help card, closed.
- The ranked picks come first, one place per rank the night allows (3 by default): ↑ and ↓ reorder, ✕ frees a
  place, by touch and keyboard, with no drag grip (FR-016); an empty place reads "Empty — tap Pick on a game
  below". On desktop they sit in the right column, which stays in view.
- Below, "Games offered · x of y" with "Show Not for me (n)" (then "Hide Not for me"), search with the same filters
  as the Night page (players, playing time, teaching and "hide what I've picked" among them), then the cards. On
  Democracy nights each card has Pick, OK and Not for me; Pick fills the next empty place and a picked card reads
  "Picked · 1st ✓". With every place filled, Pick is greyed with "You have 3 picks. Remove one to pick another."
  Nights without Democracy have 1st, 2nd and 3rd buttons with OK and Not for me beside them.
- Picks and marks save as you go; there is no Save or Cancel.
- OK and Not for me are remembered per member and game (`RememberedMarks`): when a later night offers a game the
  member marked, its card shows that mark set, "OK from last time" (or "Not for me from last time"), until they
  change it. The night's ballot is unchanged until they tap a mark there. Others never see it.
- "Do you know these games?" (the teach card) follows the games: for each pick, "I know it" or "I need a teach",
  saved as you go.
- Picks can be changed while voting is open, each person only their own: the picks API and `set_my_picks` refuse a
  change to anyone else's. On any night, Democracy included, `set_my_picks` keeps an empty place (an all-zeros id), as
  Sheet view does. An organiser can set anyone's picks at any time through `sign_up_for_member`, audited.
- `get_my_picks` returns the places, the marks and the remembered marks; `list_offered_games` (and
  `GET /api/me/nights/{id}`) takes optional `players`, `playTime` (`short`, `medium` or `long`), `teaching` and
  `hidePicked`.
- Any game (#113) is something the person says in place of picks, not a game on their ballot: they have any game or picks, never both.
  It is chosen on Sheet view, as "Any Game (No Preference)", or with `anyGame` on the picks API and `set_my_picks`, and replaces
  their picks, OK marks and teach answers; their "Not for me" marks stay. Sent with a filled place or an OK mark it is refused
  `any-game-with-picks`. Picking a game or marking one OK replaces it, and the earlier picks do not come back. No remembered OK mark is offered beside it. It counts as having picked and adds no points.
- Withdrawing from the night, by any route, removes the person's ballot for it (FR-022): picks, OK and "Not for me" marks, teach
  answers and any game. It counts for nothing from the moment they withdraw, and the audit trail records that it went
  (`VotesChanged`, by the app). Someone who comes back while voting is open chooses again; after it closes they have no choices. Their
  remembered marks are not changed, so "OK from last time" may be offered to them again, and is on no ballot until they tap it.
- A game its host withdraws leaves its own place on a ballot empty and moves nothing else. A ballot whose games have all gone is
  not any game.
- An offered game's card, on the Night page and in Sheet view's popups, ends its details with "Tutorial ↗" when its host added a
  link; it opens in a new tab. It is that host's own link for the night: none shows when they gave none.
- Someone on any game shows "Any Game (No Preference)" in place of picks on the Night page, never "No picks yet", and Home's tile
  for their picks says "Change until picking closes", never "0 of 3 picked".
- On Sheet view (#113) each choice stays in the cell it was put in: a 3rd choice stays 3rd with the 1st and 2nd empty, and
  clearing a cell moves nothing else. Game 1, 2 and 3 on a Host card do the same: a game goes into the cell tapped,
  replacing the one there, and clearing the cell withdraws that game.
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
