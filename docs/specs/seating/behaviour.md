# seating: behaviour

What the system does. The table and placement rules are in [rules.md](../rules.md); each strategy's steps are in its
README under `src/Seating/TableBuilding/` and `src/Seating/PlacementRules/`.

## Build tables

One workspace for the organiser, at `/organiser/build-tables`.

- **It opens for a night only once voting has closed.** Before that it says when picking closes.
- **It opens on the current night.** The date in the header switches between the open nights.
- **The header** counts people seated, tables against the limit and first choices, says draft or published, and has
  the one Publish.
- **Every change is saved to the draft** as it is made.
- **A draft made while voting is open** is kept, and shown again once voting closes. Until then a change to it is refused
  with `voting-open`.
- **First choices** are counted in one place, for the draft, proposals and builds. Each build keeps its number; an older
  build has none.

### Layout

- **On a desktop** Games by points is a side panel on the left, and Checks or History one on the right. Table cards
  are three across.
- **On a phone** the tools are in a sheet, as are Games by points, Checks and History. Not seated is a bar that
  expands, table cards are in one column, and tapping a card shows its actions.
- **Tapping a seated person** offers the tables and "Not seated"; on a phone that menu is headed "Move to…".

### Games by points

- **Every offered game shows with its points,** under every strategy.
- **Ticking a game runs it:** it gets a table with its host seated. Unticking removes the table, and its people return
  to Not seated.
