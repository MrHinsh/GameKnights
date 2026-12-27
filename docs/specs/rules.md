# Product rules

The rules the code enforces today, in the club's words; anything marked "With #137, not built yet", "With #139, not
built yet" or "(#149, not built yet)" is approved and still to come. Each names where it lives so it can be checked. The
principles they serve are in the [constitution](../../.specify/memory/constitution.md); the reasoning and the other
rules not built yet are in [docs/archive/design.md](../archive/design.md) and the Feature issues.

Words are used as in the [lexicon](lexicon.md).

## Taking part

- **No account needed.** Anyone with the club link can sign up, host, pick games and see the tables, by typing or
  picking a name. An account only protects a person's own entries. (GameNights, Membership; constitution I.)
- **One name each.** A new name that someone in the club already uses is refused; the person is asked to add an
  initial or a nickname. (People.)
- **Sign-up has no phase of its own.** People sign up while the host call or voting is open, and still can after
  voting closes; a late sign-up comes with no picks and the organiser seats them. With #139, not built yet:
  or they take a spare seat themselves when it is their turn. (GameNights;
  `tests/E2E/LateSignUpJourneyTests.cs`.)
- **No limit unless the club sets one.** With an attendee limit set and reached, a night is full. While a night is full,
  or anyone is on its waiting list, only an organiser can sign anyone up; anyone else is refused: `night-full` while it
  is full; when it has room, `already-waiting` for someone on the list and `people-waiting` for anyone else. Once the
  list is empty, anyone may take a free place. Lowering the limit keeps everyone already in. An organiser can add anyone
  past the limit or ahead of the list, and is never refused for want of a place. (`GameNight.NoPlaceFor`; #113.)
- **A full night has a waiting list.** Anyone the app knows (signed in, or a name-only member through the club link) may
  join it, for themself only (`PUT /api/nights/{nightId}/wait`, `wait_for_place`); anyone else gets 401
  `sign-in-or-name-required`. Joining is refused, in order: `night-not-found`, `night-not-open`, `already-registered`,
  `already-waiting`, and `night-has-room` when the night has room and nobody is waiting. (`GameNight.WaitForPlace`; #113.)
- **Free places go to the waiting list, in order.** While the host call or voting is open, when a place frees up or the
  limit is raised or removed, the first on the list gets it at once and is told by email and in the browser, as they
  chose on Notifications (`PlaceOnNight`). At any other time nobody moves up: the list keeps its order and a free place
  is kept for it. When the host call or voting opens or reopens, by hand or on schedule (`PhaseOpenedOrReopened`), the
  first on the list get the free places at once; so they do when a skipped date is put back while one is open.
  (`GameNight.GiveFreePlaces`, `INightPhaseState`; #113.)
- **Hosts count towards the limit like everyone else.** Someone who isn't coming can't nominate a game while a sign-up of
  theirs would be refused for want of a place: the nomination gets the same refusal (`night-full`, `already-waiting` or
  `people-waiting`) and nothing is saved (no nomination, no sign-up, no new game). Someone already coming nominates as
  usual. An organiser's own nomination, or one they make for a member, is never refused for want of a place. If the last
  place goes between a nomination and the sign-up it leads to, the nomination is taken back
  (`HostRegistrationRefused`). (`INightPlaces`, `INominate.MayNominateAsync`; #113.)
- **A host can't withdraw themself.** A person with a game nominated on a night who withdraws themself is refused
  (409 `hosting`), an organiser included; an organiser can always withdraw someone else who is hosting. They withdraw their games first, or ask an
  organiser; with #137, not built yet: once offering closes, the screens say only to ask an organiser. Someone on the
  waiting list who withdraws leaves it, and the order of the rest is kept. (`WithdrawFromNightScreen`; #113.)
- **Withdrawing removes a person's choices for that night**, by any route: ranks, OK marks, "Not for me" marks, teach
  answers (built today; #137 removes them) and any game. A withdrawn host's games stay offered until they are withdrawn, but don't stand in as choices or
  score while the host isn't coming. (#113.)
- **Nominating signs the host up.** A person who nominates a game is registered for that night, if it has a place for them.
- **Organisers can act for anyone.** An organiser can sign a member up or off, set their picks and nominate for
  them at any time. These changes are marked as made for someone else in the audit trail. (Constitution III.)

## Phases

Every night, in every selection mode (Ranked choice included), runs the same four steps: the host call, voting, table
building and publishing. With #137, not built yet: screens call the steps "Offering games", "Picking games", "Building
tables" and "Tables out". The host call and voting are the night's phases; every selection mode declares them, in that order
(`ISelectionMode.Phases`: `HostCall`, then `Voting`). With #115, not built yet: a mode declares one for each purpose, a
rule or screen that needs the host call or voting finds it by its purpose, and a phase's id is the mode's own. Table building and publishing are Seating's steps, not
phases. A phase operation takes only a name in the night's list, in any case, or the phase's position in that list
("0", "1"); any other is refused ("phase-not-found"). (`Selection/Domain/Phases/Phase.cs`,
`Selection/Modes/Democracy/`.)

- **A phase opens and closes on the phase schedule, or by hand.** Each time in the schedule is optional and none is set
  to start with. With no opening time, the host call opens when the night opens and voting opens when the host call
  closes; with no closing time, a phase stays open until an organiser closes it. The worker opens and closes each phase
  that has a time.
- **With #137, not built yet: the phase schedule is required.** The club's starts as: the host call opens 13 days before
  the night at 09:00; voting opens, and the host call closes, 5 days before at 20:00; voting closes the day before at
  20:00; tables out by 17:00 on the day. The club sets it once (Club settings); an organiser can change one night's
  times (Night control).
- **"Tables out by".** With #137, not built yet: a time shown to members (club default, changeable per night). If tables
  are not published by then, organisers get a reminder. It closes nothing.
- **An organiser can** open a phase, close it now, give it a new close and reopen a closed one (Night control). A new
  close must be in the future and after the phase opens. With #137, not built yet: closing the current phase now is on
  Organise, which asks first, and Night control changes one night's times.
- **Closing a phase early opens the next one at once** (closing the host call opens voting), overriding its
  scheduled open.
- **Closing a phase that has not opened** opens and closes it at once.
- **Announced once.** People are told once when a phase opens, and by voting's "closes soon" reminders before it closes.
  Nobody is told that it has closed. A reopened phase is not announced again.
- **"Closes soon" reminders.** A phase's close may carry up to three reminders, each a number of
  minutes before the close. None is sent unless set. Only voting's reminders send a message. Each is sent once;
  reminders that fall due together go as one. Moving the close clears what was sent. Today each is from
  1 minute to 7 days before the close. With #137, not built yet: the club's reminders are set in Club settings, for nights set up
  afterwards. Each is at a different time, after voting opens and before it closes, with no 7-day limit. If one night's times
  change so that a reminder would come before voting opens, it isn't sent.
- **Tables can be built at any time**, and picks can still change while voting is open. Publishing closes any phase that
  is still open or has not opened yet. After publishing, phase changes are refused ("tables-published").
- **With #137, not built yet: tables are built after voting.** Build tables opens for a night only once voting has
  closed; before that, building and publishing are refused ("voting-open"). Publishing closes no phase, since both have
  already closed.
- **Phase changes are audited** when an organiser makes them or publishing closes a phase. With #137, not built yet:
  scheduled changes are audited too, with who "The schedule" and how "Automatic".
- **Series open their own nights.** The next night of an active series opens once the series has no open night
  from today on. Running the worker twice opens nothing more.

## Hosting and nominations

- **Any member can host**, with or without an account, while the host call is open. An organiser can add a
  nomination at any time. (Open host call.)
- **Up to three games per host** by default (a club setting), and one may be marked preferred. No game is preferred
  until the host marks one.
- **Player range.** A nomination starts with BGG's player range; the host can set their own, not limited by BGG's.
  After voting closes only an organiser can change a nomination's players or expansions.
- **Games not on BGG** can be nominated: the host gives a name, players and playing time. The game is kept for
  anyone to nominate again.
- **An add-on can't be nominated** (#149, not built yet)**.** An expansion or accessory on BGG is refused as a game, however it is
  chosen; the club import still brings in the nominations its file holds. A host can still add an expansion to a game they nominated.
- **Teaching is only the tutorial link.** A host, or an organiser for them, can give a game a tutorial link, which must start
  with `https://`; it shows with the game. Whether a host teaches is between them and their table. With #137, not built yet:
  the app asks nothing about teaching, and it changes no picks, seats or times. Until then the app still has what is marked
  "#137 removes it" or "#137 removes them" here, and a teach allowance that nothing sets (`TeachAllowanceMinutes`), which #137 removes too.
- **Teaching choice** (#137 removes it). Each nomination says how the game is learned: "Watch a video" (the default),
  "Willing to teach" or "Must watch a video". It is a suggestion and is never enforced.
- **A host's games keep their numbers.** A number a host gives is from 1 to the club's most per host (else
  `nomination-number-invalid`); a merge or an import may number above it, so no game is lost. Nominating with a number
  already used replaces that game in one step, once every check has passed; with no number, it takes the lowest free one.
  Withdrawing a game or marking it preferred changes no other's number. Once voting has closed only an organiser can
  replace a game (`host-call-closed`, or `voting-closed` if the host call is still open). (#113.)

## Voting

- **Ranked picks.** A participant ranks up to three games by default (a club setting), best first, and may mark
  other games OK or "Not for me". A ballot marks each game once and uses only games still offered. A ballot may
  rank nothing.
- **Each choice keeps its place.** A 3rd choice is a 3rd, even with no 1st or 2nd, and counts as a 3rd for points,
  Borda's rounds, stats and Build tables. STV uses the order of the choices, and the place where it compares how high
  people ranked a game. A host withdrawing a game empties only its place, and so does clearing a choice in the
  whole-night presentation. Where My picks fills places in order, taking one out moves the later ones up only when no place
  was empty. (#113.)
- **Any game or picks.** Someone coming has either any game or picks, never both. Any game adds no points and counts
  as having chosen. Borda and STV seat these people after everyone with picks, wherever there is room, but
  never at a game they marked "Not for me". They can fill a table that is short of players. Sending both is refused
  (`any-game-with-picks`). (#113.)
- **Any game, how heavy** (approved, not built yet, #113). Someone on any game may also say light, medium or heavy; if they don't, they have no
  preference. Light and medium are those [weight bands](lexicon.md); heavy is heavy or very heavy. When they are given a seat it is at a table of
  that weight with room. If none has room, it is at the closest by weight; of two equally close, the lighter. Closeness is measured from the edge
  of the weight they asked for, with weights rounded to one decimal as screens show them. A game with no weight comes last. Where
  tables are still equal, a method chooses as it does for anyone on any game, and Build tables names the first. This comes before
  filling a table that is short of players: they fill one only when it is of that weight, or is the closest with room. It is a preference, never a reason to leave someone without a seat, and the hard placement rules and
  "Not for me" still come first.
- **Voting only collects ballots.** Nothing is scored or chosen while voting is open or when it closes.
- **A host's picks default to their own nominations**, preferred game first, until they change them. A night
  brought in by the club import counts only the ballots cast on the sheet; no default is added.
- **Every reorder has buttons.** Where My picks fills places in order, picks are reordered with ↑ and ↓; on any
  other night the 1st, 2nd and 3rd buttons move them. ✕ removes one, there is no drag grip, and they save as you go. (FR-016; Constitution XII.)
- **Teach answers are optional** (#137 removes them). For each pick a voter may say "I need a teach" or "I know it". It is always the voter's own choice.

## Table rules every draft keeps

These hold under every table building strategy and for changes by hand.
(`Seating/Domain/HandSeating.cs`, `Seating/Application/SeatingApplication.cs`.)

- **A host sits at their own table.** A host cannot be moved or unseated ("host-stays"); to move them, change the
  table's host first.
- **A host runs one game.** Ticking a second game for the same host is refused ("one-game-per-host"). When a
  strategy chooses between a host's nominations, their preferred one runs if it can.
- **One seat each.** Seating a person who sits elsewhere moves them.
- **No table exceeds its maximum** ("table-full"). An organiser can change a table's fewest and most players.
- **Only registered people are seated.** Through the assistant, seating someone not signed up signs them up in the
  same step.
- **The organiser decides how many games run.** A strategy proposes a number; the organiser sets or changes it (at
  least one).
- **A table limit caps games, never players.** Where the night has a table limit, no more games run than that
  ("table-limit"). With none, any number can run.
- **Two hosts may bring the same game** as two tables.
- **Publishing warns and never blocks.** Anyone left unseated, or a table below its minimum, is a warning. The one
  refusal is publishing with no tables at all ("no-tables").
- **Tables stay a draft until published.** Members see nothing until the organiser publishes. The organiser's later
  changes stay a draft until published again. With #139, not built yet: a spare seat
  someone takes or leaves themself shows at once.
- **Who is told.** The first publish tells everyone seated. A later publish tells only the people it seats, whose
  table or game changed, or who lost their seat. Someone who had no seat before and still has none is told nothing.
  With #137, not built yet: anyone coming who is left without a seat is told an organiser is sorting it out.
- **With #139, not built yet: people can take a spare seat themselves** once tables are out and an organiser has opened the spare seats. The
  organiser either lets the people going first choose, or seats them, and then opens the rest to everyone, first come
  first served. Going first are the people with no seat, and those who aren't hosting, made picks and have none of them
  running. A host stays at their own table, no table goes over its maximum, and keep-apart pairs are never seated
  together this way; no other policy stops anyone. The spare seats close when the night starts, or when an organiser
  closes them. Details: [seating behaviour](seating/behaviour.md), "Spare seats".
- **Building again never replaces the tables.** Once there are tables, a strategy's new draft is kept to compare,
  and the tables change only when the organiser uses it. Every build is kept in History and can be restored.

## Table building strategies

- **A night builds with the strategy it opened with**, fixed then from its own, its series' or the club's default;
  with none, or one the club doesn't offer, By hand. A later change to the club's default reaches only nights
  opened after it. Its policies, and the rule data each kept draft was built with, are kept the same way.
- **By hand** (the default) proposes nothing: the organiser ticks the games that run and seats people.
- **Points** show under every strategy: 3 for a 1st choice, 2 for a 2nd, 1 for a 3rd, 0.5 for OK and 0 otherwise
  by default. The club sets the points per rank and the organiser can change them for a night. Points are a view;
  they choose no game.
- **Borda** runs the best-scored games that can reach their minimum players, then seats people in rounds: 1st
  choices, then 2nd, then 3rd, then OK, in the order they registered. People who did not vote, and are not on any
  game, stay unseated. The same ballots always give the same tables.
- **STV** treats each nomination as its own table whose quota is its seat limit. Each person backs their
  highest-ranked game still running; a full table keeps those who ranked it higher and passes the rest on as whole
  people; when no table fills, the weakest drops out. OK marks count as an equal last choice. Ties go to a seeded
  draw recorded in the audit trail, so the same ballots give the same tables. A night that allows three ranks or
  fewer gets a warning, not a refusal.

Details are in each strategy's README under `src/Seating/TableBuilding/`.

## Placement rules (Policies)

Rules about where a person may or should sit, applied on top of whichever strategy runs.
(`src/Seating/PlacementRules/`.)

| Rule | Kind | What it does |
| --- | --- | --- |
| Keep-apart pairs | Hard | Two people organisers have paired are not seated at the same table; blocked when the other person sits at or hosts the table |
| Newcomers off heavy games | Hard | A newcomer is not seated at a game at or above the weight limit (BGG weight, default 3.0) unless they ranked it, or, with #113, not built yet, are on any game and said heavy. A game with no weight is not blocked |
| Newcomers at teaching tables (#137 removes it) | Soft | Prefers a newcomer at a table whose host is willing to teach, unless the newcomer answered for that game |
| Prefer tables of at least N (with #137, not built yet) | Soft | Optional, off unless the club turns it on. Prefers tables of at least N players, N set by the club, the host counted once |
| Players who need a teach at teaching tables (#137 removes it) | Soft | Prefers someone who said "Needs a teach" for a game at a table of that game whose host is willing to teach |

- **Hard and soft.** A hard rule keeps a strategy from a seat: Borda tries the person's next choice; under STV the
  person cannot stay at that game. A soft rule orders who gets a contested seat; an earlier rule in the organiser's
  order outweighs a later one.
- **The organiser can always override.** By hand, an organiser can seat anyone anywhere. The seat keeps its warning
  and the audit trail names the rule.
- **A rule never moves a host** from their own game.
- **Three levels.** The club has a standing list. A series can have its own, or follows the club's. A night can
  have its own, or follows its series' or the club's, and can go back to it. A series or night turns policies on or
  off and changes their settings; the order is the club's.
- **What could not be satisfied is listed** on the draft, with the rule and its reason.
- **A host's table teach switch** (#137 removes it) decides whether the teaching policies apply at their own table.
- **A pair needs two different people**, and the same pair is not listed twice.

### Who is a newcomer

Not a rule's data: Membership keeps the marks and Seating works out the flag.

- An organiser can mark anyone new or not new at any time.
- Otherwise a person counts as new for a night when they are within their first N nights registered (a club
  setting, default 3).
- An organiser is never flagged automatically.
- Someone marked not new is never flagged.
- The flag only feeds placement rules. It never stops a person signing up, voting, hosting or playing.

## Roles

- **Organisers need an account.** A name-only member cannot be made an organiser.
- **The club never has no organiser**, and once it has two it keeps at least two. Stepping down is refused
  otherwise. (`Membership/Domain/Membership.cs`, `OrganiserRule`.)
- **There is always at least one system admin**, and only a member with an account can be one.
- **The first organiser** is whoever opens the one-time setup link; they are also the first system admin. The link
  is refused once the club is set up.
- **Organisers cannot open or change another member's settings.** A member changes their own name, usernames and
  notification choices.
- **Role changes take effect on the person's next request** and are in the audit trail.

## Privacy and visibility

(Constitution VIII.)

- **Your name.** People show everywhere by their "Your name", exactly as they typed it. It is unique in the club. Use a
  first name or nickname if you'd rather not show your surname.
- **Who has an account.** A padlock after a name shows everyone with the club link that the person has an account.
- **Picks are open.** Everyone with the club link sees who picked what.
- **Teach answers are private** (#137 removes them). Only the voter and organisers see them. A host sees how many voters need a teach
  for their games, with no names.
- **Keep-apart pairs are for organisers only.** Anyone else sees a neutral reason that names no one. Audit entries
  about pairs are restricted.
- **A visitor sees no nights**; one who is not signed in sees only the current night's date on Home.
- **Sign-in and email.** An account is known by its sign-in identity (provider and subject), never by email.
  Emails go only to the member's notifications email, which they can change or clear; with none, they get no
  emails. Email addresses are hidden in audit entries. Assistant tokens carry no email.
- **Stats.** Top hosts lists five only. "Played with most" is in a member's own stats and returned only to them. No
  stat lists who sat apart.
- **The Collection, and who wants to play what,** are for club members and everyone with the club link.

## Audit

- Every auditable change records who, when, what and how (signed in, the club link, for someone else, or the app).
- Joining a night's waiting list (`Joined`, with no reason) and leaving it (`Left`, with the reason `Stopped` or
  `TakenOff`) are recorded (`WaitingListChanged`). Someone who gets a place (the reason `GotPlace`) is recorded only as
  registered: by the app, or by the organiser who signed them up.
- The audit trail is for organisers, newest first, a page at a time, filtered by night, person, kind and dates.
  `get_audit_log` and `GET /api/audit` also take the paging contract: `search`, `filter` (a kind), `page` and
  `pageSize` (25 or 50; left out, 50), with `total`, and a page past the end gives the last.
- Import, export, backup, restore, system admin and email setup changes are audited. The mail password is never
  recorded.

## Data safety

- **Import only adds.** It never changes or removes what the site holds; the same file twice adds nothing. It never
  applies the file's club settings. A dry run comes first.
- **Restore is confirmed by typing the club's name**, takes a backup of the site as it is first, and pauses every
  save while it runs. A failed restore puts the site back as it was.
- **The newest backup is never removed** by the retention period.
- **Every night can run on paper.** Registrations and tables export as CSV and print. (Constitution IV.)
- **BGG is never called on a page load.** Game details are cached and refreshed in the background, one caller at a
  time. A game's details are loaded from BGG once and kept permanently (#149, not built yet).
