# Product rules

The rules the app enforces. The principles they serve are in the
[constitution](../../.specify/memory/constitution.md). Words are used as in the [lexicon](lexicon.md).

## Taking part

- **No account needed.** Any member can sign up, host, pick games and see the tables from the club link, by typing or
  picking a name. An account only protects a person's own entries. (Constitution I.)
- **The club link makes you a member.** Anyone who uses it is a member of the club, with or without an account. It is the
  only way to become one.
- **An account alone gives nothing.** Someone who signs in and has never used the club link is not a member. They see only
  that they are not a member, and the API refuses them with `members-only` (403).
- **One name each.** A new name that someone in the club already uses is refused; the person is asked to add an
  initial or a nickname.
- **Signing up.** Sign-up is not a phase: people sign up while the host call or voting is open, and still can after voting
  closes. A late sign-up comes with no picks: the organiser seats them, or they take a spare seat themselves when it is
  their turn.
- **Organisers can act for anyone.** An organiser can sign a member up or off, set their picks and nominate for them at
  any time. These changes are marked as made for someone else in the audit trail. (Constitution III.)

### The attendee limit

- **No limit unless the club sets one.** A night whose attendee limit is reached is full.
- **While a night is full, or anyone is on its waiting list, only an organiser can sign anyone up.** Anyone else is
  refused: `night-full` while it is full; when it has room, `already-waiting` for someone on the list and
  `people-waiting` for anyone else. Once the list is empty, anyone may take a free place.
- **An organiser is never refused for want of a place.** They can add anyone past the limit or ahead of the list,
  nominate a game themself, and nominate for a member.
- **Lowering the limit keeps everyone already in.**
- **Hosts count towards the limit like everyone else.** Someone who isn't coming can't nominate a game while a sign-up
  of theirs would be refused for want of a place: the nomination gets the same refusal and nothing is saved (no
  nomination, no sign-up, no new game). Someone already coming nominates as usual. If the last place goes between a
  nomination and the sign-up it leads to, the nomination is taken back.

### The waiting list

- **Who may join.** Any member, for themself only (`PUT /api/nights/{nightId}/wait`, with the optional `link`, the club link;
  `wait_for_place`). Someone neither signed in nor known by name gets 401 `sign-in-or-name-required`.
- **When joining is refused,** in this order: `night-not-found`, `night-not-open`, `already-registered`,
  `already-waiting`, and `night-has-room` when the night has room and nobody is waiting.
- **Free places go to the list in order.** While the host call or voting is open, a place that frees up, or that a raised
  or removed limit adds, goes at once to the first on the list. They are told by email and in the browser, as they
  chose on Notifications.
- **At any other time the list keeps its order and a free place is kept for it.** When the host call or voting opens or
  reopens, by hand or on schedule, the first on the list get the free places at once. The same happens when a skipped
  date is put back while either is open.

### Withdrawing

- **Withdrawing removes a person's choices for that night,** by any route: ranks, OK marks, "Not for me" marks and any
  game.
- **A host can't withdraw themself.** Someone with a game nominated on the night, an organiser included, is refused (409
  `hosting`). They withdraw their games first, or ask an organiser; once offering closes, the screens say only to ask an
  organiser. An organiser can always withdraw someone else who is hosting.
- **A withdrawn host's games stay offered** until they are withdrawn. While the host isn't coming, those games don't
  stand in as the host's choices or score.
- **Someone on the waiting list who withdraws leaves it,** and the others keep their order.

## Phases

Every night, in every selection mode, runs the same four steps. Screens have their own words for them:

| Step | On screens | Run by |
| --- | --- | --- |
| Host call | Offering games | Selection, as a phase |
| Voting | Picking games | Selection, as a phase |
| Table building | Building tables | Seating |
| Published tables | Tables out | Seating |

A selection mode declares one phase for each purpose, in that order: the host call, then voting. A phase's id is the
mode's own, so a rule or a screen finds a phase by its purpose. A phase operation takes a name in the night's list, in any
case, or the phase's position in that list ("0", "1"); anything else is refused with `phase-not-found`.

- **Phases open and close on the phase schedule, or by hand.** The schedule is required. The club's starts as:

  | What | When |
  | --- | --- |
  | Host call opens | 13 days before the night, at 09:00 |
  | Host call closes and voting opens | 5 days before, at 20:00 |
  | Voting closes | The day before, at 20:00 |
  | Tables out by | 17:00 on the day |

  Each time comes after the one before (else `phase-schedule-out-of-order`), and a night's tables out by is no later than
  its start. The club sets the schedule once (Club settings). It is not checked against a night's start: a night that
  starts before the club's tables out by time gets its start time instead. An organiser can change one night's times that
  are still to come (Night control).
