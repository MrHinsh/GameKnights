# seating: behaviour

What the system does today; anything marked "With #137, not built yet" or "With #139, not built yet" is approved and still to come. The table and placement rules are in [rules.md](../rules.md); each strategy's steps
are in its README under `src/Seating/TableBuilding/` and `src/Seating/PlacementRules/`.

## Build tables

One workspace for the organiser, at `/organiser/build-tables`.

- It opens for a night at any time. While voting is open the picks can still change.
- With #137, not built yet: it opens for a night only once voting has closed. Before that it says when picking closes, and every building
  or publishing operation is refused ("voting-open").
- It opens on the current night. The date in the header switches between the open nights.
- The header counts people seated, tables against the limit and first choices, says draft or published, and has
  the one Publish.
- **Games by points.** Every offered game with its points, under every strategy. Ticking a game runs it: it gets a
  table with its host seated. Unticking removes the table and its people return to Not seated.
- **Voters.** For any game: everyone who voted for it, with their rank or OK mark and their teach answer (built today; #137 removes it), and
  whether they are seated. People can be seated from this list ("Who wants this"). People on any game come last,
  with the badge "any game" (or "any light game" and so on, where they said how heavy) and no points, unless they marked the game "Not for me"; its count is of the 1st, 2nd and 3rd choices alone.
  The focused table's filter keeps them too, by the same rule.
- **Places and any game** (#113). A vote counts as the place it holds: a 3rd choice alone earns a 3rd's points and shows as a 3rd.
  Someone who will play any game adds no points. Borda and STV seat them after everyone with picks: first to bring a table short of
  players up to its fewest, before it is dropped, then wherever there is room; never at a game they marked "Not for me", and
  the hard rules hold for them too. By hand proposes nothing for them. Someone who said light, medium or heavy is seated by
  [rules.md](../rules.md), "Any game, how heavy", which comes before filling a short table. It goes by each
  game's weight, which comes from Library. Seating reads weights with `GetWeightsAsync` when a strategy
  other than By hand runs and someone on any game said how heavy, and for Newcomers off heavy games when that rule is on.
- **Methods.** By hand, Borda and STV. Build tables opens on the night's own method, fixed when the night opened;
  if the night has none, or names one the club doesn't offer, it opens on By hand. The club's default method is
  never read for a night that is already open. With no tables yet, a method's draft becomes the tables. With tables,
  a method shows a preview on the cards to use or undo; kept drafts can be compared.
- **What a kept draft remembers.** Each kept draft stores the keep-apart pairs and the newcomers (as worked out then)
  it was built with, so its tables and analyses never change when pairs, newcomer marks or the newcomer-nights limit
  change later; the next draft is built with the change. A draft kept before this was stored reads them as they are
  now.
- **Games to run and points.** The organiser sets how many games run and can change the night's points per rank.
- **Trying a method.** Rebuild shows the same preview. "Use this" takes it, asking first when tables were
  changed by hand, and "Undo" drops it. With #137, not built yet: "Rebuild with these games" uses the games ticked; and during a preview the counts
  and problems are the preview's, and publishing and changing tables are off.
- **Changes by hand.** Seat, move and unseat people with "Seat X at…", by dragging on a desktop, or with one click
  from Not seated into the focused table. Add a table, swap a table's game, set a table's teaching (built today; #137 removes it) and tutorial
  link, remove a table, or clear all. Undo and Redo.
- With #137, not built yet: on Build tables, a table whose game has a tutorial link shows it as "Tutorial ↗", opening in a new tab.
- **Swapping a game.** With #137, not built yet: the list holds every game not running, those that can be chosen first; a game whose host already runs a
  table is off, with the reason. The new game's host takes the first seat and the old host stays as a player.
- **Checks.** Problems and suggestions, each with its fix: anyone not seated, a table below its minimum, a broken
  hard rule, an unmet preference. With #137, not built yet: no suggestion is about teaching, and every item can be tapped: it opens "Seat at…"
  for a person, or goes to the table.
- **Not seated.** Everyone registered and not seated, with what they voted for, "Any game" or "No picks". Late sign-ups
  appear here. Someone on any game is shown with the best table, the nearest to how heavy they said (the first, if they didn't say) of those with room that they didn't mark "Not for me", and can be
  seated there in one tap; with no such table it says so. Someone who said light is "Any light game" and their badge says "any light game"; the same for
  medium and heavy (#113). Their best table shows its weight: "Best: Luthier (heavy, has room)". When no table of that weight has room it
  says so: "No light table has room. Closest: Rebirth (medium, has room)". With a table focused, one tap seats them there instead. For them, "Other table…" lists the tables with room, closest first, each with its weight or "no complexity", and the games they marked "Not for me" last; the organiser
  can still seat them there, and their badge then says "Not for me"; at any other table it says "any game", or how heavy they said. "No picks" is
  only for someone who chose nothing.
- **In the API and `get_build_tables`** each person not seated, each person seated and each person who wants a game has
  `anyGame` and `no` (the ids of the games they marked "Not for me"); a table and an offered game have the `gameId` those
  name, and a table has its game's BGG `weight` (0 when none is known). `anyGame` false with nothing ranked or OK means no picks. How heavy they said is `preferredComplexity`: Light, Medium or Heavy, or null where they didn't say.
- **History.** Every build of the night: the first auto build, each use of a method, clearing and each restore.
  Restoring one makes it the draft and adds an entry; after publishing it waits for a re-publish.
  Each entry shows its time, method, tables, people seated, problems and who made it. With #137, not built yet: it also shows first choices.
- **On paper.** Print the night, the registrations CSV and the tables CSV.
- Every change is saved to the draft as it is made.
- On a desktop Games by points is a side panel on the left, and Checks or History one on the right; on a phone each covers the screen. Tapping a
  seated person offers the tables and "Not seated". With #137, not built yet: on a phone that menu is headed "Move to…", and each panel is a sheet.
- On a phone the tools are a bottom sheet, Not seated is a bar that expands, and tapping a card shows its actions.
  Table cards are three across on a desktop and one column on a phone.

## Publishing

- Publish counts the problems and asks for confirmation first, listing them and reading "Publish anyway". Problems warn and
  never block. Publish is off, with the reason, when there is nothing to publish; the API refuses it with no tables ("no-tables").
  Afterwards a banner names who was told, and who the app can't reach. With #137, not built yet: publishing while voting is open is refused ("voting-open").
- Normally an organiser seats everyone before publishing, by swapping a game, adding a table or asking someone to
  host at the last minute. Today someone left without a seat is one of the problems listed, and is sent nothing unless a later publish took a seat they had.
- With #137, not built yet: if anyone coming is still not seated, Publish names them ("3 people have no seat yet: …")
  and reads "Publish anyway"; they are sent "No table yet", and their Night page says an organiser is sorting it out.
- Publishing makes the tables visible to members, on pages already open too, closes a phase that is still open or
  hasn't opened yet, locks the night's phases, and tells people: everyone seated the first time, then only those it seats,
  those whose table or game changed and those who lost their seat. With #137, not built yet: both phases have already
  closed, so it closes none.
- The organiser's changes after publishing stay a draft until Publish is clicked again. With #139, not built yet: seats
  people take themselves need no publishing (see "Spare seats").
- Building tables is recorded in the audit trail with the strategy and, for STV, the seed of its draw.

## Spare seats

With #139, not built yet (design request 23). Who may take a seat is in [rules.md](../rules.md), "Table rules every draft keeps".

- **Opening.** Once tables are out, Organise says how many spare seats there are, at how many tables, and who has no
  seat. "Open the spare seats" names who goes first and asks how they get their seats: "They choose first" or "I'll
  seat them myself". With nobody to go first, the seats open to everyone without asking.
- **They choose first.** Only they can take a seat. The app tells them it is their turn, with the "No table yet"
  message, and Organise names anyone it can't reach because they have no notifications on.
- **I'll seat them myself.** Nobody can take a seat while the organiser seats them on Build tables.
- **Open to everyone.** The organiser opens the rest when ready; Organise asks first if someone still has no seat. The
  "No table yet" message then goes to anyone still without one.
- **Taking a seat.** On Tables, or in Sheet view's Tables column, "Sit here" asks once. The person's old seat becomes a
  spare seat, and the tables change at once for everyone, in the published tables and in the organiser's draft. They can
  move again while the seats are open, however many stay at the table they leave. They get no message about their own move.
- **Refused.** "You can't sit at Table 11. Choose another table." The words are the same whether the last seat has gone or
  the person is kept apart from someone there, so a keep-apart pair is never revealed.
- **Someone not coming** signs up first ([game nights behaviour](../game-nights/behaviour.md), "Once picking has closed").
  Someone on the waiting list can take a seat only once an organiser has given them a place.
- **Withdrawing** once tables are out makes the person's seat a spare seat at once. A host asks an organiser instead.
- **Full or short tables.** With no spare seat left, Organise says "Every table is full." and names anyone with no seat.
  If a move leaves a table below its minimum, Organise says so, with a link to Build tables.
- **The organiser keeps the final say.** They can still move anyone and publish. If their draft had already filled a seat
  someone took, Checks shows the table over its maximum. The audit trail records every seat taken or left.
- **Closing by hand** is "Close the spare seats" on Organise.

## Published tables

- On the club link's Night page and at `/n/{link}/nights/{nightId}/tables`, with no account needed.
- Each table shows its game, host, players by their "Your name", the teaching choice (built today; #137 removes it) and the tutorial link.
- A member's own table is answered by `where_am_i_sitting`.

## Policies

- The Policies page groups the rules by feature: Keep apart, Newcomers and Teaching (Teaching, and the Newcomers at teaching tables policy, are built today; #137 removes them). Keep apart always shows;
  Newcomers shows once the club counts newcomer nights or someone is marked new; any policy that is on shows.
- On a series' or a night's policies, each policy that differs says "Changed", with the default's value, and has its own Reset. With #137, not
  built yet: Prefer tables of at least N, a preference the club can turn on, with N its own number; and the three levels are one selector on the page.
- Organisers turn each policy on or off, order them and change their settings (the heavy-game weight limit, from 1 to 5; anything else is refused `settings-invalid`).
- A trail at the top, Club → Series → Nights (or This night), shows which level the page is for and links to the others. Series lists a Policies link for each series; Night control has "Night policies".
- "Manage pairs" expands in place to add and remove keep-apart pairs; pairs save at once.
- A series or a night can have its own list at its own address, or follow the level above. When a night opens it
  takes its series' (else the club's) list as it is then, with each policy's settings, as its own: a later club or
  series change reaches only nights opened after it. An organiser can still change an open night's own list, and a
  night that differs can go back with "Use the club's policies" on Build tables.
- Nights already open before nights froze their list are given one once, at start-up, by the upgrade step
  `FreezeOpenNightPolicies` (only those with none; running it again changes nothing).
- On Build tables each seat shows its warnings (hard rules) and hints (soft rules). An organiser can seat someone
  against a rule; the seat keeps its warning and the audit trail names the rule.
- Keep-apart pairs, and the pairs and newcomers each kept draft stored, follow a person who is merged into another
  record; undoing the merge puts them back as they were.

## Newcomers

Seating works out who is new for a night from Membership's marks and the night counts in GameNights; see
[rules.md](../rules.md), "Who is a newcomer". Build tables flags newcomers.

## Analyses

Demand vs seats (votes for each game against the seats a draft gives it) and Forecast tables (what the tables would
look like on the votes so far) are served by `GET …/seating/analyses` and `get_table_analyses`. They never change
the tables. A kept draft is analysed with the rule data it stored; the draft with the rule data as it is now. There is no
screen for them.

## Print and CSV

- Print the night shows the published tables and everyone registered with their picks, with a print stylesheet
  that leaves out the top bar and buttons. Someone on any game shows "Any game" in place of picks, or "Any Game (Light)",
  "Any Game (Medium)" or "Any Game (Heavy)" where they said how heavy.
- The tables CSV has one row per player.

## Import

Past tables from a club data file are recorded directly, for system admins only, with an audit entry on the Import
channel and without telling anyone.

Policies are at /organiser/policies (and /organiser/series/{id}/policies, /organiser/nights/{id}/policies). Changes are kept in the shared save bar until saved; the old address /organiser/placement-rules redirects there permanently.