- **[A host runs one game](../rules.md#table-rules-every-draft-keeps).** While one runs, their other games can't be
  ticked or added with "＋ Table", and each says why, for example "Not available: Hannah already runs a table".
- **The organiser sets how many games run,** and can change the night's points per rank.

### Voters

For any game: everyone who voted for it, with their rank or OK mark, and whether they are seated. People can be seated
from this list ("Who wants this").

- **People on any game come last,** with no points and the badge "any game" (or "any light game" and so on, where they
  said how heavy), unless they marked the game "Not for me". The focused table's filter keeps them too, by the same
  rule.
- **The list's count** is of the 1st, 2nd and 3rd choices alone.
- **A vote shows as [the place it holds](../rules.md#voting):** a 3rd choice alone is a 3rd.

### Methods

Build tables calls a table building strategy a method: By hand, Borda or STV.

- **It opens on [the night's own method](../rules.md#table-building-strategies).**
- **With no tables yet,** a method's draft becomes the tables. With tables, a method shows a preview on the cards.
  Rebuild shows the same preview, and "Rebuild with these games" uses the games ticked.
- **"Use this"** takes the preview, asking first when tables were changed by hand, and "Undo" drops it. Kept drafts
  can be compared.
- **During a preview** the counts and problems are the preview's, and publishing and changing tables are off.
- **What a kept draft remembers.** Its tables and analyses never change when pairs, newcomer marks or the newcomer
  nights limit change later, because it keeps the pairs, and the newcomers as worked out then, that it was built with.
  The next draft is built with the change. A draft with no stored rule data reads them as they are at the time.
- **People on any game** are first used to bring a table short of players up to its fewest, before it is dropped, then
  seated wherever there is room. Hard rules hold for them too. Someone who said how heavy is seated
  [by weight](../rules.md#any-game-how-heavy) first.

### Changes by hand

- **People.** Seat, move and unseat people with "Seat X at…", by dragging on a desktop, or with one click from Not
  seated into the focused table.
- **Tables.** Add a table, swap a table's game, set a table's tutorial link, remove a table, or clear all.
- **Undo and Redo.**
- **Swapping a game.** The list holds every game not running, those that can be chosen first; a game whose host
  already runs a table is off, with the reason. The new game's host takes the first seat and the old host stays as a
  player.
- **A table whose game has a tutorial link** shows it as "Tutorial ↗", opening in a new tab.

### Checks

Problems and suggestions, each with its fix.

- **Problems:** anyone not seated, a table below its minimum, a table over its maximum, and a broken hard rule.
- **Suggestions** are unmet preferences, each while its policy is on: a newcomer at a heavy game (unless they ranked it
  or asked for heavy), and a table with fewer people than "Prefer tables of at least N" asks for.
- **Every item can be tapped:** it opens "Seat at…" for a person, or goes to the table.

### Not seated

Everyone registered and not seated, late sign-ups included, with what they voted for, "Any game" or "No picks". "No
picks" is only for someone who chose nothing.

- **The best table.** Someone on any game is shown with the best table and can be seated there in one tap. It is the
  nearest to how heavy they said (the first, if they didn't say) of those with room that they didn't mark "Not for
  me". With no such table it says so. With a table focused, one tap seats them there instead.
- **How heavy.** Someone who said light is "Any light game" and their badge says "any light game"; the same for medium
  and heavy. Their best table shows its weight: "Best: Luthier (heavy, has room)". When no table of that weight has
  room it says so: "No light table has room. Closest: Rebirth (medium, has room)".
- **"Other table…"** lists the tables with room for them, closest first, each with its weight or "no complexity", and
  the games they marked "Not for me" last. The organiser can still seat them there, and their badge then says "Not for
  me"; at any other table it says "any game", or how heavy they said.

### History

Every build of the night: the first auto build, each use of a method, clearing and each restore.

- **Each entry** shows its time, method, tables, people seated, first choices, problems and who made it.
- **Restoring one** makes it the draft and adds an entry. After publishing it waits to be published again.

### On paper

Print the night, the registrations CSV and the tables CSV.

## Publishing

Who is told, and what publishing refuses, are in [rules.md](../rules.md#table-rules-every-draft-keeps).

- **Publish asks first.** It counts and lists the problems and reads "Publish anyway". Problems warn and never block.
- **If anyone coming is still not seated,** Publish names them ("3 people have no seat yet: …"). They are told as
  [the rules](../rules.md#table-rules-every-draft-keeps) say, and their Night page says an organiser is sorting it out. An organiser can seat everyone first by
  swapping a game, adding a table or asking someone to host at the last minute.
- **With nothing to publish,** Publish is off, with the reason.
- **Publishing makes the tables visible to members,** on pages already open too, and
  [locks the night's phases](../rules.md#phases).
- **What it checks and keeps.** It checks only the hard placement rules that are on, and reads only what those need. It
  keeps where each person sat before (`previousSeat`) and gives the people left without a seat (`unseated`).
- **Who to tell** is on its event, `TablesPublished`: `Changed`, about their table, and `NewlyUnseated`, that they have no
  seat. For `NewlyUnseated`, Seating keeps who has been named, for each night, until they have a published seat.
- **Afterwards a banner** names who was told (`told`, which holds both), and who the app can't reach.
- **The organiser's later changes** stay a draft until Publish is pressed again. Seats people take themselves need no
  publishing.
- **The audit trail** records building tables with the strategy and, for STV, the seed of its draw.

## Spare seats

Who may take a seat, and who goes first, is in [rules.md](../rules.md#table-rules-every-draft-keeps).

- **Opening.** Once tables are out, Organise says how many spare seats there are, at how many tables, and who has no
  seat. "Open the spare seats" names who goes first and asks how they get their seats: "They choose first" or "I'll
  seat them myself". With nobody to go first, the seats open to everyone without asking.
- **They choose first.** Only they can take a seat. The app tells them it is their turn, with the "No table yet"
  message, and Organise names anyone it can't reach because they have no notifications on.
- **I'll seat them myself.** Nobody can take a seat while the organiser seats them on Build tables.
- **Open to everyone.** The organiser opens the rest when ready; Organise asks first if someone still has no seat. The
  "No table yet" message then goes to anyone still without one.
- **Taking a seat.** On Tables, or in Sheet view's Tables column, "Sit here" asks once. The person's old seat becomes
  a spare seat, and the tables change at once for everyone, in the published tables and in the organiser's draft. They
  can move again while the seats are open, however many stay at the table they leave. They get no message about their
  own move.
- **Refused.** "You can't sit at Table 11. Choose another table." The words are the same whether the last seat has
  gone or the person is kept apart from someone there, so a keep-apart pair is never revealed.
- **Someone not coming** signs up first
  ([Once picking has closed](../game-nights/behaviour.md#once-picking-has-closed)). Someone on the waiting list can
  take a seat only once an organiser has given them a place.
- **[Withdrawing](#withdrawing)** once tables are out makes the person's seat a spare seat at once. A host asks an
  organiser instead.
- **Full or short tables.** With no spare seat left, Organise says "Every table is full." and names anyone with no
  seat. If a move leaves a table below its minimum, Organise says so, with a link to Build tables.
- **The organiser keeps the final say.** They can still move anyone and publish. If their draft had already filled a
  seat someone took, Checks shows the table over its maximum. The audit trail records every seat taken or left.
- **Closing by hand** is "Close the spare seats" on Organise.

## Published tables

- **Where.** On the club link's Night page and on Tables, with no account needed.
- **Each table** shows its game, host, players by their "Your name" and the tutorial link.
- **A member's own table** is answered by `where_am_i_sitting`.
- **After a merge,** `previousSeat` and who has been named in `NewlyUnseated` move to the account with the seats; where
  both people have one, the account's stays. Undoing the merge gives the name-only member theirs back, and the account
  keeps what it has had since.

### Withdrawing

- **When GameNights' `RegistrationChanged` says someone has withdrawn,** Seating frees their published seat, Build tables
  says "changes not published", and Seating raises `PublishedSeatFreed` (`GameNightId`, `PersonId`) with that change, so
  Stats reads the tables with the seat already empty. A repeat changes nothing.
- **The seat is empty before the event arrives:** Seating's reads that give a night's seats leave out anyone who is not
  registered, or whose withdrawal has not reached Seating yet (`GetWithdrawalsOnTheirWayAsync`). Publishing, which needs
  only table numbers and games, doesn't read registrations for it, and the reads across past nights are not checked.

## Policies

What each policy does, and its three levels, are in [rules.md](../rules.md#placement-rules-policies).

### The Policies page

- **Its level.** The selector, Club → Series → This night, shows which level the page is for and changes it. Series
  lists a Policies link for each series; Night control has "Night policies". Each level has its own address. The back
  link returns to Organise.
- **Four groups:** Keep apart, Stronger preference (keep newcomers off heavy games), Table size (prefer tables of at
  least N) and Policy order.
- **Organisers turn each policy on or off** and change its settings: the heavy-game weight limit, from 1 to 5 (anything
  else is refused with `settings-invalid`), and N. The order is set on the club's policies,
  and starts as Keep-apart pairs, Newcomers off heavy games, Prefer tables of at least N.
- **On a series' or a night's policies,** each policy that differs from the club's says "Changed", with the club's
  value, at either level. A policy has its own Reset only where it differs from the level it goes back to: the club for a
  series or a one-off night, the series for a night in a series. A series or a night also has one reset for the whole
  page.
- **Changes wait in the save bar** until saved. On the club's policies "Manage pairs" expands in place to add and
  remove keep-apart pairs, and pairs save at once.

### A night's policies

- **When a night opens it takes its series' list, else the club's,** as it is then, with each policy's settings, as
  its own. A later club or series change reaches only nights opened after it.
- **An organiser can still change an open night's own list.** A night that differs can go back with "Reset
  to the series' policies" on its Policies page, or "Reset to the club's policies" for a one-off night.
- **On Build tables each seat shows** its warnings (hard rules) and hints (soft rules).
  [Seating someone against a rule](../rules.md#placement-rules-policies) keeps the warning on the seat.
- **After a merge,** keep-apart pairs, and the pairs and newcomers each kept draft stored, follow the person into the
  other record. Undoing the merge gives the name-only member theirs back, and leaves pairs made since as they are.

## Newcomers

Seating works out [who is new](../rules.md#who-is-a-newcomer) for a night from Membership's marks and the night counts
in GameNights. Build tables flags newcomers.

## Analyses

- **Demand vs seats:** votes for each game against the seats a draft gives it.
- **Forecast tables:** what the tables would look like on the votes so far.

They are served by `GET …/seating/analyses` and `get_table_analyses`, and have no screen. They never change the
tables. A kept draft is analysed with the rule data it stored; the draft with the rule data at the time.

## Print and CSV

- **Print the night** shows the published tables and everyone registered with their picks, with a print stylesheet
  that leaves out the top bar and buttons. Someone on any game shows "Any game" in place of picks, or "Any Game
  (Light)", "Any Game (Medium)" or "Any Game (Heavy)" where they said how heavy.
- **The tables CSV** has one row per player.

## Import

Past tables from a club data file are recorded directly, for system admins only, with an audit entry on the Import
channel and without telling anyone.