- **A closing time that has already passed** when a night is made or moved is not applied: the phase stays open until an
  organiser closes it or gives it a time.
- **"Tables out by"** is a time shown to members. If tables are not published by then, organisers get a reminder, once,
  and once more if the time is changed and passes again. It closes nothing.
- **By hand,** an organiser can close the current phase now (Organise, which asks first) and reopen a closed one (Night
  control). A new close must be in the future and after the phase opens. A phase reopened with no new close stays open
  until an organiser closes it. A phase can be opened early through the
  assistant (`open_phase`).
- **Closing a phase early opens the next one at once,** ahead of its schedule: closing the host call opens voting.
- **Closing a phase that has not opened** opens and closes it at once.
- **People are told once when a phase opens.** A close is not announced, nor is a reopening.
- **"Closes soon" reminders.** The host call's close and voting's may each carry up to three reminders, each a number of
  minutes before the close. None is sent unless set, and only voting's send a message.
  - Each is at a different time, after its own phase opens and before that phase closes, however long before the close
    that is. A club schedule that breaks this is refused (`reminders-invalid`).
  - If a night's times change so that a reminder would come when its phase opens or before, it isn't sent, and the others
    keep their numbers.
  - Each is sent once, and reminders that fall due together go as one. One that is late because the site was down is still
    sent. Moving the close clears what was sent.
  - The club's reminders are for nights set up afterwards. Club settings sets voting's; the API and the assistant set
    both.
- **Tables are built after voting.** Until voting has closed, building and publishing are refused with `voting-open`.
- **Publishing locks the night's phases.** Voting has closed by then; a host call that was reopened and is still open
  closes too. After that, changes to phases and times are refused with `tables-published`.
- **Phase changes are audited,** whether an organiser makes them, publishing closes a phase or the schedule does it. A
  scheduled change has who "The schedule" and how "Automatic".
- **Series open their own nights.** The next night of an active series opens when its host call is due, even while an
  earlier night is open. Running the minute worker twice opens nothing more.

## Hosting and nominations

- **Any member can host,** with or without an account, while the host call is open. An organiser can add a nomination at
  any time.
- **Nominating signs the host up** for that night, if it has a place for them.
- **Up to three games per host** by default (a club setting). A host may mark one as preferred; until they do, none is.
- **Player range.** A nomination starts with BGG's player range; the host can set their own, not limited by BGG's. After
  voting closes only an organiser can change a nomination's players or expansions.
- **Games not on BGG** can be nominated: the host gives a name, players and playing time. The game is kept for anyone to
  nominate again.
- **An add-on can't be nominated as a game,** however it is chosen. A host can add an expansion to a game they
  nominated. The club import still brings in the nominations its file holds.
- **A tutorial link.** A host, or an organiser for them, can give a game a tutorial link, which must start with
  `https://` and shows with the game. It is all the app asks about teaching: whether a host teaches is between them and
  their table, and changes no picks, seats or times.
- **A host's games keep their numbers.** A number a host gives is from 1 to the club's most per host (else
  `nomination-number-invalid`); a merge or an import may number above it, so no game is lost. With no number, a
  nomination takes the lowest free one. Withdrawing a game or marking it preferred changes no other's number.
- **Replacing a game.** Nominating with a number already used replaces that game in one step, once every check has
  passed. Once voting has closed only an organiser can replace a game (`host-call-closed`, or `voting-closed` if the host
  call is still open).

## Voting

- **Ranked picks.** A participant ranks up to three games by default (a club setting), best first, and may mark other
  games OK or "Not for me". A ballot marks each game once, uses only games still offered, and may rank nothing.
- **Each choice keeps its place.** A 3rd choice is a 3rd, even with no 1st or 2nd, and counts as a 3rd for points,
  Borda's rounds, stats and Build tables. STV uses the order of the choices, and the place where it compares how high
  people ranked a game.
- **Emptying a place moves nothing else:** a host withdrawing a game, or a choice cleared in the whole-night
  presentation. Where My picks fills places in order, taking one out moves the later ones up only when no place was
  empty.
- **Any game or picks.** Someone coming has either any game or picks, never both; sending both is refused with
  `any-game-with-picks`. Any game adds no points and counts as having chosen. Borda and STV seat these people after
  everyone with picks, wherever there is room, but never at a game they marked "Not for me". They can fill a table that
  is short of players.
- **Voting only collects ballots.** Nothing is scored or chosen while voting is open or when it closes.
- **A host's picks default to their own nominations,** preferred game first, until they change them. A night brought in by
  the club import counts only the ballots in the file.
- **Every reorder has buttons.** Where My picks fills places in order, picks are reordered with ↑ and ↓; on any other
  night the 1st, 2nd and 3rd buttons move them. ✕ removes one. Picks save as you go. (Constitution XII.)

