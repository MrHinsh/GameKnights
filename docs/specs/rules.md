# Product rules

The rules the code enforces today, in the club's words. Each names where it lives so it can be checked. The
principles they serve are in the [constitution](../../.specify/memory/constitution.md); the reasoning and the rules
not built yet are in [docs/archive/design.md](../archive/design.md) and the Feature issues.

Words are used as in the [lexicon](lexicon.md).

## Taking part

- **No account needed.** Anyone with the club link can sign up, host, pick games and see the tables, by typing or
  picking a name. An account only protects a person's own entries. (GameNights, Membership; constitution I.)
- **One name each.** A new name that someone in the club already uses is refused; the person is asked to add an
  initial or a nickname. (People.)
- **Sign-up has no phase of its own.** People sign up while the host call or voting is open, and still can after
  voting closes; a late sign-up comes with no picks and the organiser seats them. (GameNights;
  `tests/E2E/LateSignUpJourneyTests.cs`.)
- **No limit unless the club sets one.** With an attendee limit set, a sign-up past it is refused ("night-full")
  and the member is offered "+ Join the reserves" instead: the Reserves List, in the order people joined
  (`POST /api/nights/{nightId}/reserves`, `join_reserves`; `not-full` while nobody is on the list and the night has room or no limit). While
  voting is open, when a place frees up or the limit is raised or removed, the first reserve is signed up at once and
  told by email and in the browser, as they chose on Notifications ("You have a place", `ReserveGotPlace`). Once voting has closed, nobody moves up: reserves stay on the list in
  order, and a freed place is kept for them (FR-008); when voting opens or reopens, the first reserves get the free
  places at once. While anyone is on the Reserves List the list stays on show and "+ Join the reserves" replaces
  "I'm coming" and "+ Attending this week", even with a place free; a sign-up by anyone, a reserve included, is
  refused with `night-full`: reserves move up in order, so only an organiser signs anyone up then. Once the list is
  empty, anyone may take a free place. Lowering the limit keeps everyone already in. A limit removed while
  voting is closed leaves the list as it is, until voting opens or the list empties. An organiser can add anyone past the limit or ahead of the reserves and is never refused. (`GameNight.JoinReserves`, `GameNight.PromoteReserves`; #113.)
- **Hosts count towards the limit like everyone else.** While a night is full, or anyone is on its Reserves List, a
  person who isn't coming can't offer a game: the offer is refused with `night-full`, nothing is saved (no nomination,
  no sign-up, no new game), and they can join the reserves instead. Someone already coming offers as usual, and an
  organiser can still sign a host up. If the last place goes between an offer and the sign-up it leads to, the offer is
  taken back. (`GameNight.NoPlaceFor`, `INominate.MayOfferAsync`; #113, FR-008.)
- **A host can't withdraw themself.** A person with a game nominated on a night who withdraws themself is refused
  (409 `hosting`), an organiser included; an organiser can always withdraw someone else who is hosting. A reserve who withdraws leaves the list, and the order of
  the rest is kept. (`WithdrawFromNightScreen`; #113.)
- **Nominating signs the host up.** A person who nominates a game is registered for that night, if it has a place for them.
- **Organisers can act for anyone.** An organiser can sign a member up or off, set their picks and nominate for
  them at any time. These changes are marked as made for someone else in the audit trail. (Constitution III.)

## Phases

A night has the phases its selection mode declares, in order (`ISelectionMode.Phases`). A Democracy night has two: the host call (`HostCall`), then voting (`Voting`). A phase operation takes only a name in the night's list, in any case, or the phase's position in that list ("0", "1"); any other is refused ("phase-not-found"). (`Selection/Domain/Phases/Phase.cs`, `Selection/Modes/Democracy/`.)

- **A phase closes by hand unless it has a scheduled close.** With no phase schedule, the default, nothing closes
  until an organiser closes it. The worker only ever acts on a scheduled time.
- **Each phase opens when the one before it closes** (voting when the host call closes), unless it was given a time or opened early.
- **An organiser can** close a phase now, open one early, extend it to a new time or until closed by hand, and
  reopen a closed one. A new close must be in the future and after the phase opens.
- **Closing a phase that has not opened** opens and closes it at once.
- **Announced once.** People are told once when a phase opens and once when it closes. A reopened phase is not
  announced again.
- **"Closes soon" reminders.** A phase with a scheduled close may carry up to three reminders, each a number of
  minutes before the close. None is sent unless set. Each is sent once; reminders that fall due together go as one.
  Moving the close clears what was sent.
- **Publishing tables closes and locks the phases.** A phase still open or not yet open closes quietly when tables
  are published, with no "open" or "closed" message. After that, phase changes are refused ("tables-published").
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
  anyone to nominate again and is not refreshed from BGG.
- **Teaching choice.** Each nomination says how the game is learned: "Watch a video" (the default), "Willing to
  teach" or "Must watch a video". It is a suggestion and is never enforced. A tutorial link must start with
  `https://`.

## Voting

- **Ranked picks.** A participant ranks up to three games by default (a club setting), best first, and may mark
  other games OK or "Not for me". A ballot marks each game once and uses only games still offered. A ballot may
  rank nothing.
- **Voting only collects ballots.** Nothing is scored or chosen while voting is open or when it closes.
- **A host's picks default to their own nominations**, preferred game first, until they change them. A night
  brought in by the club import counts only the ballots cast on the sheet; no default is added.
- **Every reorder has buttons.** Picks are reordered with ↑ and ↓ and removed with ✕; there is no drag grip, and
  they save as you go. (FR-016; Constitution XII.)
- **Teach answers are optional.** For each pick a voter may say "I need a teach" or "I know it". It is always the voter's own choice.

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
- **Tables stay a draft until published.** Members see nothing until the organiser publishes. Later changes stay a
  draft until published again.
- **Who is told.** The first publish tells everyone seated. A later publish tells only the people whose table or
  game changed.
- **Building again never replaces the tables.** Once there are tables, a strategy's new draft is kept to compare,
  and the tables change only when the organiser uses it. Every build is kept in History and can be restored.

## Table building strategies

- **A night builds with the strategy it opened with**, fixed then from its own, its series' or the club's default;
  with none, or one the club no longer offers, By hand. A later change to the club's default reaches only nights
  opened after it. Its policies, and the rule data each kept draft was built with, are kept the same way.
- **By hand** (the default) proposes nothing: the organiser ticks the games that run and seats people.
- **Points** show under every strategy: 3 for a 1st choice, 2 for a 2nd, 1 for a 3rd, 0.5 for OK and 0 otherwise
  by default. The club sets the points per rank and the organiser can change them for a night. Points are a view;
  they choose no game.
- **Borda** runs the best-scored games that can reach their minimum players, then seats people in rounds: 1st
  choices, then 2nd, then 3rd, then OK, in the order they registered. People who did not vote stay unseated. The
  same ballots always give the same tables.
- **STV** treats each host's offer as its own table whose quota is its seat limit. Each person backs their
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
| Newcomers off heavy games | Hard | A newcomer is not seated at a game at or above the weight limit (BGG weight, default 3.0) unless they ranked it. A game with no weight is not blocked |
| Newcomers at teaching tables | Soft | Prefers a newcomer at a table whose host is willing to teach, unless the newcomer answered for that game |
| Players who need a teach at teaching tables | Soft | Prefers someone who said "Needs a teach" for a game at a table of that game whose host is willing to teach |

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
- **A host's table teach switch** decides whether the teaching policies apply at their own table.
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
- **Picks are open.** Everyone with the club link sees who picked what.
- **Teach answers are private.** Only the voter and organisers see them. A host sees how many voters need a teach
  for their games, with no names.
- **Keep-apart pairs are for organisers only.** Anyone else sees a neutral reason that names no one. Audit entries
  about pairs are restricted.
- **A visitor sees no nights**, only the next night's date on Home.
- **Sign-in and email.** An account is known by its sign-in identity (provider and subject), never by email.
  Emails go only to the member's notifications email, which they can change or clear; with none, they get no
  emails. Email addresses are hidden in audit entries. Assistant tokens carry no email.
- **Stats.** Top hosts lists five only. "Played with most" is in a member's own stats and returned only to them. No
  stat lists who sat apart.
- **The Collection** is for club members.

## Audit

- Every auditable change records who, when, what and how (signed in, the club link, for someone else, or the app).
- Joining, leaving and being taken off a night's Reserves List are recorded (`ReservesChanged`). A reserve who gets a
  place is recorded once, as registered: by the app when they move up, or by the organiser who signed them up.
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
  time.