### Any game, how heavy

Someone on any game may also say light, medium or heavy; if they don't, they have no preference. Light and medium are
those [weight bands](lexicon.md); heavy is heavy or very heavy.

- **Where they sit.** At a table of that weight with room. If none has room, at the closest by weight; of two equally
  close, the lighter. A game with no weight comes last.
- **How closeness is measured.** From the edge of the weight they asked for, with weights rounded to one decimal as
  screens show them.
- **Where tables are still equal,** a strategy chooses as it does for anyone on any game, and Build tables names the
  first.
- **Filling a short table comes second.** They fill a table short of players only when it is of that weight, or is the
  closest with room.
- **It is a preference.** Hard placement rules and "Not for me" come first, and nobody is left without a seat because of
  it.

## Table rules every draft keeps

These hold under every table building strategy and for changes by hand.

- **A host sits at their own table.** Moving or unseating a host is refused with `host-stays`; to move them, change the
  table's host first.
- **A host runs one game.** Ticking a second game for the same host is refused with `one-game-per-host`. When a strategy
  chooses between a host's nominations, their preferred one runs if it can.
- **One seat each.** Seating a person who sits elsewhere moves them.
- **No strategy takes a table over its maximum.** An organiser can, by hand, and Checks shows it. An organiser can change
  a table's fewest and most players.
- **Only registered people are seated.** Through the assistant, seating someone not signed up signs them up in the same
  step.
- **The organiser decides how many games run.** A strategy proposes a number; the organiser sets or changes it (at least
  one).
- **A table limit caps games, never players.** Where the night has a table limit, no more games run than that, and asking
  for more is refused with `table-limit`. With none, any number can run.
- **Two hosts may bring the same game** as two tables.
- **Publishing warns and never blocks.** Anyone left unseated, or a table below its minimum, is a warning. Publishing is
  refused only before voting has closed (`voting-open`) and with no tables at all (`no-tables`).
- **Tables stay a draft until published.** Members see nothing until the organiser publishes, and the organiser's later
  changes stay a draft until published again. A spare seat someone takes or leaves themself shows at once.
- **Who is told.** The first publish tells everyone seated. A later publish tells only the people it seats and those
  whose table or game changed. Every publish also tells the people it leaves without a seat that an organiser is sorting
  it out, each once, and again only if they have had a seat since and lost it.
- **People can take a spare seat themselves** once tables are out and an organiser has opened the spare seats
  ([how it works](seating/behaviour.md#spare-seats)).
  - The organiser either lets the people going first choose, or seats them, and then opens the rest to everyone, first
    come first served. Going first are the people with no seat, and those who aren't hosting, made picks and have none of
    them running.
  - A host stays at their own table, no table goes over its maximum, and keep-apart pairs are never seated together this
    way; no other policy stops anyone.
  - The spare seats close when the night starts, or when an organiser closes them.
- **Building again never replaces the tables.** Once there are tables, a strategy's new draft is kept to compare, and the
  tables change only when the organiser uses it. Every build is kept in History and can be restored.

## Table building strategies

- **A night builds with the strategy it opened with,** fixed then from its own, its series' or the club's default; with
  none, or one the club doesn't offer, By hand. A later change to the club's default reaches only nights opened after it.
  The night's policies, and the rule data each kept draft was built with, are kept the same way.
- **Points** show under every strategy: 3 for a 1st choice, 2 for a 2nd, 1 for a 3rd, 0.5 for OK and 0 otherwise by
  default. The club sets the points per rank and the organiser can change them for a night. Points are a view; they choose
  no game.
- **By hand** (the default) proposes nothing: the organiser ticks the games that run and seats people.
- **Borda** runs the best-scored games that can reach their minimum players, then seats people in rounds: 1st choices,
  then 2nd, then 3rd, then OK, in the order they registered. People who did not vote, and are not on any game, stay
  unseated. The same ballots always give the same tables.
- **STV** treats each nomination as its own table, whose quota is the seats left once its host has one. Each person backs
  their highest-ranked game still running; a full table keeps those who ranked it higher and passes the rest on as whole
  people; when no table fills, the weakest drops out. OK marks count as an equal last choice. Ties go to a seeded draw recorded in the audit
  trail, so the same ballots give the same tables. A night that allows three ranks or fewer gets a warning, not a refusal.

Each strategy's steps are in its README under `src/Seating/TableBuilding/`.

## Placement rules (Policies)

Rules about where a person may or should sit, applied on top of whichever strategy runs.

| Rule | Kind | What it does |
| --- | --- | --- |
| Keep-apart pairs | Hard | Two people organisers have paired are not seated at the same table; blocked when the other person sits at or hosts the table |
| Newcomers off heavy games | Soft | Avoids seating a newcomer at a game at or above the weight limit (BGG weight, default 3.0) unless they ranked it, or are on any game and said heavy. A game with no weight is not avoided |
| Prefer tables of at least N | Soft | Off unless the club turns it on. Prefers tables of at least N people, the host counted once. The club sets N, a whole number of 2 or more, 4 until it does; a series or a night can set its own |

- **Hard and soft.** A hard rule keeps a strategy from a seat: Borda tries the person's next choice; under STV the person
  cannot stay at that game. A soft rule prefers a seat (`Prefer`) or is against it (`Avoid`); each counts by the
  rule's place in the order, for the seat or against it. Neither keeps anyone from a seat. STV follows soft rules when it
  seats someone at a game they marked OK.
- **The organiser can always override.** By hand, an organiser can seat anyone anywhere. The seat keeps its warning and
  the audit trail names the rule.
- **A rule never moves a host** from their own game.
- **Three levels.** The club has a standing list. A series can have its own, or follows the club's. A night can have its
  own, or follows its series' or the club's, and can go back to it. A series or night turns policies on or off and changes
  their settings; the order is the club's.
- **What could not be satisfied is listed** on the draft, with the rule and its reason.
- **A pair needs two different people,** and the same pair is not listed twice.

### Who is a newcomer

- An organiser can mark anyone new or not new at any time. Someone marked not new is never flagged.
- Otherwise a person counts as new for a night when they are within their first N nights registered (a club setting,
  default 3).
- An organiser is never flagged automatically.
- The flag only feeds placement rules. It never stops a person signing up, voting, hosting or playing.

## Roles

- **Organisers need an account.** A name-only member cannot be made an organiser.
- **The club never has no organiser,** and once it has two it keeps at least two. Stepping down is refused otherwise.
- **There is always at least one system admin,** and only a member with an account can be one.
- **The first organiser** is whoever opens the one-time setup link; they are also the first system admin. The link is
  refused once the club is set up.
- **A member changes their own name, usernames and notification choices.** Organisers cannot open or change another
  member's settings.
- **Role changes take effect on the person's next request** and are in the audit trail.

## Privacy and visibility

(Constitution VIII.)

- **Your name.** People show everywhere by their "Your name", exactly as they typed it, so it can be a first name or a
  nickname. It is unique in the club.
- **Who has an account.** A padlock after a name shows every member that the person has an account.
- **Picks are open.** Every member sees who picked what.
- **Keep-apart pairs are for organisers only.** Anyone else sees a neutral reason that names no one. Audit entries about
  pairs are restricted.
- **A visitor sees no nights;** one who is not signed in sees only the current night's date on Home.
- **Sign-in and email.** An account is known by its sign-in identity (provider and subject), never by email. Emails go
  only to the member's notifications email, which they can change or clear; with none, they get no emails. Email addresses
  are hidden in audit entries. Assistant tokens carry no email.
- **Stats.** Top hosts lists five only. "Played with most" is in a member's own stats and returned only to them. No stat
  lists who sat apart.
- **The Collection, and who wants to play what,** are for members.

## Audit

- Every auditable change records who, when, what and how, its channel (signed in, the club link, for someone else, an
  import, or the app).
- An entry's kind is one of five, or none. A change made through the club link is `ClubLink`; otherwise one made for
  someone else is `ForSomeoneElse`; otherwise it is `PhaseChange`, `OrganiserOverride` or `SettingsChange` as its event
  says, or none ([which changes have which](membership/behaviour.md#audit-trail)).
- Joining a night's waiting list (`Joined`, with no reason) and leaving it (`Left`, with the reason `Stopped` or
  `TakenOff`) are recorded (`WaitingListChanged`). Someone who gets a place (the reason `GotPlace`) is recorded only as
  registered: by the app, or by the organiser who signed them up.
- The audit trail is for organisers, newest first, a page at a time, filtered by night, person, kind and dates.
  `get_audit_log` and `GET /api/audit` also take the [paging contract](lexicon.md#screens): `search`, `filter` (a kind),
  `page` and `pageSize`, which is 50 when left out.
- Import, export, backup, restore, system admin and email setup changes are audited. The mail password is never recorded.

## Data safety

- **Import only adds.** It never changes or removes what the site holds; the same file twice adds nothing. It never applies
  the file's club settings. A dry run comes first.
- **Restore is confirmed by typing the club's name,** takes a backup of the site as it is first, and pauses every save
  while it runs. A failed restore puts the site back as it was.
- **The newest backup is never removed** by the retention period.
- **Every night can run on paper.** Registrations and tables export as CSV and print. (Constitution IV.)
- **BGG is never called on a page load.** Game details are loaded in the background, one caller at a time, once for each
  game, and kept permanently.
