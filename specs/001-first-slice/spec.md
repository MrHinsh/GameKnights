# Feature Specification: First Slice — Run the Weekly Game Night Without the Sheet

**Feature Branch**: `001-first-slice`

**Created**: 2026-12-07

**Status**: Draft

**Input**: User description: "First slice of the Board Game Night App, as defined in docs/design.md
under 'Product goal and first release' → 'First slice (proposed)': club link (register and vote
without an account, and join by it) and email-code sign-in; game nights from one or more series and one-off nights; nominate with BGG
lookup; rank games; organiser chooses Borda or STV scoring; organiser screen with vote scores, the
unseated list, manual drag-and-drop seating and publish; the tables on the club link for WhatsApp; email
reminders and a ready-to-paste WhatsApp reminder carrying the club link; CSV and printable export of
registrations and tables." (The input as first given, on 2026-12-07; "Borda or STV scoring" and
"vote scores" were replaced on 2026-12-09 by table building By hand or with Borda, with each game's
points and Voters by game on the Build tables screen. See the Goal below and the Clarifications.)

**Source of requirements**: `docs/design.md` (primary). Where this spec and the design doc differ,
the design doc wins and this spec is corrected.

**Reading the current baseline (reconciled 2026-12-11)**: the latest explicitly approved decision
supersedes earlier wording on the same subject. Historical sessions and dated implementation
notes are evidence, not competing requirements. See [reconciliation.md](reconciliation.md) for
the current decisions, remaining questions and validation checklist. Approval, implementation
and deployed acceptance are separate states; no task tick or design approval waives SC-008.

**Goal**: SSBG runs its whole weekly cycle (nominate, vote, build tables, publish) in the app, beside
the sheet, so the sheet can later be retired. Every stage and table building choice in docs/design.md
is a strategy of an extension point, chosen per game night from settings, never a fixed code path.
This slice builds the seams for every extension point and the strategies Democracy needs (Open host
call, named Volunteer until 2026-12-10, host picks, ranked choice, table building By hand, with Borda and with STV (STV moved into this slice on
2026-12-09), and the placement rules
Keep-apart pairs, Newcomers off heavy games and Newcomers at teaching tables);
the Fairness placement rule,
Sortition's strategies, curated offering and the reserve list are feature 002 and show as
unavailable until then.

## Clarifications

### Session 2026-12-07

- Q: Should a host run at most one game on a night, even if two of their nominations score well
  enough? → A: Yes. A host runs at most one game; their preferred game wins a tie between their
  own nominations.
- Q: Under Borda, should a game marked OK score 0.5 points? → A: Only games explicitly ticked OK
  score 0.5; unmarked games score 0. Beyond the ballot, the backup is the person's want-to-play
  list, and the organiser has the final say.
- Q: How are two people with the same name told apart on the club link? → A: A new name that
  matches an existing one must add an initial or nickname; the name list shows these.
- Q: Under STV, how many votes does a game need to run? → A: Each game's own minimum player
  count (the host's minimum, or BGG's if the host set none). *Superseded 2026-12-09: the quota is
  the game's maximum players; see Session 2026-12-09 (table building).*
- Q: How long should the organiser have to undo publishing? → A: No timed undo window. Tables stay
  a draft until the organiser explicitly clicks "Publish"; notifications go out on that click.
  Later changes need another explicit "Publish", which notifies only people whose seat changed.

### Session 2026-12-09 (from the design review)

- Q: How should people choose games on the game night page? → A: By person and by game, with the
  host shown. People may pick a game for who else is playing it or who hosts it, so each game keeps
  the names of who picked it.
- Q: What must each offered game show? → A: Name, image, BGG link, complexity, number of players
  and rating, with BGG mechanisms and description on hover.
- Q: Do hosts vote? → A: Yes. A host's picks default to their own nominations, in their order, until
  they change them.
- Q: Do a host's default picks count towards scores before the host confirms or changes them? → A:
  Yes. Default picks are the host's ballot and count like any other.
- Q: Can people narrow the offered games? → A: Yes: by complexity, host and BGG mechanisms, choosing
  several of each.
- Q: How does a club get its own colours and logo in a public app other clubs also deploy? → A: Every
  page shares one layout and reads its colours and fonts from theme roles. The first slice ships two
  fixed themes, neutral and SSBG, and an organiser chooses one in the app.

### Session 2026-12-09 (table building)

These answers replace vote scoring with table building. They supersede the 2026-12-07 answer on the
STV quota; the earlier entries stay above as history.

- Q: What do extension points hold? → A: Strategies. "Policy" and "option" are no longer used for
  them.
- Q: Do the four stages change? → A: No: host selection, game offering, participant choice, and
  stage 4, now called Table building (it was Seating). The module keeps the name Seating.
- Q: When are votes scored? → A: Never at voting time. Voting only collects ballots; they are
  assessed later, at table building. Ballots may later be for hosts as well as games.
- Q: Who decides the games that run? → A: Table building, together with the seats, so players end
  up at tables their own votes earned. Seating owns the games that run; Selection publishes no
  chosen games.
- Q: Which table building strategies are there? → A: By hand (the organiser picks the games and
  seats everyone; any ballot or none), Borda and STV (stack-ranked ballots only) and Players claim
  seats (no ballot). Later: Take turns and the Optimiser. By hand replaces the idea of a "Manual"
  vote scoring.
- Q: Are the ballot type and table building one choice? → A: No. A ballot type only rules out the
  strategies that need a different ballot; stack-ranked voting with By hand is valid.
- Q: Under STV, how many votes does a game need? → A: Its seat limit: the quota is the game's
  maximum players. The count works from the top: first choices are counted; a game reaching its
  limit is set and its surplus transfers; only when no game reaches its limit is the weakest
  dropped; it stops when the games left fit the tables and each has its minimum. *Stop rule
  superseded 2026-12-09: it stops at the number of games to run; see Session 2026-12-09 (capacity
  and the number of games).*
- Q: How does an STV surplus move? → A: As whole people. The host stays; those who ranked the game
  higher stay (voters who reached it by a transfer move first); those with no other open choice
  stay; remaining ties go to a seeded draw that is logged.
- Q: What does an STV ballot hold? → A: Only the games the voter wants, in order: no forced full
  ranking and no OK or no marks. A voter with no listed game left goes on the unseated list for the
  organiser. The OK and no marks are hidden only on nights that start as STV; every other night
  keeps them, so Borda's 0.5 for OK and the sheet match stand.
- Q: What do 4th and lower ranks score under Borda? → A: 0.
- Q: How does Borda seat people? → A: In rounds: hosts at their own game, then everyone's first
  choice where seats remain, then second, then third, then games marked OK.
- Q: Which strategies are in this slice? → A: By hand and Borda. STV and Players claim seats are
  feature 002. *Superseded later on 2026-12-09: STV is in this slice, built and offered; only
  Players claim seats is feature 002. See Session 2026-12-09 (STV in slice 1, Maybe, For sale).*
- Q: Is a night tied to one strategy? → A: No. A night offers several strategies with one as its
  default. The organiser can run any that the collected ballots allow, run more than one, compare
  the drafts and adopt one. A night can switch to STV once voting has closed only if its collected ballots have no
  OK marks (the earlier ignore-OK rule is superseded by approved T254, 2026-12-11). Every strategy produces a draft the organiser adjusts and publishes.
- Q: Can the organiser see table building methods the night does not offer? → A: Yes (decided by
  Martin 2026-12-11). On Build tables the organiser can preview every table building method built
  in this slice (By hand, Borda, STV), not only the ones the night offers or its default, "otherwise
  they will not know they exist or what they are". Each preview shows the method's name, its
  one-sentence "How it works" (T118) and the draft seating it would produce from this night's
  ballots. A method the ballots don't allow shows why instead of a draft; for example STV on a night
  where OK marks were still collected before voting closed. Previewing changes nothing until the
  organiser uses a draft ("Use this seating"). The organiser may use any built method, offered or not, provided the
  ballots allow it ("switching at table sort time is their prerogative"); the switch is audited.
  The night's default is only where it starts. Also decided 2026-12-11: "A table sorter should be
  able to apply any method, clear it, or apply and then do some manual sifting. It should warn for
  the non-pairs and other policies." Applying a method fills the board with its draft; Clear
  returns to an empty board with everyone unseated, asking first if seats were changed by hand;
  after applying, the organiser moves people between tables and the board notes the method and the
  number of changes by hand. Warnings update live as people move and never block: a keep-apart
  pair at one table, a newcomer at a heavy game or a table with no teacher, "needs a teach" at a
  table without one, over a game's seat limit, and anyone unseated. Each shows on its table and in
  a summary that lists them and jumps to each; only organisers see keep-apart warnings. Publishing
  with warnings is allowed after the list is shown. Task T254.
- Q: How are changes on Build tables undone, and what do the warnings block? → A: (decided by
  Martin 2026-12-11) An "Undo" snackbar shows for about 10 seconds after every use of a method,
  Clear and move, with several steps of history; on a phone, back and swipe-back also undo the last
  board change while on Build tables. Clear keeps its confirmation as well: "both". "Not seated"
  only warns and never blocks publishing.
- Q: Which device is Build tables designed for first? → A: Desktop (decided by Martin 2026-12-11):
  "Most of the time the organiser is going to do it on a computer before the event. But it may be at
  the event." Desktop board 16 is the primary design, with the method panel and its comparison on
  screen, drag and drop plus "Move to…", keyboard shortcuts (Ctrl+Z to undo) and hover to reveal
  keep-apart names; phone board 16b is a capable fallback for last-minute changes at the venue, with
  the method controls behind "Change method".
- Q: Are suggestions counted as problems? → A: No (approved by Martin 2026-12-11, with boards 16 and
  16b as drawn). Suggestions (a
  newcomer at a heavy game or a table with no teacher, "needs a teach" at a table without one) are
  shown while building, with a mark on the table and in a collapsed list, but are not counted in the
  problems badge; problems are a keep-apart pair, over the seat limit and not seated.
- Q: Do methods the night didn't offer stay visible? → A: Yes (approved by Martin 2026-12-11, with
  boards 16 and 16b as drawn): the picker shows all three built methods (By hand, Points (Borda), Runoff (STV)) with the
  night's default marked "tonight's default"; one the votes don't allow is greyed out with the
  reason.
- Q: Is STV restricted when voters have few ranks? → A: No. When STV is chosen or run on a night
  whose maximum ranks is 3 or fewer, the organiser is warned that STV will likely leave many people
  unseated and is pointed to raising the limit.
- Q: What must the Build tables screen show under every strategy? → A: Voters by game: open a game
  and see everyone who voted for it, as organisers do on the sheet today.
- Q: Is there a separate extension point for views of the votes? → A: No. Borda shows its points
  table and STV its rounds; Voters by game is on the shared screen. *Points superseded
  2026-12-09: each game's points are on the shared screen under every strategy; see Session
  2026-12-09 (organiser's answers).*
- Q: Are Elected hosts in the first release? → A: No. When built, the Electoral College preset
  counts host ballots before table building, the one accepted exception.
- Q: How many games does a host offer? → A: Under Sortition (feature 002, not in this slice)
  exactly 1, because they host one table; under Democracy up to X, a setting.
- Q: Which strategies does Democracy offer, and which is the default? → A: Borda is the default, with
  By hand and STV also offered (STV once feature 002 builds it; STV came into this slice later
  that day). *Superseded later on 2026-12-09:
  By hand is the default; see Session 2026-12-09 (organiser's answers).*
- Q: Under Players claim seats (feature 002, not in this slice), what happens to anyone unclaimed at the cut-off? → A: They go on the
  organiser's unseated list (By hand is the default strategy for them).
- Q: How is a table building run audited? → A: Seating publishes TablesBuilt with the strategy, the
  seed of any draw and the actor, and it is written to the audit trail.
- Q: How does STV count two hosts who bring the same game? → A: Each host's offer is its own table,
  with its own quota.
- Q: Where do participants who don't vote go? → A: Under Borda they are placed last, by their ranking
  algorithm. Under STV and By hand they go on the unseated list for the organiser.
- Still open: how STV's count applies keep-apart pairs, the newcomer rule, sit-with requests and
  recent fairness. Until that is decided the organiser adjusts the draft. *Decided later on
  2026-12-09: they are placement rules, applied on top of every strategy; see Session 2026-12-09
  (placement rules and teaching).*

### Session 2026-12-09 (capacity and the number of games)

These answers supersede the capacity default (tables × average table size), FR-011's refusal at
capacity, and every limit that tied the number of games to hosts or tables; the earlier entries stay
above as history.

- Q: Does a game night have a capacity? → A: Not by default. Capacity is unlimited unless the club
  sets a limit (other groups may need one). When no limit is set, a registration is never refused.
- Q: What happens at a limit the club has set? → A: In this slice the registration is refused with a
  clear message; the reserve list arrives in feature 002.
- Q: Who decides how many games run? → A: The organiser. A strategy (Borda, STV) proposes a number
  in its draft; the organiser sets or changes it on the Build tables screen and builds again.
  Neither the number of hosts nor the venue's number of tables fixes it; the venue's tables are
  shown as a guide. *Corrected later on 2026-12-09: a club may set a table limit, which caps the
  number of games; see Session 2026-12-09 (corrections and last answers).*
- Q: Must tables be full? → A: No. Games need not run at full capacity; a table below its minimum
  stays a warning, not a block.
- Q: How many games does a strategy propose, and what is STV's quota? → A (2026-12-09): The
  organiser selects the number of games; the default proposed is participants divided by the club's
  average table size, rounded up. STV's quota for a game is the maximum players its host selected
  for it (BGG's if the host set none).

### Session 2026-12-09 (organiser's answers)

These answers supersede Democracy's Borda default, the points table as Borda's own view, and the
"nothing is scored" wording wherever it meant that no points are shown; the earlier entries stay
above as history.

- Q: How many tables can a night have? → A: As many as the club likes. The venue's tables are a
  guide, not a limit. *Corrected later on 2026-12-09: a club may set a table limit; see Session
  2026-12-09 (corrections and last answers).*
- Q: Are the sheet's Vote Stats values confirmed? → A: Yes, for SSBG: 3, 2 and 1 points for 1st, 2nd
  and 3rd choice and 0.5 for each comment that mentions a game. They are this club's settings;
  other clubs may differ.
- Q: What do organisers look at while seating? → A: Everything: the points and who voted. The Build
  tables screen always shows each offered game's points and its voters (Voters by game), whatever
  strategy is chosen, By hand included. The points are a view of the ballots; they choose no game
  and seat nobody.
- Q: Is a free-text comment needed? → A: No. Special arrangements are made by private message to the
  organiser, outside the app. OK marks stay.
- Q: Which is Democracy's default table building strategy? → A: By hand, with Borda and STV offered
  (STV is built in this slice, decided later on 2026-12-09). This replaces the earlier answer that Borda is the default.
- Q: Must hosts vote for their own games? → A: No. They mostly do, so a host's ballot defaults to
  their own games, and they can then choose others.
- Q: Can hosts see scores? → A: Yes: a host can see the points for their own games.
- Q: When do two hosts bring the same game? → A: Normally only at the organiser's request. Beside a
  game with more voters than it can seat, the Build tables screen lists the other members who own
  it, from the club library, so the organiser can ask one to host another table. The library is a
  later feature, so the list arrives with it.
- Still open: whether a host without an account may nominate, or an organiser nominate for them
  (*decided yes, 2026-12-09: a name-only member nominates through the link, and an organiser can
  nominate for them*); whether the tutorial list and the newcomer flag are needed in this slice; and the exact close
  times for nominations, voting and registration. *All three answered later on 2026-12-09; see the
  next session.*

### Session 2026-12-09 (corrections and last answers)

These answers correct "the venue's tables are a guide, not a limit", and supersede "hosting and
nominating need an account" (User Story 3, FR-012) and the fixed Tuesday and Wednesday deadlines as
defaults; the earlier entries stay above as history.

- Q: Can a club limit its tables? → A: Yes. A club may set a table limit (for example 10 tables);
  with none it runs as many as it likes. A table limit caps the number of games that run, never the
  players per game: one table can host a game for 6 or more, so it is not a seat limit.
- Q: Who sets the points per rank? → A: The club sets them as defaults, and the organiser can
  customise them for a night. They are night-level settings, snapshotted with the night.
- Q: Do hosts need accounts? → A: No. A name-only member can offer to host and nominate through the
  club link, and an organiser can nominate for them.
- Q: What does a person without an account see of features that need one? → A: The feature is still
  shown, but locked and marked "Login required".
- Q: What can a person do from the link? → A: Everything an attendee does. The club link is the full
  attendee system: it shows every upcoming game night, of every series and
  one-offs, and the person can register for any, offer to host and nominate for any, and vote on any
  whose voting is open, with no account. Their name is entered or picked once and remembered in
  their browser. The club link is also the invite link and needs no sign-in: the person enters or picks their name and joins as
  a name-only member; signing in is optional and only protects their own entries.
- Q: What does the bare site address show? → A: The link is the key. A browser that came through the
  club's link keeps a first-party cookie (protected, about a year, renewed on each visit, bound to
  the link's current version) and gets straight in from the home page on later visits; resetting the
  link ends that. A browser with neither the cookie nor a link, and not signed in, sees
  the club and a plain message to get the link from an organiser, plus "Sign in", and no game
  nights or actions. "Not you? Forget me on this device" clears the cookie.
- Q: Are tutorials and the newcomer flag in this slice? → A: Yes: a game tutorial link per table, and
  the newcomer flag.
- Q: How much help does the app give? → A: Help is provided throughout. Assume participants have no
  technical skills: every screen has plain-language help in the app.
- Q: Can an organiser change a member's settings? → A: Yes, any member's, signed-in members
  included, to help them. Each change is audited (principle III). (Reversed 2026-12-10, plan NM-35:
  an organiser cannot open or change another member's settings (FR-027a); removed in T243.)
- Q: When do nominations, voting and registration close? → A: When the organiser decides, or on an
  automatic schedule; each series and night chooses. SSBG's organiser decides: manual close is the
  default, and a scheduled close is a setting. No close time is hard-coded.
- Q: How many links does the club share? → A: One. "There is one link that is used unless reset that
  grants access to everything not requiring a login." It replaces "the organisers post a link for each
  game night in the club's WhatsApp group": the club link stays the same until an organiser resets it,
  and resetting it stops the old link and every cookie bound to it. It is also the invite link, and
  the published tables are seen through it. There is no closing it.

### Session 2026-12-09 (placement rules and teaching)

These answers settle the question left open under Session 2026-12-09 (table building), replace the
person rules each strategy kept (FR-022b's Borda rule among them) and move the newcomer weight limit
out of the club settings; the earlier entries stay above as history.

- Q: Where do rules about who may or should sit where live? → A: In a new extension point,
  Placement rules, owned by Seating. They are applied on top of whichever table building strategy
  runs (By hand, Borda, STV, Players claim seats), so no strategy has its own copy.
- Q: What is a placement rule? → A: A strategy in `Seating/PlacementRules/<Name>/` with its own
  settings, help text and organiser admin page. It declares its kind, hard (must not be broken) or
  soft (a preference), and one check: would seating this person at this table break or favour the
  rule? The answer is allow, block or prefer, with a plain-language reason. It owns its own data,
  such as the keep-apart list.
- Q: Who chooses which rules apply? → A: The organiser, not the club's members. In the organiser's
  admin section an organiser turns each rule on or off and orders them; a night may override that
  list.
- Q: Can a rule stop an organiser? → A: No. The organiser can always override any rule, hard ones
  included, on any seat.
- Q: How does each strategy use the rules? → A: By hand: a hard rule is a warning on the seat that
  the organiser may override, a soft rule a hint. Borda: a hard rule means the seat is skipped and
  the person tries their next choice; soft rules order who gets a contested seat. STV: a hard rule
  means the person cannot stay at that game and transfers to their next choice; soft rules break
  ties for who stays at a full game, in the organiser's rule order, before the seeded draw. Players
  claim seats (feature 002): a hard rule refuses the claim with the reason; a soft rule is a hint.
- Q: What happens to what a strategy cannot satisfy? → A: It is listed on the draft for the
  organiser. Table analyses may report rule breaks.
- Q: Which rules come first? → A: Keep-apart pairs (hard; an organiser admin list of pairs);
  Newcomers off heavy games (hard: a newcomer isn't seated at a game at or above the weight limit, default
  3.0, "no 3.0+", unless they ranked it; corrected 2026-12-09 from "above"); Newcomers at teaching tables (soft: prefers tables whose host chose
  "Willing to teach"); Fairness (soft: people who missed their top choices recently get priority;
  the admin page sets the weeks to look back). Later: Sit-with (soft; members request, organisers
  see) and Mixing (soft; needs play history).
- Q: Is "Newcomer" one rule? → A: No. It is separate rules, each chosen on its own by the
  organiser. "Who is a newcomer" is not a rule: it is shared data both rules read, kept in one
  place, Membership's newcomer mark.
- Q: How does the app know who is a newcomer? → A: Automatically, by attendance: a person is flagged
  for the first N game nights of their person record (default 3), and an organiser can mark or
  unmark anyone. The flag is a hint for placement rules, never a block on the person.
- Q: Can the automatic flag be wrong? → A: Yes, in one known case. Without an account, identity
  rests on the device cookie and the name, so a returning member on a new device who types their
  name afresh gets a new person record and looks new. It is right when they pick their existing
  name from the club link's name list, which matches their existing person record. A signed-in
  member is always matched to their own person record, so the false positive applies only to people
  taking part without an account. Mitigations: the name picker encourages picking an existing name;
  an organiser can unmark the newcomer or merge the duplicate person; and the flag never blocks the
  person.
- Q: Which rules are in this slice? → A (decided 2026-12-09): Keep-apart pairs and the
  newcomer flag were already in this slice, so Keep-apart pairs, Newcomers off heavy games and
  Newcomers at teaching tables are built here. Fairness follows in feature 002: it needs a few
  weeks of published tables before it has anything to go on.
- Q: How do players learn a game? → A: At SSBG today they watch a video unless the host says
  otherwise. So each nomination has a teaching choice: "Watch a video" (the default; the tutorial
  link is the video), "Willing to teach", or "Must watch a video". The labels are approved as
  written.
- Q: Is the teaching choice enforced? → A: Never. It is a suggestion, shown on the game, the vote
  screen, the game night page, the Build tables screen and the published tables on the club link
  (worded "the tables link" until the one club link, 2026-12-09). Time is not enforced
  either: at most a gentle hint (for example, a long game plus a teach may not finish), and nothing
  is blocked.

### Session 2026-12-09 (teach answers and the host switch)

These answers add to the teaching choice and the newcomer rules of the session above; nothing there
is withdrawn.

- Q: Can a voter say whether they know a game? → A: Yes. When voting, for each game they list, a
  voter can say "Needs a teach" or "Knows the game". It is optional and unanswered by default. The
  labels are to be used as written.
- Q: Who sets it? → A: The voter, always. For signed-in members the app offers data to help: how
  many times they have played the game and how long ago, from play history and, where linked, BGG
  plays (for example "played twice, last 5 years ago"), possibly with a suggestion. It never sets
  the answer for them.
- Q: What is it used for? → A: Hosts see how many of their likely players need a teach. A soft
  placement rule, Players who need a teach at teaching tables, prefers tables whose host chose
  "Willing to teach". It shows on Voters by game and the Build tables screen. It can feed the gentle
  time hint, since a teach is likely.
- Q: How does it sit with the newcomer rules? → A: A newcomer is likely to need a teach, but needing
  a teach is per game. Newcomers at teaching tables stays as the guess for a newcomer who has said
  nothing; a person's own answer for a game is what counts for that game.
- Q: Which parts are in this slice? → A: The voter's choice and its display. The play data offer
  depends on play history and BGG plays, which are later releases, so it waits for them.
- Q: What is the profile switch for hosting called, and whose is it? → A: "Volunteer as Table Host"
  (it was "Volunteer as Table Lead"). It is the opt-in to the host raffle and belongs to Sortition's
  Raffle host selection, not to every club: Raffle adds the switch to every member's profile when
  the club uses it, as a strategy adding its own member setting, and shows nothing when not chosen.
  A name-only member has no profile: an organiser can set it for them, or they opt in on the club
  link. Raffle is feature 002, so the switch is not in this slice.

### Session 2026-12-09 (history, the library and the yearly summary)

These answers are about later features. They change nothing this slice builds; they are recorded
here so the slice leaves room for them.

- Q: Is there a club-wide view of past nights? → A: Yes: club night history. Past game nights, each
  with its tables, each table's game, its host and its players. Play history covers this per
  member; this is the club's view. Play history owns the read, from the plays it builds out of
  TablesFinalised and GameNightClosed, in release 3. Proposed, for Martin to confirm: a simpler
  first form in release 1, after this slice, composed from GameNights' past nights and Seating's
  final tables, which this slice already keeps.
- Q: How is the club's game library built, and how big may it be? → A: By syncing members' BGG
  collections, with filters, and the owner or owners shown for each game. It must handle a large
  library: SSBG's holds about 2,730 games. So it is read a page at a time, search and filters run
  in the database, and sync goes through the one throttled BGG queue. It stays in release 2.
- Q: Does the app make a yearly summary? → A: Yes, for each member and for the club, in the manner
  of the "SSBG Wrapped" the organiser publishes by hand today ("SSBG Wrapped 2026" this year) and
  wants to keep publishing. It is built from club night history and play history, and is the yearly
  stats the design already planned for release 4.
- Q: Which stats does it show? → A: Not decided. When "SSBG Wrapped 2026" is released, compare it
  with what the app holds and decide. Assumed, to confirm: the organiser publishes the club's
  summary, and it can be shared into WhatsApp.

### Session 2026-12-09 (the club's look, as built)

These entries record what was built on 2026-12-09 so the spec says what the slice does; the first
one supersedes the light SSBG theme the design first described.

- Q: What does the SSBG theme look like? → A: Dark, as in the design canvas: a black page
  (#0b0b0b), white text, yellow (#fdb515) and blue (#2b8fe0) accents, and headings at weight 800.
  The club's logo takes the place of its initials in the header and shows on the home page and on
  the centred pages. The neutral theme has no logo and keeps the initials.
- Q: What does someone who is not signed in see at the bare site address? → A: A public home page:
  the club's logo in the middle, the club's name, "Sign up for game night and pick the games you'd
  like to play. No account needed.", and three steps: Find the link, Add your name, Find your
  table. The steps speak of the one club link: the organisers share it in the WhatsApp group, it
  stays the same unless they reset it, and the same link shows where you're sitting.
- Q: What does a person see when a link or sign-in can't go ahead, an address has nothing there, or
  the server fails? → A: A page in the club's layout and theme, never a bare error: a notice that
  says what happened, "Page not found", "Something went wrong" or "Sign in first", each with a way
  on.
- Q: How does a person sign in? → A: Through one address, `/sign-in`, whichever sign-in the
  deployment uses; the header and the home page link to it.

### Session 2026-12-09 (status colours, the open table, Maybe and raffle tickets)

Four decisions. The first is in this slice. The other three are recorded here so they are not lost.
None of the three is in this slice: the standing open table and raffle tickets are feature 002,
with Sortition (confirmed by Martin on 2026-12-09: Sortition, Raffle, Players claim seats and
"Volunteer as Table Host" are not in slice 1); Maybe is built after the first slice (decided 2026-12-09).

- Q: Must OK, warning and error colours be identical in every theme? → A: No. The hues stay the
  same in every theme, so their meaning does, but a dark theme may use lighter tints of them so they
  read on black. This replaces "3rd pick, warnings and errors keep fixed colours".
- Q: Can people play without a host or a chosen game? → A: Yes: a standing open table. It is a table
  with no host and no game that any registered participant can join, for drop-ins and casual play.
  It is a club or night setting, usable in any selection mode, and most relevant to Sortition and
  Players claim seats. It sits alongside the walk-in and open-seat rules.
- Q: Can a person say they might come? → A: Yes, where the club turns it on: it is an optional club
  setting, off by default (decided later on 2026-12-09). A registration becomes Going, Maybe or Can't make
  it, with the counts shown against capacity, for example "2/36 attending, 0 maybe". The details
  were not answered then; they were proposed, and Martin accepted the proposal as decided on
  2026-12-09: a Maybe does not hold a place, does not count towards
  the hosts drawn (participants divided by the average table size) and earns no raffle ticket; a
  Maybe can switch to Going at any time while places remain; and a Maybe is not seated until they
  say Going. If the club later turns the setting off, people who answered Maybe stay Maybe until
  they change it, and no new Maybe is taken. Whether a Maybe may vote or nominate before saying
  Going was left open then and closed later on 2026-12-09: people sign up to a night, so only those
  signed up (Going) vote and nominate; a Maybe does neither.
- Q: Can members see the raffle tickets? → A: Yes. Each member sees their own ticket count; the
  night page explains in plain language how hosts are drawn, from the Raffle strategy's own
  sentence; and everyone's ticket counts are shown once the draw is done. The design's promise to
  "publish the ticket counts" is now a requirement. Raffle is feature 002.

### Session 2026-12-09 (For sale)

A later feature. It changes nothing this slice builds; it is recorded here so it is not lost.

- Q: Can members sell games to each other through the app? → A: Yes: a For sale section. Everyone
  can list games they want to sell, name-only members included, through the club link. For members
  who signed in and added their BGG username, the app integrates with BGG's marketplace
  (GeekMarket): it shows or imports their listings there and links to them. There are no payments
  in the app: buyers and sellers deal directly.
- Decided 2026-12-09 (proposed first, then accepted by Martin as written): a listing holds the
  game, a price or "offers", its condition (one of five: New, Like new, Very good, Good,
  Acceptable), a short note
  and the seller's first name, and nothing else; contact happens outside the app, in WhatsApp or
  through an organiser; anyone with the club link, and signed-in members, see the list, visitors
  do not; the seller removes a listing or marks it sold, an organiser can remove any, a name-only member's listing is changed through the club link, and
  a listing expires after 60 days unless renewed (the period is a club setting); a member can turn
  off the BGG part; Library owns it, with an extension point for where listings
  come from (In-app listings, BGG GeekMarket); release 2, with the library.
- Still to check against BGG before building (task T187), the one part left open: BGG's XML API gives a member's "for trade" games in their
  collection and a game's marketplace listings, but a user's own GeekMarket listings may have no
  public API. Where BGG gives no data the app links out. Every BGG call goes through the one
  throttled BGG queue.

### Session 2026-12-09 (STV in slice 1, Maybe, For sale)

Three decisions by Martin. The first changes this slice; the others are later features, recorded
here so they are not lost.

- Q: Is STV in this slice? → A: Yes. STV is a slice 1 table building strategy, built and offered
  beside By hand (the default) and Borda. Its rules stand as decided: a game's quota is its seat
  limit, a surplus moves as whole people, and the organiser is warned when the night's maximum
  ranks is 3 or fewer. Where earlier entries say STV is feature 002, this replaces them. Players
  claim seats stays in feature 002.
- Q: Are the details proposed for Maybe accepted? → A: Yes, as decided: a Maybe holds no place, is
  not counted towards the hosts drawn, earns no raffle ticket, can switch to Going while places
  remain and is not seated until Going; people who answered Maybe stay Maybe if the club turns the
  setting off. It is built after the first slice.
- Q: May a Maybe vote or nominate before saying Going? → A: No. People sign up to a night, so only
  those signed up (Going) vote and nominate; a Maybe does neither. This closes the last open part
  of Maybe.
- Q: Are the details proposed for For sale accepted? → A: Yes, all of them as written: five
  conditions; a 60-day expiry that is a club setting; seen by anyone with the club link and by
  members; a name-only member's listing changed through the club link; an organiser can remove any
  listing; a member can turn off the BGG part; release 2; and the names as written. Only what BGG's
  marketplace allows is still to check (task T187).

### Session 2026-12-09 (the spec against the code)

The spec holds every decision of 2026-12-09; the code does not yet. `compliance.md` in this folder
lists, requirement by requirement, what is built, and `tasks.md` marks each task that is partly
built. In short, at the end of 2026-12-09:

- **Built:** the one club link (join, register and vote by name, nominate with BGG search, the
  cookie, reset), the same-name rule, account holders' entries protected, merge, organiser roles,
  ranked ballots with OK marks, live picks, seating by drag and by buttons with an explicit
  Publish that tells only people whose seat changed, the published tables on the club link, phase
  emails and the WhatsApp reminder, the two themes, and the public home page, notices and sign-in.
- **Built to the earlier design, which this spec has since replaced:** scoring in Selection with a
  "decide the games that run" step (now table building in Seating: FR-016b, FR-019, FR-021);
  close times fixed in code (now the organiser decides: FR-009); a capacity of tables × average
  table size that refuses registrations (now none by default: FR-011); the teach allowance always
  added, shown as a warning (now a gentle hint, only for "Willing to teach": FR-014); STV with a
  minimum-players quota, selectable (now feature 002, quota the maximum: FR-019b).
- **Not built:** series and creating a night in the app, phase controls on a screen, the Build
  tables screen as specified (By hand, Voters by game, the number of games, drafts to compare),
  placement rules, the teaching choice, teach answers, tutorial links, the newcomer flag, help on
  every screen, "no" marks and host default picks,
  search and filters, exports, the audit trail viewer and the first-run club details.

The three lists above describe the code at 9e42d87. Later the same day (at 94597c4) these lines
no longer hold, and `tasks.md` has the detail:

- **FR-008 to FR-011 no longer contradict the code** (a408d79, 94597c4). Organisers set up the
  club's defaults, any number of series (every 1 to 8 weeks, or monthly on a weekday such as the 2nd Monday, with skipped dates, each with an optional reason) and one-off
  nights in the app; each series' next night opens by itself; no close time is fixed in code: a
  phase or registration closes when the organiser closes it unless the club or the series has a
  phase schedule; phases are closed, opened, extended and reopened, and nights moved or cancelled,
  from Night control; there is no attendee limit unless the club sets one. Still missing there: a
  selection mode per series and night and the settings snapshot (FR-008; T100, T101), the notices
  for a cancelled or moved night (T072), and "closes soon" is still a fixed 3 hours before a
  scheduled close (T148).
- **Build tables is built in part** (43eab9c): By hand (the default), Borda and STV are table
  building strategies in Seating, with each game's points, Voters by game and the organiser's
  number of games; STV, with the seat limit as its quota and surplus moved as whole people, is
  offered in slice 1 (Martin, 2026-12-09). The scoring in Selection is no longer used to build
  tables and is still to be removed (T135). Not built: drafts to compare (T134), placement rules,
  teach answers and the newcomer flag.
- **The MCP server is built** (087565e, 4401d93): every screen's moment has its API operation and
  its tool, checked by the parity test.

- **Exports and the print view are built** (07a603c; FR-030, User Story 7): organisers download a
  night's registrations with votes and its published tables as CSV, or print both, from Build tables
  and Night control.
- **The audit trail viewer is built** (25e3582; FR-031): organisers read it at `/organiser/audit`,
  filtered by night, person, kind and dates. Still missing: a test that club link votes, proxy
  changes and seat overrides each reach the trail (SC-006). That test exists since fd7000f
  (`tests/E2E/AuditTrailCoverageTests.cs`).
- **Organisers change a member's settings for them** (770e82f; FR-027a; withdrawn 2026-12-10,
  plan NM-35, removed in T243): as built, the display name and, for account holders, which emails
  they get, on a settings screen reached from Members, in the API and as MCP tools; each change was
  audited with the organiser as actor. Removed by T243: the screen, its Settings link on Members,
  its three API operations and MCP tools are gone; a member changes their own name and emails on My
  account.
- **Email is set up in the app** (6880742): organisers enter the club's own mail account on Email
  setup, switch email on and send themselves a test. The password is stored encrypted and never
  shown. The code no longer contradicts the design here: email was read only from the
  deployment's configuration, which now serves development only.
- **A role change is emailed** (fc006b7; FR-042): the person another organiser makes an organiser
  or steps down is told, unless they turned that email off.
- **Help is on every page** (7249935; FR-033a), with a test that fails when a page has none.
- **First run is tested** (02417c1; FR-035): a wrong token, the first organiser, the club's name
  from configuration and the link refused on second use. The club's details and the BGG token are
  still not entered in the app (T086, T087).

`compliance.md` was written against 9e42d87 and still says "Not built" or "Contradicts" for FR-008
to FR-011.

### Session 2026-12-09 (System admin area)

One decision by Martin. The area is not built, and which slice or release it belongs to is to
confirm; it is recorded here so it is not lost (FR-050 to FR-054; tasks T099 and T191 to T196).
The Theme page and Email setup are built, in the organiser area; only their move is not.

- Q: Where do the club's theme, its email setup, importing, exporting and backups live? → A: In a
  System admin area, separate from the organiser screens. It holds Theme, Email setup, Import,
  Export and Backup.
- Q: What happens to the Theme and Email setup pages already built? → A: They move there from the
  organiser area. Today they are separate pages, `/organiser/theme` and `/organiser/email`; the code
  must move them (T192; done 2026-12-10: `/admin/theme` and `/admin/email`). T099 said "a settings screen"; it now says the Theme page of the System
  admin area.
- Q: What must the Theme page and Email setup have? → A: Both are explicit requirements of the
  System admin area, each with its API operations and its MCP tools: the Theme page with
  `set_club_theme` (FR-051; T099), and Email setup, the club's own SMTP account set in the app by
  the club, off by default, with a test send, with `get_email_setup`, `set_email_setup` and
  `send_test_email` (FR-051a; T196).
- Q: What does Import do? → A: It loads the club's history, for example the SSBG sheet, from the
  file `tools/club-import` builds. The build-time import (`Build.ps1`, the seed) and the page use
  the same import (contracts/club-import.md).
- Q: What does Export give? → A: The whole club's data. It is not the per-night CSVs organisers
  already have (FR-030), which stay as they are.
- Q: What does Backup do? → A: See the backups, take one now, and restore one. The deployment
  already has a `backups` storage container for them.

To confirm (not decided):

- Who may use the area: the owner only, or organisers too.
- Which slice or release it is built in.
- How a restore is made safe.
- The export's format.
- Whether sign-in setup appears in the area. (The BGG token does not: decided 2026-12-09, it stays
  in Key Vault.)
- The area's addresses and the names of its new operations and tools.
- Whether the theme page checks contrast before saving: T099 no longer says so.
- That backups are in fact copied to storage: on 2026-12-09 only the `backups` container and the
  app setting `Database__BackupContainer` were found (`infra/main.bicep`), and no code that takes
  or copies a backup.

### Session 2026-12-09 (the plan by journey moment, and the triage)

Martin's decisions of 2026-12-09, written in with plan.md (its rows M01 to M104, pages, settings and
section 4i). Where an earlier session or requirement says otherwise, this session wins; the earlier
words stay as the record of what was asked then.

- Q: Is there a registration phase? → A: No. Signing up and voting are one act: a person adds their
  name and picks their games, and that signs them up. A Democracy night has two phases, Host call
  then Voting. Table building is the organiser's work after voting closes, not a phase. Where this
  spec says "register", "registration list" or "registration closes" it means signing up, the list
  of who is coming, and nothing that closes by itself. (docs/design.md, Open questions.)
- Q: Whose are the phases? → A: The selection mode's. How Host call and Voting close is a setting of
  Democracy, shown under it, not a general club setting.
- Q: Is there an "offer to host" step in Democracy? → A: No. Nominating a game is what makes a
  person a host. Offer to host ("Volunteer as Table Host"), raffle tickets, host pick and claiming
  seats are Sortition's only (feature 002). Where this spec says a member "offers to host" in
  Democracy it means they nominate.
- Q: Can a person sign up without picking any game? → A: Yes. A ballot with no ranked game is not
  refused.
- Q: What about a latecomer? → A: An organiser seating a person who has not signed up signs them up
  in the same step. Organisers can sign anyone up at any time, past a capacity limit too.
- Q: Where is the BGG token? → A: In Key Vault, asked for at deploy. It is not entered in the app
  (FR-036 corrected).
- Q: Are SSBG's Monday, 19:00 to 23:00, Europe/London and 15-minute teach allowance product
  defaults? → A: No. Other clubs host their own copy. The club's name, time zone, venue and teach
  allowance are asked for at first run, and each series has its own day and times; the club
  defaults hold no "usual night" or start time. The club's name is never set at deploy. Overridden in part (Martin, 2026-12-10, overriding T206, board 11): the club defaults have "Usual night" and "Starts" again, empty until the organiser sets them, as the starting day and time for a new series or one-off night; each series and night still keeps its own.
- Q: Newcomers off heavy games: at the limit, or above it? → A: At the limit and above: "no 3.0+".
- Q: What else is decided to exist? → A: The site can be installed on a phone as an app. The top
  bar shows the person's name and Sign out (as built, NM-38: signing out also forgets the club link on that browser, so it lands on the plain home page). "Welcome, you've joined the club." after joining. A
  person signed in who is not a member is told to open the club's link, which an organiser gives
  them. A padlock (a themed icon, not an emoji) beside the name of anyone with an account. Signing
  in a new way with the same verified email previously joined the existing account (CA-C1).
  Superseded by the approved 2026-12-11 identity decision, FR-027b: provider and subject identify
  the account; email MUST NOT automatically match or join accounts. Verified-email prelinks are
  permitted only for the explicit test-scenario exception, FR-038d. The sign-in page takes the
  club's colours and logo. A phase can be opened early by hand. A series has a last night and can
  be ended (ending it cancels its future nights nobody has signed up for and keeps those with sign-ups, NM-38); a skipped date can be put back. Each filter choice shows how many games have it. The
  night's page shows how many are coming, against the limit where one is set. A host sets the
  player range, which defaults to BGG's and is not held inside it, and can raise the maximum when
  expansions allow more; after voting closes the host can still change the tutorial link and the
  teaching choice. The published tables name each table's host. On a merge the account's own
  entries win and what was dropped is recorded in the audit trail (the same for a member's own
  self-merge, FR-006a, decided 2026-12-10). An organiser can change a
  table's minimum and maximum players. The last 6 drafts are kept. When a draft is already adopted,
  running a strategy again keeps the new run as a proposal. After publishing, the organiser sees by
  name everyone who was told. After moving or cancelling a night the organiser gets a text to paste
  into WhatsApp. A role change by someone else is emailed. The "tables published" and "your seat
  changed" emails carry the tutorial link. Email setup has "Use a secure connection (TLS)" and
  "Remove the saved password". Organisers read the audit trail. Import shows a preview first, takes
  a file of up to 20 MB and brings people in as name-only members. Cached BGG details are refreshed
  in the background after 7 days. "Closes soon" is a setting, never fixed in code. Docker runs the
  containers on Linux, macOS and CI. The site sends its console, application and HTTP logs to the
  club's Log Analytics workspace, with Application Insights, with no names or personal data in
  telemetry.
- Q: What is decided not to exist? → A: A "Dashboard" link for a member who is not an organiser.
  The "Club look" section on the dashboard. "Fit the phases around this date" on a one-off night.
  A second "open" email when a phase is reopened. Addresses for "the current night" with no night
  named, and club link operations with no night named. A host's first nomination marked preferred
  by itself. A Suspended membership state. The Save draft button and its tool. When and how each
  person signed up, on the print page. A copy of the club link on the club defaults. "Also apply
  the file's club settings" on Import. A name made from a person's email when their name is taken:
  they are asked for one that is free. `ScoringMethod`, "Seating approach" and "Allocator" as
  settings or extension points. A table limit of 12 by default. Email sent from deployment
  configuration outside development. Storage for club images. SQL Server as a second database:
  SQLite is the one database.
- Still open, listed once in plan.md section 9 (Needs Martin): NM-1 to NM-4, NM-6, NM-8 to NM-14 and
  NM-16 to NM-23. (Answered 2026-12-10: see the next session.)

### Session 2026-12-10 (the Needs Martin answers)

Martin's answers to plan.md section 9 (NM-1 to NM-23) and two questions from the build. Where an
earlier session or requirement says otherwise, this session wins; the earlier words stay as the
record of what was asked then.

- Q: Who may use the System admin area (NM-1)? → A: The owner only: whoever ran first run, plus
  people they name. This is a new role, **system admin**. Organisers who are not system admins
  cannot open it.
- Q: Which slice (NM-2)? → A: The area and the moves of Theme and Email setup into it are slice 1.
  Import, Export and Backup come in a later slice (which one is not decided). (Moved into slice 1
  the same day: NM-26, below.)
- Q: Addresses and names (NM-3)? → A: `/admin/theme`, `/admin/email`, `/admin/import`,
  `/admin/export`, `/admin/backups`. An "Admin" link in the header is seen only by system admins.
  Tools: `import_club_history`, `export_club_data`, `list_backups`, `take_backup`,
  `restore_backup`, with API operations named to match.
- Q: Export's format and a safe restore (NM-4)? → A: Export is one JSON file, the same shape as the
  club import file (contracts/club-import.md). A restore is confirmed by typing the club's name and
  takes a backup automatically first. Backups are stored in blob storage. Nothing writes them today
  (`Storage__BlobEndpoint` and `Database__BackupContainer` are read by nothing): a scheduled worker
  that takes backups into the blob container is to be built.
- Q: The contrast check organisers see on the Theme page (NM-6)? → A: Removed. The automated
  contrast test stays.
- Q: When can a person add their own name (NM-8)? → A: During the Host call, and late, after Voting
  closes. Sign-up does not close when voting closes. A late sign-up carries no ballot; table
  building fits them in.
- Q: Does nominating a game sign the host up (NM-9)? → A: Yes. "Signed up" means on the night's
  list: counted and seated by table building, shown on the sign-up list and sent the night's
  emails. Their nominated game counts as one of their picks.
- Q: The organiser and member menus (NM-10, NM-11)? → A: Follow the design canvas, and the whole
  navigation is rebuilt. Correction: it was never decided that "Use with your AI assistant" goes in
  a member's menu; that claim is withdrawn everywhere. It is shown nowhere except the person's own
  admin page, which has an MCP page telling them how to use it. Navigation must serve members,
  organisers and system admins (organisers and system admins may also be members who take part); it
  may be one menu or several. It is not designed yet: a new design is needed and must be approved
  by Martin before any of it is built.
- Q: The name of Democracy's host selection strategy (NM-12)? → A: "Open host call" (it was
  "Volunteer"); the code is renamed too, strategy id `open-host-call` (NM-27, next session).
- Q: "Closes soon" (NM-13)? → A: Up to 3 reminders, each on its own timer before a scheduled close,
  configurable. Each can go to browser notifications, email, or both. Browser notifications are new
  and needed by this decision; their design is not decided, and which slice they are built in is
  open.
- Q: Players who need a teach at teaching tables, on by default (NM-14)? → A: The club's policies
  set whether "table teach" is on or off by default; each host can override it for their own table.
- Q: Placement rules, one page each or one shared page (NM-16)? → A: Placement rules are renamed
  **Policies**. Strategies stay "strategies"; the earlier ban on the word "policy" no longer applies
  to them. One shared page, as built, but the policies are grouped by the feature they come from and
  pertain to, and only policies that apply to things that are configured are shown. There are Club
  policies, and Night and series policies, which take the club's default but may differ; the
  inheritance must be well tested. Where this spec says "placement rule" it now means policy.
- Q: Tool names for five organiser moments (NM-17)? → A: `nominate_for_member` (M21),
  `sign_up_for_member` (M34), `list_strategies` (M49), `change_night` (M50), `set_table_players`
  (M101).
- Q: Are organisers flagged as newcomers (NM-18)? → A: No, as built.
- Q: Unpublish tables (NM-19)? → A: Later, not slice 1. Organisers can still move seats after
  publishing.
- Q: The design canvas (NM-20)? → A: Export it into the repository with each board's approval
  status, link it from each page in the plan, and keep it up to date for each page.
- Q: Who owns the Host call phase (NM-21)? → A: Adding your name and clicking "Host games" makes you
  a host, and then you pick games, so it is still two stages: host selection, then game offering.
  Which strategy owns the Host call phase in code is still open.
- Q: Can a nomination's player range or expansions change after voting closes (NM-22)? → A: An
  organiser can; the host cannot.
- Q: Is the teach allowance required at first run (NM-23)? → A: No. It may be left empty: no
  allowance is added.
- Q: Where does the first organiser land when the club has no name (from the build)? → A: On Club
  settings, not `/organiser`.
- Q: A 19:00 start time when none is set (from the build)? → A: No fallback in code; the series
  start time is asked at first run.
- Still open: which strategy owns the Host call phase in code (NM-21); the navigation's design
  (NM-11; approved later the same day, layout C); the design of browser notifications and their slice (NM-13); the slice of Import, Export
  and Backup (NM-2). (The slices, NM-24 and NM-27 were answered later the same day: see the next
  session.)

### Session 2026-12-10 (NM-24 to NM-27)

Martin answered the questions the session above raised, and closed NM-21.

- Q: Which strategy owns the Host call phase (NM-21)? → A: None. Phases belong to the selection
  mode, as decided 2026-12-09. Democracy declares its phases: Host call, then Voting. Strategies do
  not own or contribute phases; they run inside the mode's phases. The flow is unchanged: open the
  app, click "Host games", then pick games; one engine for all nights.

- Q: Naming another system admin (NM-24)? → A: A "System admins" page at `/admin/people`: pick from
  the club's members who have an account, add or remove. API: `PUT /api/admin/system-admins/{personId}`
  and `DELETE` on the same address. MCP tools: `add_system_admin`, `remove_system_admin`. A caller who
  is not a system admin is refused with 403 `not-system-admin`. There is always at least one system
  admin. The role lives in Membership, and every change is audited. It is a new page, so it is built
  only once Martin has approved its design.
- Q: Browser notifications: which slice (NM-25)? → A: Slice 1, alongside email. Email is unlikely to
  be available at launch, and email cannot reach people who do not sign in. Each of the 3 "closes
  soon" reminders can go by email, browser notification or both. Browser notifications need a
  design Martin approves: the "turn on notifications" control and where it lives. The 3 reminders
  default to 12 hours, 5 hours and 1 hour before a scheduled close. Still open: their default
  channels.
- Q: Import, Export and Backup: which slice (NM-26)? → A: Slice 1, all of them: the pages, restore,
  and the scheduled backup worker writing to blob storage, so that end-to-end test scenarios can be
  run. Their pages need designs Martin approves. How often backups run and how long they are kept
  is a setting the system admin chooses on the Backups page, with its own API operation and MCP
  tool. SSBG's values: weekly on Tuesday, kept for 30 days. SSBG's values are not product defaults
  (NM-15); whether these are also the product default is open.
- Q: "Open host call": only what people see, or the code too (NM-27)? → A: Once a name is agreed it
  is used consistently at every layer (screaming architecture: names say the domain purpose in the
  users' language). The folder `src/Selection/HostSelection/Volunteer/` becomes
  `src/Selection/HostSelection/OpenHostCall/`, with its projects and classes; the strategy id is
  `open-host-call` in the API and MCP; a data migration renames stored nights holding the old name;
  the contracts and READMEs follow.
- Still open: the navigation's design (NM-11); the default channels of the 3 reminders (NM-25);
  whether SSBG's backup schedule (weekly on Tuesday, kept 30 days) is also the product default
  (NM-26); the designs of the System admins, Import, Export and Backups pages
  and of browser notifications. (The navigation's design was approved later the same day: see the
  next session.)

### Session 2026-12-10 (navigation, layout C)

- Q: Which navigation layout (NM-10, NM-11)? → A: Layout C, approved for build
  (`docs/design-canvas/navigation/project/OptionC.dc.html`; A and B are history only): a short header (Nights;
  Organise for organisers; Admin for system admins; the person's name as a Me menu); a side menu
  inside Organise and inside Admin; on a phone up to three bottom tabs (Nights, Organise, Me), with
  Admin under Me. Organise and Admin items are hidden, not disabled, for people without the role
  (FR-055).
- Q: What does Nights open for a signed-in member? → A: The club's nights list (`/n/{link}`): a
  signed-in account remembers the club link the first time the person uses it (FR-055a; replaced
  later on 2026-12-10, below: nothing is stored, the app resolves the one club's link).
- Q: What does a person see first? → A: The current night, like the sheet: with exactly one active
  night its page is shown directly (club link, Home with a known club link, Nights); with two or
  more, the nights list (FR-055b). Active: from the Host call opening until the night has happened; with none
  active, the nights list with the next night at the top and when it opens.
- Q: The organiser menu? → A: Dashboard, Nights and series, Build tables, Members, Policies, Club
  settings, Audit trail. The Admin menu: Theme, Email, Import, Export, Backups, System admins.
- Q: "Use with your AI assistant"? → A: In no menu and on no tile; only a page reached from inside
  the person's own account page.
- Found by the information architecture review (a defect, not a decision): organiser pages are
  gated by `[Authorize]` alone, not by the organiser role (T229).
- Still open (proposed by the review, not decided): the account page's route (`/me`) and
  `/me/channels` becoming `/me/emails` (both decided later on 2026-12-10, below); an
  `/admin` landing page; a role check on each organiser page; Series under Nights
  (`/organiser/nights/series`); Policies linked from Build tables and Series; what Nights shows to a
  signed-in person who has not used the club link.

### Session 2026-12-10 (NM-28, a game not on BGG)

- Q: A game not on BGG: what does the host enter, how does it show, is it kept, and how does it
  count for weight rules (NM-28)? → A: Name, minimum and maximum players and playing time, with
  weight, a link and a picture optional; the same game card with a "Not on BGG" label in place of
  the BGG link and rating, and a plain placeholder without a picture; saved in the club's games
  (a Game with no BGG id) for anyone to nominate again, editable by its host, skipped by the BGG
  refresh; a rule that uses weight does not apply without a weight, and Build tables shows the
  organiser a "no weight" hint (FR-012d, T232).

### Session 2026-12-10 (boards 1, 17 and 18; Martin accepted every recommendation)

- Q: The night's page (board 1)? → A: Layout C's header with the board's body as drawn. A "Host
  games" button in the "Coming along?" card opens the BGG search and the host's nominations in
  place, above "Games offered", with the other hosts' games and who picked them in view; that search
  has a "Not on BGG? Add it yourself" link opening the NM-28 form. One phase pill per phase from the
  night's timeline, with its close date and time, or "until an organiser closes it". With no
  capacity set: "{n} coming" and no bar. The footer's fixed bit.ly link becomes the club link with a
  Copy button. The games search (complexity band, host, BGG mechanism) stays beside the board's
  people search. Published tables move to the board 4 page, linked from the night once published;
  "Join the club" and sign-in go to layout C's header and Me menu. The "Game nights" list above the
  night is dropped. The help note stays, at the end. One line in the hero for each state: voting
  closed (late sign-up, no ballot), tables published, cancelled or moved. Phone: the sections
  stacked in the board's order above the bottom tabs, accepted for now (FR-012c, FR-012d, FR-055c;
  T231, T232, T233).
- Q: The account page's route? → A: `/me`. Emails move to `/me/emails` (was `/me/channels`). The
  MCP page is `/me/ai-assistant`, reached only from inside `/me` (FR-055, T218).
- Q: How does Nights know the club for a signed-in member (T228)? → A: Nothing is stored on the
  account. A deployment has one club, so for a signed-in member the app resolves the club's current
  link itself (FR-055a). This replaces the "remembered link" answer above.
- Q: Theme and Email under `/admin`? → A: Moved as they are; any visual change needs an approved
  board (FR-055).
- Q: The nights list (board 17)? → A: Every scheduled night is listed; an unopened night opens
  board 1 with "Not open yet — opens {when}" and no actions. "Join the club" (the name step) shows
  first, in its current look, only to a browser with no name. The existing nights view gains each
  night's phase, close time and "you're hosting", and its MCP tool returns the same fields. Tags:
  "Open now" and "Next night". Phone tabs as drawn (FR-055d, T230).
- Q: Policies (board 18)? → A: Club, series and night policies screens are all built now.
  Operations `GET · PUT /api/series/{id}/policies` and `GET · PUT /api/game-nights/{id}/policies`;
  tools `get_policies` and `set_policies`, taking a scope of club, series or night. A series or night
  inherits until changed, and a night freezes its policies when it opens. A series or night turns policies on
  or off and changes their settings; the order is the club's. Groups shown: Keep apart always;
  Newcomers when NewcomerNights is 1 or more; Teaching when any series uses a teaching choice; any
  policy that is on. "Manage pairs (n)" expands in place; "Mark new" leaves the page and stays on
  Members (board 10). One "Save policies" and "Cancel"; pairs save at once. The host's table-teach
  switch: `PUT /api/game-nights/{id}/nominations/{nid}/table-teach`, tool `set_table_teach`
  (FR-044, FR-044a, FR-046a; T221, T222).
- Q: Board 18's item 18.8, "fairness" stays hidden? → A: Settled by the spec as it stands:
  fairness is a placement policy for feature 002 (FairnessSettings, "Second slice"); it is not built
  here, so it does not show on the Policies page until feature 002 builds it, by the rule that only
  policies for configured, built features are shown.

### Session 2026-12-10 (a member merges their own name-only record)

- Q: May a signed-in member merge a name-only member into their own account, or only an
  organiser? → A: The member may, once (FR-006a, T234). A signed-in member whose account is not yet
  linked to a name-only member gets a one-time step the first time they open a night: "Are you one
  of these people?", listing the club's name-only members, plus "None of these, I'm new", which
  also ends the step for good. Picking a name merges that name-only member into the account by the
  same rules as the organiser merge: past sign-ups, votes and nominations become the account's;
  where both have an entry the account's wins; recorded in the audit trail. Only name-only members
  can be claimed, never an account; organisers get a notice of each self-merge; an organiser can
  undo a self-merge. Afterwards the step never shows again and the person lands on the night as
  themselves ("You"). A signed-in member is never shown the "Join the club" name step, which is
  only for a browser with no name and no account. API operation `POST /api/me/claim-name` `{ personId | none }` and MCP tool `claim_name`;
  an organiser undoes it with "Undo merge" on that person's row in Members (board 10), `POST /api/members/{id}/undo-merge` and MCP tool `undo_member_merge`; events `NameClaimed` and `NameClaimUndone`, in the audit trail like the organiser merge; organisers get a line on the organiser dashboard until dismissed and an email through Notifications (each can turn it off). Decided 2026-12-10 (NM-29). A person claims one name only; any other name-only entries of theirs are merged by an organiser from Members (decided 2026-12-10, NM-33). Visual (decided 2026-12-11, replacing "a simple list"): a short
  card over the night page, never above the whole night, with a "Type your name" search first,
  3 to 5 suggested name-only members closest to the sign-in name before any typing, "None of these,
  I'm new" always visible, and a confirm on pick naming what becomes theirs ("You're {name}? Your past
  sign-ups and votes become yours."). Never the full list of names at once.

### Session 2026-12-10 (design boards 2 to 16)

- Q: Which design boards are approved? → A: Boards 2, 3 ("1 VOte - Aproved"), 4, 6, 7, 8, 9,
  10 to 16 approved, with conditions: board 7 "with the games listed as cards with more info...
  (also no expansions hsould be listed)": the host's search and list show each game as the shared
  game card with its full information, and expansions are not listed as games to host (they are
  added to a base game) (FR-012c); board 4 "as log as we have a multi column view!": the published
  tables use more than one column on wider screens (FR-026); boards 8, 14 to 16 and 9: "love the
  "tables" view and it shuld be reused for showing people what they are on": the Build tables
  (board 16) tables view is reused for the published tables a person sees (board 4, FR-026).
  Board 5 is not approved: "emails? Why is this not "notifications" with "email" and/or "push"";
  it is to be redrawn as a Notifications page with email and/or push per notification (FR-055).
  Board 6 is approved; Martin's question why "Your pages" is so sparse is open (plan NM-30).
  Pages Martin found missing (a history page, a Collection page, where a person sets their BGG
  name) need boards (plan NM-31).
- Q: The five draft boards (19 Notifications, 20 Past nights, 21 Collection, 22 My account, 6b
  Home's fuller "Your pages")? → A (Martin, 2026-12-10): "All approved". Board 19 replaces board 5;
  board 6b's "Your pages" replaces board 6's (NM-30 answered). Past nights stays release 1, after
  this slice, and Collection release 2, as above; the BGG username's slice is open (plan
  NM-31). Every [TBD] left on the boards is open (plan NM-32).
- Q: What is a member's BGG username for? → A (Martin, 2026-12-10): "1) populating the group
  collection page 2) listing 'want to play' for each user and sums for hosts to help them select 3)
  etc". The Collection shows the club's games with members' BGG-owned games and each game's owners;
  each member sees their own BGG want-to-play list; a host, when hosting (board 7), sees per game how
  many members want to play it and which. The list of uses is open. The username stays optional; a
  member without one is not counted. BGG is read under the existing sync and cache rules. Boards 7
  and 21 need updates before building. The host sums are slice 1, read-only from BGG (Martin,
  2026-12-10: "yes", plan NM-34); the slice of a member's own list is not decided.
- Q: Member settings (J17, P17)? → A (Martin, 2026-12-10): folded into `/me` (board 22), no
  separate page. An organiser cannot open or change another member's settings (Martin, 2026-12-10:
  "they cant...", plan NM-35): settings are the member's own, on `/me`; which emails a member gets
  is set on the Notifications page (board 19), linked from `/me`. Organisers acting for name-only
  members (proxy sign-up, merge) stay as they are.
- Q: Online play? → A (Martin, 2026-12-10): "members can also add their BGA username, for planning
  online games". Optional, on `/me`; board 22 needs an update; planning online games happens outside the
  app, which stores only the optional BGA username and builds nothing else for online games now
  (Martin, 2026-12-10: "offline no need to build anything for now", plan NM-36).
- Q: Boards 23 to 31 (Welcome and its phone view, Audit trail, Admin Theme, Email, Import, Export,
  Backups and System admins, and Use with your AI assistant) and the updated boards 7, 21 and 22? →
  A (Martin, 2026-12-10): "23 - approved (each of the links needs configured. maybe we can save
  markdown and links?" and then "all approved". Each updated board replaces its original. The
  welcome page's text and links are configured, saved as markdown plus a list of links (FR-001e); later on 2026-12-10 ("accept recommendations") organisers edit them in Club settings (NM-37 closed). Every [TBD] left on these boards is
  open (plan NM-38) and does not block building the rest.

### Session 2026-12-10 (linking testers to scenario people, test data only)

- Q: How do testers sign in as people in the test scenario? → A (Martin, 2026-12-10: "yes, do that
  for the test data!"): a private, git-ignored `private/test-accounts.json` maps scenario people to
  testers (`{"Person 08": {"email": "...", "role": "organiser"}}`; roles member, host, organiser,
  system admin); on a deployed test site the same values come from Key Vault. The scenario file
  `tests/assets/senario-democracy-01.json` stays free of emails. Seeding from the scenario pre-links
  each listed person by email; on first sign-in through Auth0, an email Auth0 reports as verified
  links the tester to that person, gives the role and stores the Auth0 user id (sub) on the link,
  which from then on follows the sub (it survives an email change and a re-seed). An unverified
  email never links anyone. An entry may give `sub` instead of `email`; it is linked at seed time.
  Test seeding only: it never touches a real club's accounts and no screen
  sets it (FR-038d).

### Session 2026-12-11 (GameKnights' deviations; Martin: "Take recommendations")

- Q: Welcome (board 23): may a visitor see nights? → A: No; FR-001c stands. "Coming up" becomes a
  single line, "Next night: <date>", with no link.
- Q: Cost and map? → A: Club settings gains two optional fields, "Cost" (shown on the welcome page
  as a fact, for example "Free") and "Map link" (FR-001e, M118, T247).
- Q: Who may import and export? → A: System admins only (FR-052, FR-053), never organisers.
- Q: The Dashboard's self-merge line "until dismissed"? → A: `DELETE /api/members/{id}/claim-notice`
  and MCP tools `list_name_claims` and `dismiss_name_claim` (FR-006a, M119).
- Q: Undo merge? → A: A full undo. A MergeRecord is kept in each module; on undo both people come
  back whole, with clashing entries kept, so nothing is lost (FR-006a).
- Q: Collection (board 21)? → A: Route `/collection`, under Nights in the menu, signed-in members
  only. Hiding your own collection and showing the organiser the sync's progress or failures are
  later (plan NM-38).
- Q: Where is want-to-play stored? → A: In Library, not Tastes (docs/design.md).
- Q: Past nights? → A: A header link on desktop, and in the Me menu on a phone.
- Q: Can a past night be opened? → A: Yes (decided 2026-12-11; boards 20 v2, 33 and 33b approved).
  Past nights lists each night as a compact row, newest first, showing the date with its year, its
  tables and its people, with a search by game, host or player, a year filter and paging. A row opens
  the read-only past night page at `/past-nights/{date}`, which shows:
  - the date with its year, the venue and the time;
  - a summary of tables, people seated and games offered;
  - the published tables, in the shared table view (board 4), each with its host and a player count;
  - the games offered with their hosts, each marked as ran or no table;
  - who came, by first name, adding a surname initial where two share a name;
  - previous and next night links that skip cancelled nights.

  Every date on these pages shows its year. Seeded and imported history nights appear with their
  tables. The pages use the club's theme. Parity: `GET /api/past-nights/{date}` and MCP tool
  `get_past_night` (T235).
- Q: Stats? → A: A Stats page (decided 2026-12-11; boards 34 and 34b approved; research in
  `docs/research/stats.md`). It's at `/stats`: a header link on desktop, and under Me on a phone. It has
  Club and Me tabs, a My collection tab (see "Stats: a My collection tab" below), and a year filter (each year, or All time).
  - **Club tab:**
    - nights, plays, unique games and average tables a night;
    - most played; most nominated, and nominated but never run; most wanted, by vote points;
    - hidden gems: high average points per offer, rarely or never run;
    - "Got their pick": the share seated at their 1st, 2nd or 3rd choice, or none;
    - attendance per night, from sign-ups; the weight trend by month;
    - the attendance chart (decided 2026-12-11) has a y-axis (0, 30 and 60, a gridline at 30) and no
      x-axis; the range goes in its heading, and hovering or tapping a bar shows its date and count;
    - games new to the club; top 5 hosts, never a bottom list; play streaks.
  - **Me tab**, for the signed-in member:
    - nights attended, with the longest and current streak;
    - games played, unique games, H-index, and games played 5 and 10 times;
    - nominations offered and run, and the hit rate; tables hosted and taught ("Willing to teach");
    - games new to me; how often I got my pick;
    - played with most (top 5, shown only to that member);
    - wish list: games ranked but never played;
    - your weight (approved 2026-12-11, weight options board option 4): your average BGG weight of
      the tables you played against the club's, as two markers on a 1–5 scale; "You play heavier
      than N% of members"; and your monthly average as a sparkline; all for the chosen year.
  - Only stats whose data the app holds are built. Wins, scores, designers, publication year, hours
    played, true attendance and expansions played are listed on the page as "Not possible yet".
  - Nights before the app came into use count only when imported.
  - Stored, not computed per visit (decided 2026-12-11). Club and per-member stats are computed and
    stored for each year and for all time. They are recomputed when something they depend on changes:
    tables are published or republished, a night is imported, people are merged or a merge is undone, or
    a night is cancelled. A finished year's stats are recomputed only when one of those touches that
    year. Reads never compute. The page shows when the stats were last updated. Each member's
    My collection stats (decided 2026-12-11) are stored the same way.
  - Parity: `GET /api/stats/club?year=`, `GET /api/stats/me?year=`, and MCP tools `get_club_stats` and
    `get_my_stats`.
- Q: Stats: a My collection tab? → A: (Decided 2026-12-11; approved by Martin 2026-12-11 on boards 34
  and 34b, where the tab is tagged NEW.) A third tab on `/stats`, "My collection", with the same year
  filter. Only the signed-in member sees it, and only their own.
  - **Bring next:** a tip naming a game they own that members want to play, or one never played here.
  - **Played from your collection:** games they own, by tables run at the club, with when each was
    last run and whether they hosted it.
  - **In demand:** games they own, by vote points while offered, plus members who want to play it,
    plus requests, with who wants it; "Offer it next week" opens Host games with the game filled in.
  - **On your shelf, never played here:** games they own that have never had a table at the club, by
    how many members want to play them.
  - Ownership note, shown on the tab: ownership comes from the member's BGG collection; the club
    can't tell whose copy was on the table, so "played" means the game was run, not necessarily
    their copy.
  - Empty state: a member with no BGG username sees "No BGG collection linked" and a link to My
    account.
  - Stored like the other stats, per member, per year and all time; also recomputed when the
    member's BGG collection or the want-to-play lists are read again.
  - Parity: `GET /api/stats/my-collection?year=` and MCP tool `get_my_collection_stats` (T253).
  - Open (data-model.md, Stats): game requests, and Host games opened with a game filled in, are
    not in the model yet.
- Q: How does someone new find their way around? → A: (Decided 2026-12-11; boards 35 to 36b, to be
  redrawn and approved.) Two things help them:
  - **A First steps checklist,** on the night page and on Home, until done or hidden.
  - **"How it works" pages,** with every word coming from the extension points. Each strategy
    MUST supply its own guidance (extending T118's description): a short "How it works" paragraph
    for its phase, its "Good to know" lines, and, where it asks something of the member, a
    First steps step (title, line, action). No page holds its own text about how a night runs.

  A night's guidance is built from that night's frozen settings snapshot: its selection mode, the
  strategy chosen at each extension point (host selection, game offering, participant choice,
  table building), its enabled placement rules, and its phase schedule. It lists the phases in
  order, with their real close times or "until an organiser closes it". A strategy that isn't
  chosen, or a phase that isn't there, adds nothing.
  - **Per night:** each night page links to "How this night works".
  - **Club page:** `/how-it-works` shows the club's default setup, and says that a series or
    one-off night may run differently, with links to the active nights.
  - **Checklist:** its steps come from the night's strategies, so a night without voting has no
    "Pick your top 3" step. Returning visitors can pick their name from the list in the "Say
    you're coming" step.
  - **Parity:** `GET /api/nights/{id}/guide` and `GET /api/club/guide`; MCP tools
    `get_night_guide` and `get_club_guide`.
- Q: Does a table's player count include the host? → A: Always (decided 2026-12-11): the host brings
  the game and plays. Everywhere a table, seat count or game's player range is shown, the host is one
  of the players. A table's players include its host once, never counted twice: for example, Vantage on
  30 November 2026 is Willow Carter (host) and 3 others, which is 4 players.
- Q: Board 1's phase pill once the host call has closed? → A: It reads "Host call closed" (decided
  2026-12-11).
- Q: The claim step for a linked account? → A: A member whose account is already linked to a
  name-only member never sees "Are you one of these people?" (decided 2026-12-11; FR-006a).
- Q: Newcomer guidance, what is still open? → A: Boards 35 to 36b are redrawn, with a Sortition
  example, and await Martin's approval. Open: SSBG's close days and times as drawn; whether "Say
  you're coming" is always the fixed first step; whether the source tags drawn on each line are
  hidden on the real page; the night guide's route, proposed as `/n/{link}/nights/{date}/how`
  (plan NM-40).
- Q: Is the email a member signs in with the email the club writes to? → A (Martin, 2026-12-11):
  No; they are separate (FR-027b, replacing board 22's "the email is read-only"). Sign-in is handled
  by Auth0 and a person is identified by their Auth0 identity (provider and subject), never by email;
  AI assistant (MCP) tokens carry no email. My account shows the sign-in read-only, for example
  "Signed in with Google as {name or email}", and it is never changed on the site. A separate
  notifications email is where emails go; the member sees and changes it on My account. It defaults
  to the email from sign-in (Martin, 2026-12-11: "Notification email should default to the sign-in
  email"), that is the verified email Auth0 gives at first sign-in, if any. A member with no
  notifications email gets no emails, and the page says so. Open for Martin, as proposals (plan
  NM-39): (a) a changed notifications email is confirmed by a link before use when the site can send
  email (SMTP configured); with no SMTP there is nothing to send, so it is stored unconfirmed;
  (b) organisers do not see members' notifications emails. Drawn as board 22 v3, approved 2026-12-11; the proposals remain open
  (T251).
- Q: The audit trail's "What"? → A: It reads "kind: subject" until the wording of kinds and
  channels (plan NM-38, [TBD]) is decided.
- Q: How many strategies must each extension point offer? → A (Martin, 2026-12-11: "I want to
  ensure that every extension point has two options"): every extension point MUST offer at least
  two working strategies. Slice 1 leaves gaps (among them host selection, Open host call only, with
  Raffle in feature 002; game offering, Host picks only, with Curated in feature 002); feature 002
  must close every gap. The table of points, what is built and what is planned is in
  docs/design.md, "Two options at every extension point". Which slice closes the release 2 seams is
  open for Martin.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Sign up by picking games from one link, no account (Priority: P1)

A participant taps the club link in WhatsApp, opens the game night, picks their name from the list of
returning name-only members (or types a new one), and ranks their top 3 offered games,
marking others OK or no; saving signs them up (one act, decided 2026-12-09; they may also save with
no picks). They can come back through the same link to change their votes or
withdraw until voting closes.

**Why this priority**: This is the organiser's first condition and principle I. If taking part is
slower than typing a name into the sheet, members will not move and nothing else matters.

**Independent Test**: With a game night open and some games offered, a tester with no account opens
the club link on a phone, registers and ranks three games, and the organiser sees the registration
and votes.

**Acceptance Scenarios**:

1. **Given** an open game night and the club link, **When** a person with no account opens the link,
   enters a name and saves their picks, **Then** they appear on the list of who is coming with no further step.
2. **Given** a name-only member who registered last week, **When** they open the club link this week,
   **Then** they can pick their name from a list instead of retyping it.
3. **Given** a registered participant, **When** they rank up to 3 offered games and mark others OK
   or no, **Then** their ballot is saved; games left unmarked are neither OK nor no.
4. **Given** voting is open, **When** anyone with the club link changes the votes or registration of
   a name-only participant, **Then** the change is saved and recorded in the audit trail with the
   channel "open link" (the club link).
5. **Given** a participant who has an account, **When** someone uses the club link to change that
   participant's registration or votes, **Then** the change is refused.
6. **Given** voting has closed, **When** anyone tries to change a vote through the club link,
   **Then** the change is refused with a message that voting has closed.
7. **Given** a participant who has listed a game, with or without an account, **When** they do
   nothing more, **Then** the game's teach answer is unanswered and the ballot saves as before;
   **When** they choose "Needs a teach" or "Knows the game", **Then** it is saved with the ballot
   and they can change or clear it until voting closes; the app never fills it in for them
   (FR-016d).

---

### User Story 2 - Organiser builds tables and publishes them (Priority: P1)

After voting closes, the organiser opens the Build tables screen on a laptop. No game has been chosen
yet: table building decides the games that run and the seats together. Whatever the strategy, the
screen shows each offered game's points and its voters. By hand, the night's default, the organiser
picks the games that run and drags participants onto tables (with button alternatives), opening any
game to see everyone who voted for it. With Borda, the screen also shows a draft of games and
seats, which the organiser adjusts. They preview and publish. Everyone gets a "tables
published" message, and the tables show on the club link, opened on the night.

**Why this priority**: Seating by hand from vote columns and comments is the organiser's main pain
and the vision's core promise (minutes, not an evening). With story 1 it completes the weekly cycle.

**Independent Test**: With a game night holding registrations and votes, an organiser builds tables
By hand and again with Borda, adjusts the draft, publishes, and a member sees the tables through the club link
without signing in.

**Acceptance Scenarios**:

1. **Given** voting has closed, **When** the organiser opens the Build tables screen, **Then** no game
   has been chosen and nobody is seated yet, and, before any strategy is run and under By hand, they
   see the offered games, each game's points, the unseated list and, for any game, everyone who voted
   for it with their rank for it and those who marked it OK (Voters by game).
2. **Given** the organiser builds tables with Borda and default points, **When** the draft appears,
   **Then** 1st, 2nd and 3rd choices score 3, 2 and 1, a game ticked OK scores 0.5, and 4th and lower
   ranks and unmarked games score 0, matching the sheet (SSBG's confirmed values); these are the points the screen already shows, and the draft
   holds the games that run with players seated in rounds by their own choices.
3. **Given** the organiser builds tables By hand, **When** they pick an offered game and its host,
   **Then** it becomes a table with the host seated, and they seat everyone else; this works with
   ranked ballots or with none.
4. **Given** participants not yet seated, **When** the organiser places them on tables, **Then** each
   is removed from the unseated list, each host sits at their own game, and no table exceeds its
   maximum players. When seating a table, the unseated list offers a filter "Voted for this game",
   on by default, showing only unseated people who ranked or marked OK that table's game; turning
   it off shows everyone unseated, since some may want no game in particular (decided by Martin
   2026-12-10). The tables being built are the page's main area, visible without scrolling; points
   and voters by game and the night's policies take little room until opened (Martin 2026-12-10:
   "too busy", board 16).
5. **Given** a table below its minimum or anyone unseated, **When** the organiser publishes,
   **Then** they are warned but may still publish.
6. **Given** draft tables, **When** the organiser has not clicked "Publish", **Then** no member sees
   the tables or gets a message; **When** they click "Publish", **Then** messages go out at once.
7. **Given** published tables, **When** the organiser changes seats, **Then** the changes stay a
   draft until they click "Publish" again, which notifies only people whose seat changed.
8. **Given** published tables, **When** a person opens the club link on that night without signing
   in, **Then** they see each table's game and players by first name only.
9. **Given** drafts from more than one table building strategy, **When** the organiser compares
   them, **Then** they can adopt one, adjust it and publish it.
10. **Given** STV is chosen or run on a night whose maximum ranks is 3 or fewer, **When** the
    organiser picks it, **Then** they are warned that it will likely leave many people unseated and
    are pointed to raising the limit, and may still go ahead.
11. **Given** the organiser has turned Keep-apart pairs on and listed two people as a pair, **When**
    they seat both at one table By hand, **Then** the seat shows a warning with the reason, the
    organiser may leave them there, and the override is in the audit trail; **When** they build
    tables with Borda, **Then** the two are never at the same table, and anyone the rule left
    unseated is listed on the draft with the reason (FR-043 to FR-045).
12. **Given** Newcomers off heavy games is on with a weight limit of 3.0 and a newcomer who did not
    rank a game of weight 3.6, **When** Borda builds tables, **Then** that seat is skipped and the
    newcomer is seated by their next choice; **Given** the newcomer ranked that game, **Then** the
    rule allows it (FR-046).
13. **Given** Newcomers at teaching tables is on and two tables a newcomer could join, one whose
    host chose "Willing to teach", **When** the organiser seats By hand, **Then** that table shows a
    hint for the newcomer; **When** Borda has one seat left that a newcomer and another person both
    want at that table, **Then** the newcomer gets it (FR-046).
14. **Given** a placement rule the organiser has turned off, or turned off for this night only,
    **When** tables are built, **Then** it has no effect and shows nothing (FR-043).

---

### User Story 3 - Host nominates games with BGG lookup (Priority: P1)

During the host call, a member nominates up to 3 games (nominating is what makes them a host; there is no "offer to host" step in Democracy), found by name or BGG
link, and marks one as preferred. No account is needed: a name-only member does it through the club
link, or an organiser does it for them. The game night page lists the offered games with
their BGG details and who has ranked each, and at what position.

**Why this priority**: Without offered games there is nothing to vote on; the cycle cannot run.

**Independent Test**: A signed-in member, and a name-only member on the club link, each nominate
three games by searching BGG; they appear on the
game night page with image, player count, playing time and weight.

**Acceptance Scenarios**:

1. **Given** the host call is open, **When** a member, signed in or name-only on the club link,
   searches a game by name or pastes a BGG link, **Then** they can nominate it and it shows with image, players (and best count),
   playing time, weight, BGG rating and a link to its BGG page, and its BGG mechanisms and
   description on hover or focus.
2. **Given** a host has 3 nominations, **When** they try to nominate a fourth, **Then** it is
   refused (limit is a club setting, default 3).
3. **Given** a host with several nominations, **When** tables are built, **Then** the host runs at
   most one game, and their preferred game wins a tie between their own nominations.
4. **Given** a host withdraws a nomination before voting closes, **When** tables are built,
   **Then** votes on the withdrawn game move to each voter's next choice.
5. **Given** a game whose playing time, plus the teach allowance when its host is "Willing to
   teach", runs past the venue's closing time, **When** it is nominated, **Then** the host sees a
   gentle hint and nothing is blocked (reworded 2026-12-09: it was a warning, with the allowance
   always added).
6. **Given** a person using only the club link, **When** they nominate for themselves or another
   name-only member, **Then** the nomination is saved and audited with the channel "open link" (the club link);
   they are not asked to sign in (changed 2026-12-09: before, they were asked to sign in).
7. **Given** an organiser, **When** they nominate a game for any member, **Then** it is saved as a
   proxy nomination, marked and audited.
8. **Given** a person without an account, **When** a screen holds a feature that needs one,
   **Then** the feature is shown locked and marked "Login required".
9. **Given** a host of an offered game, **When** they add a tutorial link, **Then** it shows with
   the game on the game night page and on the game's table once tables are published. The link is
   also kept on the game in the club's Library, so the next time anyone offers that game the
   tutorial link is filled in already; the host can change it for their nomination, and a change
   becomes the game's link for later nominations (decided by Martin 2026-12-10: "Once its added to
   the game subsequent selections will have the video pre populated").
10. **Given** a new nomination, **When** the host does nothing more, **Then** its teaching choice
    is "Watch a video"; **When** the host, or an organiser for them, sets "Willing to teach" or
    "Must watch a video", **Then** that shows with the game on the vote screen, the game night page,
    the Build tables screen and the published tables on the club link, and nobody is stopped from voting for it or being
    seated at it (FR-012b).

---

### User Story 4 - Join the club from the club link, sign-in optional (Priority: P2)

A new member opens the club link, sees the club, types their name (or picks it from the list of
name-only members) and joins as a name-only member, landing on the list of game nights; no sign-in is
asked for. "Sign in instead" is offered: signing in with a one-time code sent to their email (or
Google or Microsoft) joins them with an account, which only protects their own entries. An organiser
can merge a name-only member into an account, and a signed-in member can claim their own name-only
record once, the first time they open a night (FR-006a).

**Why this priority**: Organisers need accounts, but members, hosts included, can take part without
one, so this follows the club link stories.

**Independent Test**: A tester with no account opens the club link, types a name and joins, and
sees the game nights; another chooses "Sign in instead", receives an email code, signs in and
joins; no password is ever asked for.

**Acceptance Scenarios**:

1. **Given** the club link, **When** a person with no account enters their name, **Then** they
   become a name-only member and see every upcoming game night, with no sign-in.
2. **Given** the club link, **When** a person chooses "Sign in instead" and signs in with an
   emailed one-time code, **Then** they become a member without creating a password.
3. **Given** a name-only member who later makes an account, **When** an organiser merges the two,
   **Then** past registrations and votes belong to the account. (The member can also do this
   themself once, scenario 10.)
4. **Given** an organiser on the Members screen, **When** they reset the club link (after confirming),
   **Then** the old link, and every browser it remembered, stop working at once, and the new link works.
5. **Given** an organiser on the Members screen, **When** they choose "Make organiser" for a member
   with an account, **Then** that member becomes an organiser and can open the organiser pages on
   their next request; a name-only member's "Make organiser" is disabled with the reason (FR-042).
6. **Given** a club with exactly two organisers, **When** an organiser chooses "Step down to member"
   for either, **Then** it is refused with "The club must keep at least two organisers"; with three,
   one can step down, themself included (FR-042). (MCP: the same journey moment as a tool once the
   MCP host exists, T120.)
7. **Given** a browser that is not signed in and has neither the club link nor its cookie, **When**
   it opens the bare site address, **Then** it shows the public home page: the club's logo and
   name, "Sign up for game night and pick the games you'd like to play. No account needed.", the
   three steps (Find the link, Add your name, Find your table), the message to get the link from an
   organiser and "Sign in", and no game nights or actions (FR-001c, FR-001d).
8. **Given** a club link that has been reset, **When** a person opens "Sign in instead" on the old
   link, **Then** they land on a notice page in the club's theme that says the link is no longer
   valid and to ask an organiser for the latest one, with a way back to the home page (FR-038a).
9. **Given** an address with nothing there, **When** a person opens it, **Then** they see "Page not
   found" in the club's layout, answered as not found (404); **Given** a page that needs an
   account, **When** a person who is not signed in opens it, **Then** they see "Sign in first" with
   a Sign in button (FR-038a).
10. **Given** a signed-in member whose account is not linked to a name-only member, **When** they
   open a night for the first time, **Then** they are asked "Are you one of these people?" with the
   club's name-only members and "None of these, I'm new"; picking a name merges that name-only
   member into their account (sign-ups, votes and nominations; the account's entry wins where both
   have one; audited; organisers get a notice), and they land on the night as "You"; choosing
   "None of these, I'm new" ends the step; either way the step never shows again. Accounts are
   never listed or claimable, and an organiser can undo a self-merge (FR-006a).
11. **Given** a signed-in member, **When** they open the club link or a night, **Then** they never
   see the "Join the club" name step (FR-006a).

---

### User Story 5 - Reminders that carry the link (Priority: P2)

Account holders get emails at each phase ("nominations open", "voting open", "voting closes soon",
"tables published", "your seat changed"). The organiser copies a ready-made WhatsApp reminder that
carries the club link, the only reminder name-only members get.

**Why this priority**: Many members forget to sign up; reminders drive participation, which the
leading measures track.

**Independent Test**: With a game night in voting, an account holder receives "voting closes soon"
by email with a one-click link, and the organiser copies a reminder containing the club link.

**Acceptance Scenarios**:

1. **Given** a phase opens, closes or, where its close is scheduled, is about to close, **When** an
   account holder has email on,
   **Then** they receive the message with a link straight to the relevant screen.
2. **Given** the organiser screen, **When** the organiser copies the WhatsApp reminder, **Then** it
   states what is due, and when if a close is scheduled, and contains the club link.
3. **Given** a member who turned a message type off, **When** that message is due, **Then** they do
   not receive it.

---

### User Story 6 - Game night series and one-off nights on the sheet's cycle (Priority: P2)

The organiser sets up the club's defaults once (default venue, closing time, tables, time zone,
default selection mode) and one or more series, each with its own recurrence, venue and selection
mode (SSBG: Monday with Democracy, Thursday with another mode), and can add one-off nights. Each
series' next night opens on time. Each series and night chooses how nominations and voting close (the phases are the
selection mode's; there is no registration phase): when the organiser decides (the default, and SSBG's way) or on an automatic
schedule. The organiser can always close a phase, extend it or reopen it before publishing.

**Why this priority**: The cycle must run each week without manual set-up, but a single night can
be created by hand for the first test weeks.

**Independent Test**: With a weekly Monday series and a weekly Thursday series using different
settings, one closing by hand and one on a schedule, each series' next night is created with its own
settings snapshot; the first series' phases close only when the organiser closes them, and the
second's open and close at the configured times, including across the clocks changing.

**Acceptance Scenarios**:

1. **Given** a weekly series, **When** the current night closes, **Then** the next one opens and the
   club page shows one night per series to act on, plus any one-off nights.
2. **Given** a phase whose close is scheduled, **When** its deadline passes, **Then** the phase closes
   within a minute, and running the check twice changes nothing more. **Given** a phase that closes
   when the organiser decides (the default), **When** any amount of time passes, **Then** it stays
   open until the organiser closes it, and the next phase then opens.
3. **Given** a game night, **When** the organiser skips, cancels or moves the date, **Then**
   registered members are notified.
4. **Given** a night with no capacity limit (the default), **When** any number of people register,
   **Then** none is refused. **Given** a club that has set a limit and registrations reach it,
   **When** another person registers, **Then** they are told the night is full (the reserve list
   arrives in feature 002).

---

### User Story 7 - The night runs without the app (Priority: P3)

The organiser exports registrations and tables as CSV and as a printable list, so the night can run
on paper if the app fails.

**Why this priority**: The organiser's "must not break" condition and principle IV; needed before
the parallel run, but used rarely.

**Independent Test**: The organiser downloads both exports for a published night and runs it from
paper.

**Acceptance Scenarios**:

1. **Given** a game night, **When** the organiser exports registrations, **Then** a CSV and a
   printable list contain every participant's name and votes.
2. **Given** published tables, **When** the organiser exports tables, **Then** each table's game,
   host and players are included.

---

### Edge Cases

- Two people with the same name use the club link: a new name that matches an existing member's
  name is refused until the person adds an initial or nickname, and the name list shows it.
- A host's game does not run: the host is seated by their own votes like any participant.
- Two hosts nominate the same game (normally only at the organiser's request): both run if votes support two tables; otherwise the host whose
  other nomination is better supported runs that one.
- A participant registers but never votes: under By hand and STV they go on the unseated list for
  the organiser to place. Under Borda they are placed last, by their ranking algorithm; the ranking
  algorithms arrive in a later feature, so in this slice Borda leaves them on the unseated list too.
- BGG is slow or unavailable: nominating from games already looked up still works, and the host is
  told to retry a new search.
- An organiser changes a registration, vote or seat after a deadline or after publishing: allowed
  and audited (principle III).
- The club link leaks: the organiser resets it; the old link stops working at once.
- Too few nominations for the expected numbers: the organiser is alerted while the host call is open.
- More hosts than tables (SSBG often has 13 hosts for 10 tables): the organiser decides how many
  games run; a strategy proposes a number and the organiser can change it. Hosts whose game doesn't
  run are seated by their own votes.
- The organiser builds tables a second time, or with another strategy: the new result is another
  draft to compare; the adopted draft changes only when they adopt one.
- Under STV every game a voter listed drops out: they go on the unseated list for the
  organiser. After voting closes, STV may be used only if the collected ballots contain no OK marks (T254, approved 2026-12-11); otherwise show the incompatibility reason and refuse preview/adoption.
- A host never opens the vote screen: their default picks (their own nominations) stand.
- Filters that match no game: the list says so and offers to clear them.
- Fewer than two organisers: the club cannot remove its second-to-last organiser.
- A returning member without an account uses a new device and types their name afresh instead of
  picking it from the list: they get a new person record, so the app flags them as a newcomer (a
  false positive). The name picker encourages picking an existing name; an organiser can unmark
  them or merge the duplicate person; and the flag is only a hint for placement rules, never a
  block on the person. A signed-in member is always matched to their own person record, so this
  never happens to them.
- A hard placement rule leaves someone with no seat they may take (for example every game they
  ranked holds their keep-apart pair): they go on the unseated list, and the draft lists the rule
  and its reason for the organiser, who can seat them anywhere.
- Two soft placement rules disagree about a contested seat: the rule earlier in the organiser's
  order wins.
- A placement rule involves a table's host (for example the host is half of a keep-apart pair): the
  host stays at their own game and the rule applies to the other person.
- A host sets "Must watch a video" and gives no tutorial link: it is allowed; players find their
  own video.
- A voter says "Needs a teach" for a game whose host chose "Must watch a video": both stand and
  nothing is blocked; the host sees the count and the organiser sees it on Voters by game.
- A newcomer says "Knows the game" for a game: their answer counts for that game, so Newcomers at
  teaching tables does not prefer its table for them; Newcomers off heavy games is unchanged.
- A voter's listed game is withdrawn, or they unlist it: its teach answer goes with it.
- Someone opens an address with nothing there, or an old link after the club link was reset: they
  get "Page not found" or the notice that the link is no longer valid, in the club's theme, with a
  way back to the home page (FR-038a).
- A theme has no logo (the neutral theme): the header keeps the club's initials and the centred
  pages show no logo.

## Requirements *(mandatory)*

### Functional Requirements

**Club link and identity**

- **FR-001**: The club MUST have one link, the club link, that stays the same until an organiser
  resets it and grants everything that needs no sign-in: anyone with it can register a name, offer
  to host and nominate games (with BGG search), rank games, withdraw, see published tables, and
  change the entries of name-only members, without an account. It MUST be the full attendee system:
  it MUST show every upcoming game night (all series and one-offs) and let the person register for,
  nominate and host for, and vote on any of them. It is also the invite link (FR-006). The person's name MUST be entered or picked once
  and remembered in their browser (a name-only member id, never an account).
- **FR-001c**: The link is the key. A browser that arrived through the link MUST keep a protected
  first-party cookie, bound to the link's current version, that lets it in from the home page on
  later visits; resetting the link MUST end that. The bare site address, opened with
  neither the cookie nor a link by someone not signed in, MUST show the club and a message to get
  the link from an organiser, plus "Sign in", and no game nights or actions. Decided 2026-12-11
  (Martin, "Take recommendations"): FR-001c stands, so a visitor sees no nights and no night links;
  board 23's "Coming up" becomes a single line, "Next night: <date>", with no link.
- **FR-001d** (design: [board 23](../../docs/design-canvas/Welcome.dc.html), phone [board 23b](../../docs/design-canvas/WelcomePhone.dc.html), approved 2026-12-10: "23 - approved (each of the links needs configured. maybe we can save markdown and links?"; its [TBD]s are open, plan NM-38): (Built 2026-12-09.) That public home page MUST be a centred page in the shared
  layout and the club's theme: the club's logo where its theme has one, the club's name, the line
  "Sign up for game night and pick the games you'd like to play. No account needed.", and three
  steps. **Find the link**: the organisers share the club's link in the WhatsApp group, and it
  stays the same unless they reset it. **Add your name**: open it, add your name and pick the games
  you'd like to play. **Find your table**: when the tables are ready, open the same link to see
  where you're sitting. It MUST offer "Sign in" for people who host or organise with an account.
  A signed-in person sees their own pages there instead.
- **FR-001e** (decided 2026-12-10, from Martin's words on board 23: "each of the links needs
  configured. maybe we can save markdown and links?"): The public welcome page's text and its links
  MUST be configurable. An organiser MUST be able to edit, in Club settings, the welcome page's text, saved as
  markdown, and its list of links (each a label and an address); the page shows what was saved. The
  links drawn on board 23 stand in for the configured ones. The editor is in Club settings, edited by organisers (decided by Martin 2026-12-10, "accept recommendations"; closes plan NM-37). It is read and saved
  through `GET · PUT /api/club/welcome` and the tools `get_welcome_content` and `set_welcome_content`
  (built, T246). The markdown is shown safely: everything typed is encoded, so no HTML gets through, and a
  link is made only to an `https:`, `http:` or `mailto:` address. Parity applies (M117). Decided by Martin
  (2026-12-11, plan NM-38): a visitor sees no nights, only "Next night: <date>", the next scheduled night's
  date, with no link (FR-001c wins over board 23's "Coming up"); Club settings has two optional fields,
  Cost (shown as an About fact, board 23's "Free") and Map link (an `https:` or `http:` address, shown as
  About's Map link) (M118, T247). As built: both are saved with the welcome text through the same operation and tools.
- **FR-001b** (design: no board yet; not built until Martin approves one): A feature that needs an account MUST still be shown to a person without one, locked
  and marked "Login required". Registering, hosting, nominating and voting MUST never need an
  account.
- **FR-001a**: A new name that matches an existing member's name MUST be refused until an initial
  or nickname makes it unique; the name list MUST show names in that form.
- **FR-002** (design: [board 1](../../docs/design-canvas/Main.dc.html)): Registering through the club link MUST take no more steps than typing a name into the
  sheet: open the link, enter or pick a name, register.
- **FR-003**: Entries of members who have an account MUST be changeable only by that member signed
  in, or by an organiser.
- **FR-004** (design: [board 8](../../docs/design-canvas/Dashboard.dc.html)): Organisers MUST be able to see and copy the club link, and reset it (after confirming);
  resetting MUST stop the old link and every cookie bound to it at once.
- **FR-005**: Members MUST be able to sign in with a one-time email code, Google or Microsoft; the
  system MUST NOT store passwords.
- **FR-006** (design: [board 1](../../docs/design-canvas/Main.dc.html)): The club link, which is the invite link, MUST NOT require sign-in: a person enters or picks their name and
  joins as a name-only member, with "Sign in instead" offered. Organisers MUST be able to share the club link, add a name-only member, register,
  nominate and vote for them by proxy (marked and logged), and merge a name-only member into an
  account.
- **FR-006a** (decided 2026-12-10; no board yet; its look decided 2026-12-11, replacing "a simple
  list"): A signed-in member whose account is not linked to a name-only member MUST get a one-time
  step the first time they open a night: "Are you one of these people?", a short card over the night
  page (never above the whole night) with a "Type your name" search first, 3 to 5 suggested name-only
  members closest to the sign-in name before any typing, "None of these, I'm new" always visible,
  and a confirm on pick ("You're {name}? Your past sign-ups and votes become yours."). It MUST NOT
  show the full list of names at once. A member whose account is already linked MUST NOT see it. Picking a name MUST merge that name-only member into the
  account by the organiser merge's rules (past sign-ups, votes and nominations become the
  account's; where both have an entry the account's wins; recorded in the audit trail). Choosing
  "None of these, I'm new" MUST end the step for good; after either choice the step MUST NOT show
  again, and the person lands on the night as themselves ("You"). Only name-only members MAY be
  claimed, never an account. Organisers MUST get a notice of each self-merge, and an organiser MUST
  be able to undo one. A signed-in member MUST NOT be shown the "Join the club" name step, which is
  only for a browser with no name and no account. Operation `POST /api/me/claim-name`
  `{ personId | none }`, tool `claim_name`; an organiser undoes it with "Undo merge" on that person's row in Members (board 10), `POST /api/members/{id}/undo-merge` and MCP tool `undo_member_merge`; events `NameClaimed` and `NameClaimUndone`, in the audit trail like the organiser merge; organisers get a line on the organiser dashboard until dismissed and an email through Notifications (each can turn it off); the dashboard's lines are `GET /api/members/claims` and `DELETE /api/members/{id}/claim-notice`, with the MCP tools `list_name_claims` and `dismiss_name_claim`, kept for parity (Martin, 2026-12-10; confirmed by Martin 2026-12-11, "Take recommendations", M119). Decided 2026-12-10 (NM-29). A person claims one name only; any other name-only entries of theirs are merged by an organiser from Members (decided 2026-12-10, NM-33). Undo merge MUST be a full undo (decided by Martin 2026-12-11, "Take recommendations"): each module keeps a MergeRecord, and on undo both people come back whole, with any clashing entries kept, so nothing is lost.
  As built (2026-12-11, live fix): "not linked to a name-only member" means an account that is new to
  the club. An account that already is a club person counts as answered and never gets the step: a
  test account link (a scenario or imported person turned into an account, keeping its id and history)
  and an account that any name-only member was merged into (an organiser merge or a self-merge). This
  is worked out when the step is read, not stored, so accounts already in a live database need no data
  change; a claim by such an account is refused like a second answer. The list itself is unchanged:
  name-only members only, never accounts, so a linked test account's own name is never on it.
  As built (2026-12-11, UX-0003, NM-29 updated): the step is a short card over the night page (a bottom
  sheet on a phone), not a section above the night. "Type your name" comes first, with matches as the
  person types (at most 8); before any typing it suggests up to 5 name-only members closest to the account's
  sign-in name (same first name, then shared words, then a shared start, then edit distance of the first
  names; names with nothing in common are not suggested). The whole list is never shown or returned.
  "None of these, I'm new" is always visible. Picking a name asks first: "You're {name}? Your past sign-ups
  and votes become yours." `GET /api/me/claim-name?q=` and `claim_name`'s `query` carry the search.
- **FR-007**: A name-only member MUST need only their name. An account uses name and provider/subject
  identity, with an optional separate notifications email (FR-027b, 2026-12-11). Approved optional
  BGG/BGA usernames MUST NOT become registration requirements; no additional mandatory profile
  data or passwords are introduced by these decisions.

**Game night and phases**

- **FR-008** (design: [board 11](../../docs/design-canvas/ClubDefaults.dc.html), [board 12](../../docs/design-canvas/Series.dc.html)): Organisers MUST be able to set up the club's defaults (default venue, closing time,
  an optional capacity limit (none by default), an optional table limit (none by default), time
  zone, default selection mode and its
  settings), any number of game night
  series (each a recurrence with its own venue, times, table limit and selection mode, defaulting
  from the club), and one-off game nights.
- **FR-009** (design: [board 12](../../docs/design-canvas/Series.dc.html)): The system MUST open each series' next game night automatically and run the phases its
  selection mode's stages contribute (for Democracy: host call, voting). Each series and night MUST
  choose how nominations and voting close (there is no registration phase, decided 2026-12-09; the
  choice is a setting of the selection mode): when the organiser decides (the default),
  or on a schedule in the club's time zone. A phase that closes when the organiser decides MUST stay
  open until they close it; the next phase opens when it closes. No close time may be fixed in code
  or set as a default.
- **FR-010** (design: [board 14](../../docs/design-canvas/NightControl.dc.html), [board 15](../../docs/design-canvas/NightControlPhone.dc.html)): Organisers MUST be able to close a phase, extend it, or reopen it before tables
  are published, whichever way it closes, and to skip, cancel or move a date.
- **FR-011**: A game night MUST have no capacity limit by default, and a registration MUST never be
  refused when no limit is set. A club MAY set a limit (for the club, a series or one night); only
  then MUST registrations beyond it be refused with a clear message in this slice (the reserve list
  arrives in feature 002).
- **FR-048**: (Decided 2026-12-09; not built in this slice as first written, where a registration
  is Going or withdrawn. It is built after the first slice; decided 2026-12-09.) The Maybe answer MUST be
  an optional club setting, off by default; with it off a person registers or withdraws as before
  and no Maybe is offered or counted. With it on, a registration MUST be
  one of Going, Maybe or Can't make it, and the person MUST be able to change it. The game night
  page MUST show the counts, against the capacity limit where one is set, for example "2/36
  attending, 0 maybe". Decided 2026-12-09 (the proposal, accepted): a Maybe MUST NOT hold a place or count against a
  capacity limit, MUST NOT count towards the number of hosts drawn, and MUST NOT earn a raffle
  ticket; a Maybe MUST be able to switch to Going at any time while places remain; and a Maybe MUST
  NOT be seated, by a strategy or on the unseated list, until they say Going. Where the club turns
  the setting off, people who answered Maybe MUST stay Maybe until they change it, and no new Maybe
  may be taken. A Maybe MUST NOT vote or nominate (decided 2026-12-09): people sign up to a night,
  so only those signed up (Going) vote and nominate.
- **FR-047**: (Decided 2026-12-09; feature 002, with Sortition and Players claim
  seats; not in this slice.) A club, series or night MUST be able to turn on a standing open table: a
  table with no host and no game that any registered participant can join, for drop-ins and casual
  play, under any selection mode. It sits alongside the walk-in and open-seat rules and replaces
  neither. Proposed, to confirm: off by default; it is not one of the games that run, so a table
  limit does not count it and no strategy seats anyone there on its own; a participant who is
  Going joins or leaves it themself, and an organiser can seat anyone there.
- **FR-049**: (Decided 2026-12-09; feature 002, with Raffle; not in this slice.) On a night that draws hosts by
  raffle, each member MUST be able to see their own ticket count; the night page MUST explain in
  plain language how hosts are drawn, taken from the Raffle strategy's own sentence and settings;
  and once the draw is done the page MUST show every entrant's ticket count as it stood at the
  draw. Before the draw a member sees only their own count.

**Nominations**

- **FR-012** (design: [board 1](../../docs/design-canvas/Main.dc.html) with [board 7](../../docs/design-canvas/Nominate.dc.html) in place): Members, name-only or with an account, MUST be able to nominate up to N games (club setting, default 3)
  during the host call, found by name or BGG link, and mark one as preferred. No account is needed:
  a name-only member MUST be able to nominate through the club link, and an organiser MUST be able
  to nominate for any member (proxy, marked and logged). A name-only host's nominations can be
  changed through the club link, like their other entries; an account holder's only by that member
  or an organiser (FR-003).
- **FR-012c** (design: [board 1](../../docs/design-canvas/Main.dc.html) with [board 7](../../docs/design-canvas/Nominate.dc.html) in place) (decided by Martin 2026-12-10): While nominating, a host MUST be able to see what the
  other hosts are offering for that night: each game already nominated and who is hosting it.
  Hosting happens on the night's page: "Host games" there adds the host's games beside everything
  else on the night (other hosts' games and who picked them). There is no separate hosting page;
  `/host-call` goes to the current night's page (task T231). Decided 2026-12-10: the "Host games" button is in the "Coming along?" card and opens the BGG search and the host's nominations in place, above "Games offered". Decided 2026-12-10 (board 7 approved): the games in the host's search and list MUST show as the shared game card with its full information, and expansions MUST NOT be listed as games to host (an expansion is added to a base game, FR-037).
- **FR-012d** (design: [board 1](../../docs/design-canvas/Main.dc.html) with [board 7](../../docs/design-canvas/Nominate.dc.html) in place) (decided by Martin 2026-12-10: "I should be able to add games that I cant find on
  BGG"): A host MUST be able to nominate a game that isn't on BoardGameGeek (task T232). Decided
  2026-12-10 (NM-28): the host MUST enter a name, minimum and maximum players, and playing time, and
  MAY give a weight, a link and a picture. It MUST show on the same game card, with a "Not on BGG"
  label in place of the BGG link and rating, and a plain placeholder when there is no picture. It
  MUST be saved in the club's games (Library: a Game with no BGG id), so anyone can nominate it
  again; its host MUST be able to edit it; the BGG refresh MUST skip it. A placement rule that uses
  weight MUST NOT apply to it when no weight is given, and Build tables MUST show the organiser a
  hint that the game has no weight. Decided 2026-12-10: the host reaches this form from a "Not on BGG? Add it yourself" link in the game search.
- **FR-012a** (design: [board 1](../../docs/design-canvas/Main.dc.html) with [board 7](../../docs/design-canvas/Nominate.dc.html) in place): A host, or an organiser for them, MUST be able to add a tutorial link to a game they
  offer. It MUST show with the game on the game night page and, once tables are published, on its
  table, the tables on the club link included.
- **FR-012b** (design: [board 1](../../docs/design-canvas/Main.dc.html) with [board 7](../../docs/design-canvas/Nominate.dc.html) in place): Each nomination MUST have a teaching choice: "Watch a video" (the default, with the
  tutorial link as the video when one is given), "Willing to teach" or "Must watch a video". The
  host, or an organiser for them, MUST be able to set it, with or without an account. It MUST show
  with the game on the vote screen, the game night page, the Build tables screen and the published
  tables on the club link. It is a suggestion only: the system MUST NOT refuse or block any vote, claim, seat
  or nomination because of it, and MUST NOT require a tutorial link for any choice.
- **FR-013** (design: [board 1](../../docs/design-canvas/Main.dc.html), [board 2](../../docs/design-canvas/EditPicks.dc.html)): Each offered game MUST show image, player count and best count, playing time, weight
  and BGG rating, and link to its BGG page, from cached BGG data. Its BGG mechanisms and description
  MUST show on hover and on keyboard focus, and on a phone from a tap.
  (Added 2026-12-11; board 32 approved by Martin 2026-12-11.) Each game MUST also show its game type(s), BGG's
  subdomains (Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, Children's), read
  from the subdomain ranks in the cached BGG data; a game can have several. A BGG game with none shows
  "Unclassified"; a game not on BGG takes its types from whoever adds or edits it.
- **FR-014** (design: [board 1](../../docs/design-canvas/Main.dc.html) with [board 7](../../docs/design-canvas/Nominate.dc.html) in place): The system MUST show a gentle hint, and MUST NOT block, when a game's playing time
  passes the venue's closing time; the teach allowance is added only when the host is "Willing to
  teach" (reworded 2026-12-09: it was a warning, with the allowance always added). No time is
  enforced. Where likely players said "Needs a teach" (FR-016d), the hint MAY say how many, since a
  teach is then likely.
- **FR-015** (design: [board 1](../../docs/design-canvas/Main.dc.html) with [board 7](../../docs/design-canvas/Nominate.dc.html) in place): Hosts MUST be able to withdraw or swap nominations until voting closes; votes on a
  withdrawn game MUST move to each voter's next choice.

**Voting and table building**

- **FR-016** (design: [board 2](../../docs/design-canvas/EditPicks.dc.html), [board 3](../../docs/design-canvas/Phone.dc.html)): Participants MUST be able to rank up to K offered games (a setting of the Ranked choice strategy, default 3;
  a person may also sign up with no picks, decided 2026-12-09) and mark others OK or no; games left unmarked are neither; ranking MUST work by drag
  and by buttons.
- **FR-016d** (design: [board 2](../../docs/design-canvas/EditPicks.dc.html), [board 3](../../docs/design-canvas/Phone.dc.html)): For each game a participant lists on their ballot (ranked, or marked OK), they MUST
  be able to say "Needs a teach" or "Knows the game". It MUST be optional and unanswered by default,
  MUST work with or without an account and on every night, and MUST NOT be needed to save a ballot.
  The voter always chooses: the system MUST NOT set or change the answer itself. A host MUST see,
  for each of their own games, how many of its likely players (those who listed it; after
  publishing, those seated at it) said "Needs a teach", as a count. Voters by game and the Build
  tables screen MUST show each voter's answer to organisers. The answer MUST NOT change any game's
  points, choose a game or block a vote, claim or seat. It is not shown beside people's picks on
  the game night page or with the published tables on the club link.
- **FR-016e**: (Later releases, with play history and BGG plays.) For a signed-in member the vote
  screen MUST be able to offer, beside the choice, how many times they have played the game and how
  long ago (for example "played twice, last 5 years ago"), and MAY add a suggestion. It is an offer
  only and MUST NOT set the answer. Nothing is offered in this slice.
- **FR-016a** (design: [board 2](../../docs/design-canvas/EditPicks.dc.html), [board 3](../../docs/design-canvas/Phone.dc.html)): A host's picks MUST default to their own nominations, preferred game first, until the
  host changes them; they count as the host's ballot at table building, and the game night page MUST show
  them as defaults. Voting for their own games MUST NOT be required: a host MUST be able to replace
  the defaults with any offered games.
- **FR-016c** (design: [board 1](../../docs/design-canvas/Main.dc.html) with [board 7](../../docs/design-canvas/Nominate.dc.html) in place): A host MUST be able to see the points for their own offered games (FR-022's points),
  and no one else's.
- **FR-016b**: Voting MUST only collect ballots. No game is chosen and nobody is seated while
  voting is open or when it closes; ballots are assessed at table building (FR-019 to FR-021). A
  game's points are a view of the ballots (FR-016c, FR-022) and decide nothing. The app MUST NOT
  collect free-text comments; OK marks stay. On a
  night that starts as STV the OK and no marks MUST be hidden, so the ballot is the
  ranked list of wanted games only; every other night keeps them.
- **FR-017** (design: [board 2](../../docs/design-canvas/EditPicks.dc.html), [board 3](../../docs/design-canvas/Phone.dc.html)): Participants MUST be able to change votes until voting closes.
- **FR-018** (design: [board 1](../../docs/design-canvas/Main.dc.html)): The game night page MUST show everyone registered and each person's ranked picks (1st, 2nd,
  3rd), first names only, and, for each offered game, its host and who ranked it and at what position,
  updating live. The viewer's own row MUST come first, the list MUST be searchable by name or game,
  and hosts MUST be marked as hosting.
- **FR-018a** (design: [board 1](../../docs/design-canvas/Main.dc.html), [board 2](../../docs/design-canvas/EditPicks.dc.html), [board 3](../../docs/design-canvas/Phone.dc.html)): On the game night page and the vote screen, people MUST be able to search the offered
  games by game, host or player; filter them by complexity band, game type (FR-013; added 2026-12-11, also on Collection and every
  other game list using the shared game finder), host and BGG mechanism, choosing
  several in each (a game matches any choice within a filter and every filter used); and sort them by
  most wanted, by host or by name. The list MUST say how many games are shown.
- **FR-019** (design: [board 16](../../docs/design-canvas/BuildTables.dc.html)): Each night MUST offer one or more table building strategies, with one as its default,
  chosen by the organiser; Democracy's default is By hand, with Borda and STV also offered. This slice builds By hand (the organiser picks the games that run and
  seats everyone; any ballot or none) and Borda (stack-ranked ballots only; default points 3, 2, 1
  for 1st to 3rd, 0 for 4th and lower, 0.5 for a game explicitly ticked OK and 0 for an unmarked
  game, which are SSBG's confirmed values and a club setting; it picks the games that run by points, then seats hosts at their own game and participants
  in rounds by first, second and third choice, then games ticked OK; the placement rules that are
  on apply to each seat, FR-045) and STV (stack-ranked ballots only, as FR-019b; decided 2026-12-09: STV is a slice 1
  strategy, built and offered). Players claim seats
  is feature 002 and shows as unavailable. A ballot type rules out only the strategies that need a
  different ballot.
- **FR-019a**: Every strategy MUST produce a draft that the organiser can adjust and publish. The
  organiser MUST be able to run any strategy the night offers that its collected ballots allow, and
  to run more than one and compare the drafts (FR-041). Each run MUST be recorded in the audit trail
  with its strategy, the seed of any draw and the actor.
- **FR-019b**: (In this slice since 2026-12-09; first written for feature 002.) Under STV a game's quota MUST be its seat limit, its maximum players
  (the host's maximum, or BGG's if none is set); a surplus MUST move as whole people; a final tie
  MUST go to a logged, seeded draw; a voter with no listed game left MUST go on the unseated list;
  each host's offer MUST count as its own table. Superseding the earlier ignore-OK rule, the
  approved 2026-12-11 T254 decision requires STV to be shown unavailable, with a reason, when
  the collected ballots contain OK marks; preview and adoption MUST refuse that incompatible
  ballot set. No ballot is changed to make it compatible. With ranked ballots and no OK marks,
  a night MAY switch to STV after voting closes. STV MUST NOT be restricted by the rank limit: when it is chosen or
  run on a night whose maximum ranks is 3 or fewer, the organiser MUST be warned that it will likely
  leave many people unseated and pointed to raising the limit. A night MUST be able to switch to
  STV once voting has closed when the collected ballots are compatible. A person a hard placement rule blocks from a game MUST NOT stay at
  it and MUST transfer to their next choice; soft placement rules MUST break ties for who stays at
  a full game, in the organiser's rule order, before the seeded draw (FR-045).
- **FR-020**: Table building MUST give the same result whatever order ballots arrive in; where a
  strategy draws lots, the same ballots and the same seed MUST give the same result.
- **FR-021**: Table building MUST decide the games that run together with the seats: at most one
  game per host and, under Borda and STV, only games that can reach their minimum players. The
  organiser decides how many games run: Borda and STV MUST propose a number in their draft, and the
  organiser MUST be able to set or change it on the Build tables screen and build again. The
  number of hosts does not fix it. A club MAY set a table limit (none by default: as many tables as
  it likes); where one is set, no more games run than it allows. A table limit MUST NOT limit the
  players at a table: it is not a seat limit. No strategy may require full tables. When two of a host's nominations both qualify, only the
  host's preferred one runs; if neither is preferred, the higher-scoring one runs. Seating owns the
  games that run, and Selection publishes no chosen games. By hand the organiser picks them, as
  many as they choose, within the limit of one game per host and the table limit where one is set.
- **FR-021a** (design: [board 11](../../docs/design-canvas/ClubDefaults.dc.html), [board 12](../../docs/design-canvas/Series.dc.html)): The points per rank and for OK MUST be club settings that each series and night starts
  from; the organiser MUST be able to customise them for a night, and the night's values MUST be
  snapshotted with its settings.

**Seating and publishing**

- **FR-022** (design: [board 16](../../docs/design-canvas/BuildTables.dc.html)): The Build tables screen MUST show, under every strategy, By hand included, and before
  any strategy is run, the games that run, the unseated list, each offered game's points (worked out
  from the ballots with the night's points per rank, FR-021a) and Voters by game: for any offered game,
  everyone who voted for it, each person's rank for it, those who marked it OK, each voter's teach
  answer with a count of those who said "Needs a teach" (FR-016d) and whether they are
  already seated, with a way to seat them from there. It MUST show the
  number of games that run, as the strategy proposed it, and let the organiser set or change it.
  The points are on the shared screen, so Borda brings no points table of its own. It MUST also
  show each game's teaching choice (FR-012b), each seat's placement rule warnings and hints, and
  the list of what a strategy could not satisfy (FR-045).
- **FR-022a**: (With the library, a later feature.) Beside a game with more voters than it can seat,
  the Build tables screen MUST list the other members who own it, so the organiser can ask one to
  host another table. Until the library is built nothing is listed.
- **FR-022b**: The system MUST flag newcomers automatically: a person counts as new for the first N
  game nights of their person record (a club setting, default 3). An organiser MUST be able to mark
  or unmark any member as new. The mark is Membership's, kept in one place. The Build tables screen
  MUST flag newcomers, on the unseated list, in Voters by game and at tables. The flag is a hint for
  placement rules and MUST NOT block the person from anything. The warning for a newcomer at a game
  above the weight limit, and Borda not placing them there unless they ranked it, are now the
  placement rule Newcomers off heavy games (FR-046; changed 2026-12-09, when the weight limit also
  moved from the club's settings to that rule's). Known limitation: a person without an account who
  types their name afresh on a new device gets a new person record and is flagged; the name picker
  MUST offer existing names first, and an organiser can unmark them or merge the duplicate. A
  signed-in member is always matched to their own person record. Organisers are not flagged as
  newcomers automatically (decided 2026-12-10, as built); an organiser can still be marked by hand.
- **FR-023** (design: [board 16](../../docs/design-canvas/BuildTables.dc.html)): The organiser MUST be able to seat participants by drag and drop and by buttons; each
  host MUST be seated at their own game; no table may exceed its maximum.
- **FR-024** (design: [board 16](../../docs/design-canvas/BuildTables.dc.html)): Tables MUST stay a draft, unseen by members, until the organiser explicitly clicks
  "Publish"; the organiser MUST be able to preview what each member will see first. Notifications
  go out on the click. Changes after publishing MUST stay a draft until "Publish" is clicked again,
  which notifies only people whose seat changed. There is no timed undo.
- **FR-025** (design: [board 16](../../docs/design-canvas/BuildTables.dc.html)): Publishing MUST warn about unseated participants, tables below minimum and seats
  that break a hard placement rule, without blocking.
- **FR-026** (design: [board 4](../../docs/design-canvas/Tables.dc.html)): Published tables MUST be seen, read-only, by anyone with the club link, opened on the
  night, showing first names only and needing no sign-in (reworded 2026-12-09 for the one club
  link: it was "a signed, expiring, read-only link"; the club link is signed and does not expire,
  it stops only when an organiser resets it). Decided 2026-12-10 (board 4 approved): the published
  tables MUST reuse the tables view of Build tables (board 16) and MUST show more than one column on
  wider screens.
- **FR-027** (design: [board 14](../../docs/design-canvas/NightControl.dc.html), [board 16](../../docs/design-canvas/BuildTables.dc.html)): Organisers MUST be able to change any registration, vote result, host or seat at any
  time, including after deadlines and publishing.
- **FR-027a** (withdrawn 2026-12-10, plan NM-35, removed in T243; it read: organisers change any
  member's settings for them, signed-in members included, audited): An organiser MUST NOT be able to
  open or change another member's settings. Settings are the member's own, on `/me`; which emails a
  member gets is set on the Notifications page (board 19), linked from `/me`. Members has no
  Settings link, there is no member settings page, and no API operation or MCP tool changes another
  member's display name or emails. A member changes their own settings, audited with the member as
  actor. Organisers acting for name-only members (proxy sign-up, merge) are unchanged.
- **FR-027b** (design: [board 22 v3](../../docs/design-canvas/MeProfile.v3.dc.html), approved
  2026-12-11; NM-39(a)/(b) remain proposals; replacing board 22's rule that the email is the sign-in
  email and cannot be edited): A person with an account MUST be identified by their Auth0 identity
  (provider and subject), never by email; AI assistant (MCP) tokens carry no email. My account MUST
  show the sign-in read-only (for example "Signed in with Google as {name or email}") and MUST NOT
  let it be changed. Emails MUST go only to the member's notifications email, separate from the
  sign-in, which the member sees and changes on My account (`PUT /api/me/notifications-email`, MCP
  `set_notifications_email`). It MUST default to the verified email Auth0 gives at first sign-in, if
  any. A member with no notifications email MUST get no emails, and My account MUST say so. Open
  (plan NM-39): (a) whether a changed email is confirmed by a link before use when SMTP is
  configured (proposed: yes, with `POST /api/me/notifications-email/confirm` and MCP
  `confirm_notifications_email`; without SMTP it is stored unconfirmed); (b) whether organisers see
  it (proposed: no).

**Placement rules** (decided 2026-12-09)

- **FR-043** (design: no board yet; not built until Martin approves one): Seating MUST offer placement rules as an extension point: rules about where a person
  may or should sit, applied on top of whichever table building strategy runs, so that no strategy
  holds its own copy of one. The organiser MUST choose which rules apply: in the organiser's admin
  section an organiser turns each rule on or off and orders them, and can override that list for a
  night. A rule that is off MUST have no effect and show nothing. Each change MUST be audited.
- **FR-044** (design: [board 18](../../docs/design-canvas/Policies.dc.html), approved 2026-12-10): (Reworded 2026-12-10: placement rules are now called **Policies**.) Each policy MUST
  be a strategy with its own settings and plain-language help (FR-033a). All policies are set on one
  shared page, as built, grouped by the feature they come from and pertain to; only policies that
  apply to things that are configured MUST be shown. There MUST be Club policies, and Night and
  series policies that take the club's default but may differ for a series or a night; this
  inheritance MUST be tested. "Table teach" (Players who need a teach at teaching tables, FR-046a)
  is a Club policy, on or off by default as the club sets it, and each host MAY override it for
  their own table. Each policy MUST declare its kind, hard (must not be broken) or soft
  (a preference), and one check: would seating this person at this table break or favour the rule?
  The check MUST answer allow, block or prefer, with a plain-language reason, and MUST give the same
  answer for the same seating snapshot. A rule MUST own its own data; data several rules read (who
  is a newcomer) is not a rule's.
- **FR-044a** (design: [board 18](../../docs/design-canvas/Policies.dc.html), approved 2026-12-10): (Decided 2026-12-10.) The club, series and night
  policies screens MUST all be built in this slice, through `GET · PUT /api/series/{id}/policies`,
  `GET · PUT /api/game-nights/{id}/policies` and the tools `get_policies` and `set_policies`, which
  take a scope of club, series or night. A series or night MUST inherit its parent's policies until
  changed, and a night MUST freeze its policies when it opens (decided by Martin 2026-12-10), and an organiser MAY still change that night's policies. A series or night MAY turn policies on or off and
  change their settings; the order is always the club's. Groups shown: Keep apart always; Newcomers
  when NewcomerNights is 1 or more; Teaching when any series uses a teaching choice; and any policy
  that is on. "Manage pairs (n)" MUST expand in place; "Mark new" leaves the page for Members (board
  10). One "Save policies" and "Cancel" save or discard the page; pairs save at once. Fairness
  (feature 002) is not built here, so it MUST NOT show until feature 002 builds it.
- **FR-045**: Every table building strategy MUST use the rules that are on. By hand: a hard rule
  MUST show as a warning on the seat and a soft rule as a hint. Borda: a seat a hard rule blocks
  MUST be skipped, the person trying their next choice, and soft rules MUST order who gets a
  contested seat, an earlier rule in the organiser's order outweighing a later one. (Feature 002:
  STV as in FR-019b; under Players claim seats a hard rule MUST refuse the claim with a reason and a
  soft rule MUST show as a hint.) Anything a strategy could not satisfy MUST be listed on its draft
  for the organiser, with the rule and its reason. A host MUST stay at their own game: a rule
  applies to the other person. Table analyses MAY report rule breaks.
- **FR-045a** (design: [board 16](../../docs/design-canvas/BuildTables.dc.html)): An organiser MUST be able to override any placement rule, hard ones included, on any
  seat, in any draft and after publishing. The seat MUST keep its warning, and the override MUST be
  audited with the rule's name. No rule may block an organiser, and none may block publishing
  (FR-025).
- **FR-046a**: (Decided 2026-12-09; in this slice.) A fourth placement rule,
  **Players who need a teach at teaching tables** (soft), MUST prefer seating a person who said
  "Needs a teach" for a game at a table of that game whose host chose "Willing to teach". It keeps
  no data of its own. Decided 2026-12-10: the host sets their table's override with `PUT /api/game-nights/{id}/nominations/{nid}/table-teach` and the `set_table_teach` tool. A person's own answer outranks the newcomer guess: Newcomers at teaching
  tables MUST NOT prefer a table for a newcomer who said "Knows the game" for its game, and where
  both rules prefer the same seat it counts once.
- **FR-046**: This slice MUST build three placement rules. **Keep-apart pairs** (hard): two people
  an organiser has listed as a pair are not seated at the same table; its admin page is the list of
  pairs, which only organisers MUST be able to see or change, and a reason shown to anyone else
  MUST NOT name the pair. **Newcomers off heavy games** (hard): a newcomer is not seated at a game
  at or above the weight limit (BGG weight, default 3.0, the rule's setting; "no 3.0+", corrected
  2026-12-09 from "above") unless they ranked it.
  **Newcomers at teaching tables** (soft): prefers seating a newcomer at a table whose host chose
  "Willing to teach". **Fairness** (soft: people who missed their top choices in recent weeks get
  priority; setting: weeks to look back) is feature 002 and shows as unavailable; Sit-with and
  Mixing come later. (Which rules are in this slice was decided on 2026-12-09.)

**Reminders and export**

- **FR-028**: Account holders MUST receive email for nominations open, voting open, voting closes
  soon (only where voting's close is scheduled; up to 3 reminders, by email, browser notification or both: FR-056), tables published and seat changed, each with a
  direct link; members MUST be able to turn message types off.
- **FR-029** (design: [board 8](../../docs/design-canvas/Dashboard.dc.html)): The organiser screen MUST offer a ready-to-paste WhatsApp reminder that carries the
  club link and the next deadline, where a close is scheduled; otherwise it says what is open now.
- **FR-030** (design: CSV on [board 16](../../docs/design-canvas/BuildTables.dc.html); the print view: no board yet; not built until Martin approves one): Organisers MUST be able to export registrations (with votes) and tables as CSV and as a
  printable list.

**Deployment and first-run setup**

- **FR-034**: One command MUST create the Azure environment and deploy the app, prompting only for
  Azure settings (subscription, region, deployment name, environment, optional custom domain); the
  answers MUST be saved so a re-run prompts for nothing.
- **FR-035** (design: no board yet; not built until Martin approves one): A first deploy MUST print a one-time setup link; whoever opens it signs in, becomes the
  first organiser and enters the club's details in the app; the link MUST then stop working.
- **FR-036** (design: [board 11](../../docs/design-canvas/ClubDefaults.dc.html)): Club settings (name, default venue, time zone, teach allowance, game night series and all
  others) MUST be entered and changed in the app, never at deploy time, and none may have a club's
  own values built in: the name, time zone, venue and teach allowance are asked for at first run and
  each series has its own day and times. Corrected 2026-12-09: the BGG token is not a club setting;
  it is asked for at deploy and kept in Key Vault (it read "BGG token … entered in the app … stored
  encrypted").
- **FR-039** (design: selection-mode picker: no board yet; not built until Martin approves one): Each series and each game night MUST be able to use any selection mode (a preset or a
  combination of the four stage strategies) and its own stage settings, defaulting from the club; a
  game night's mode and settings MUST be snapshotted when it opens, and later changes apply from the
  next night. Strategies not yet built MUST be listed as unavailable.
- **FR-040**: Every extension point in docs/design.md (host selection, game offering, participant
  choice, table building, placement rules, host suggestions, ranking algorithms, table analyses) MUST take a strategy
  chosen by name from the game night's settings snapshot (for placement rules, the rules that are on
  and their order); no strategy may be selected by a fixed
  code path.
- **FR-041** (design: [board 16](../../docs/design-canvas/BuildTables.dc.html)): For each game night the organiser MUST be able to run any available table building
  strategy that the night's ballots allow on the night's seating snapshot, compare the drafts with
  the table analyses, pick one, adjust it and publish.
- **FR-042** (design: [board 10](../../docs/design-canvas/Members.dc.html)): An active organiser MUST be able to make a member with an account an organiser, and to
  step an organiser down to member, themself included, from the Members screen. A name-only member
  cannot be an organiser (an organiser signs in); the screen shows the action disabled with the
  reason. The club MUST never be left with no organiser, and once it has two or more organisers it
  MUST keep at least two: a step-down that would leave fewer is refused with a plain message. Each
  change is audited (who, whom, from, to, when) and takes effect on the person's next request.
- **FR-037** (design: [board 1](../../docs/design-canvas/Main.dc.html) with [board 7](../../docs/design-canvas/Nominate.dc.html) in place): A host MUST be able to set a nomination's minimum and maximum players, defaulting to BGG's
  range, and add expansions from BGG's expansion list or as free text. The game night page and the
  Build tables screen MUST show the expansions with the game and use the host's player range.
- **FR-038** (design: every board in [docs/design-canvas](../../docs/design-canvas/README.md); see FR-038c): Every page MUST use the shared layout and take its colours, fonts and logo from the club's
  theme (docs/design.md, Layout and club theme). The first slice ships a neutral theme and an SSBG
  theme; a system admin MUST be able to choose between them in the app (an organiser as first written; decided 2026-12-10), and a club that hasn't chosen
  gets the neutral theme. Both MUST meet FR-033's contrast rules. The SSBG theme is dark, as in the
  design canvas (2026-12-09): a black page, white text, yellow and blue accents and its logo, which
  replaces the club's initials in the header and shows on the home page and the centred pages; the
  neutral theme has no logo. The hues for OK, warnings and errors MUST be the same in every theme;
  a dark theme MAY use lighter tints of them so they read on its background (decided 2026-12-09,
  replacing "fixed colours in every theme").
- **FR-038c**: Every screen MUST match its design board in [docs/design-canvas](../../docs/design-canvas/README.md),
  with the menus of [navigation layout C](../../docs/design-canvas/navigation/project/OptionC.dc.html) and the later decisions
  listed in that README, as AGENTS.md already requires ("follows the design canvas"; no page is built
  until Martin has approved its design). Any deviation from a board is agreed with Martin first. A
  screen with no board is not built until he approves one; plan.md section 5 names each page's board.
- **FR-038a**: (Built 2026-12-09.) When something cannot go ahead, the person MUST get a page in
  the shared layout and the club's theme that says what happened in plain language and offers a way
  on, never a bare error page:
  - a **notice** (`/notice/{code}`; only the code travels in the address, and the page holds the
    wording) for: a club link that is no longer valid; a club that is
    already set up; a club with no name at set-up; a sign-in that didn't work; and a plain fallback
    for any other code;
  - **Page not found**, for any address with nothing there, answered as not found (404);
  - **Something went wrong** (`/error`), for a failure on the server;
  - **Sign in first**, for a page that needs an account, with a Sign in button.
- **FR-038b**: (Built 2026-12-09.) The site MUST have one sign-in address, `/sign-in`, that uses
  whichever sign-in the deployment is configured with and returns the person to the page they were
  going to, the home page by default. The header and the home page MUST link to it.
- **FR-038d** (test data only; no screen; decided by Martin 2026-12-10): When a test site is seeded
  from the scenario file, each scenario person listed in `private/test-accounts.json` (on a deployed
  test site, the same values from Key Vault) MUST be pre-linked by email with the listed role
  (member, host, organiser or system admin). On that person's first Auth0 sign-in, the app MUST link
  the account to the scenario person and give the role only if Auth0 reports the email as verified,
  and MUST store the Auth0 user id (sub) on the link; from then on the link MUST follow the sub, so it
  survives an email change and a re-seed. An entry MAY give `sub` (the Auth0 user id) instead of
  `email`; such an entry MUST be linked at seed time, with no first-sign-in match. An unverified email MUST NOT link anyone; a person not
  listed MUST NOT be linked. The scenario file MUST hold no emails. This MUST never apply to a real
  club's accounts.

**System admin area** (decided 2026-12-09; who, where, which slice and naming system admins decided 2026-12-10; built 2026-12-10 except Backups, T195)

- **FR-050** (design: boards 25 to 30, the Admin pages, approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): The app MUST have a System admin area, separate from the organiser screens, that
  holds Theme, Email setup, Import, Export and Backup. Every moment in it MUST have its screen, its
  API operation and its MCP tool, unless the journey list exempts that moment with a reason, and
  the parity test MUST pass. Only a **system admin** MAY use it (decided 2026-12-10): a new role,
  held by whoever ran first run and by the people a system admin names; organisers who are not
  system admins cannot open it. Its pages are `/admin/theme`, `/admin/email`, `/admin/people`,
  `/admin/import`, `/admin/export` and `/admin/backups`, and an "Admin" link in the header MUST be
  shown to system admins only. The whole area is slice 1, Import, Export and Backup included
  (decided 2026-12-10, NM-26). Its new pages (System admins, Import, Export, Backups) MUST NOT be
  built until Martin has approved their designs. As built (2026-12-10): Theme, Email, Import,
  Export and System admins, each to its board, in the Admin side menu and on Home's Admin tiles;
  Backups is T195. To confirm: whether sign-in setup appears in it (the BGG token
  does not: it stays in Key Vault).
- **FR-051** (design: [board 25](../../docs/design-canvas/AdminTheme.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Decided 2026-12-09.) The System admin area MUST have a Theme page (`/admin/theme`) where the club's
  theme is chosen (FR-038), with its API operations (`GET /api/club/themes`, `PUT /api/club/theme`)
  and its MCP tool (`set_club_theme`; `get_club_themes` reads the themes to choose from). The page,
  the operations and the tools are built, the page at `/admin/theme` and the operations and tools
  for system admins only (T192). The contrast check shown on the
  page MUST be removed (decided 2026-12-10); the automated contrast test stays.
- **FR-051a** (design: [board 26](../../docs/design-canvas/AdminEmail.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Decided 2026-12-09.) The System admin area MUST have an Email setup page where the
  club sets its own mail account (SMTP) in the app: the server, port, from address, user name and
  password, and whether email is on. Email MUST be off by default, and nobody gets any email until
  it is set up and switched on. The page MUST offer a test send. Each MUST have its API operation
  (`GET` and `PUT /api/club/email`, `POST /api/club/email/test`) and its MCP tool
  (`get_email_setup`, `set_email_setup`, `send_test_email`). The page, the operations and the tools
  are built, the page at `/admin/email` and the operations and tools for system admins only (T192).
- **FR-052** (design: [board 27](../../docs/design-canvas/AdminImport.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Slice 1; decided 2026-12-10, NM-26.) Import (`/admin/import`; tool `import_club_history`) MUST load the club's history from the club import file
  (contracts/club-import.md), for example the SSBG sheet as built by `tools/club-import`. The
  build-time import (`Build.ps1`, the seed) and the Import page MUST use the same import. Built
  (T193): the page checks the file first (what it will add) and then imports; operation
  `POST /api/import` (`?dryRun=`) with `GET /api/import/last`, tools `import_club_data` and
  `get_last_club_import`. Open for Martin (plan NM-38): the built tool name differs from
  `import_club_history`; the naming choice remains open. Access is settled: only a system admin,
  whether or not they are also an organiser, may import (approved 2026-12-11, NM-38).
- **FR-053** (design: [board 28](../../docs/design-canvas/AdminExport.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Slice 1; decided 2026-12-10, NM-26.) Export (`/admin/export`; tool `export_club_data`) MUST give the whole
  club's data as one JSON file in the same shape as the club import file (decided 2026-12-10). It
  is separate from the per-night exports of FR-030, which stay. Built (T194): `GET /api/admin/export`
  (what the file holds) and `GET /api/admin/export/club.json` (the file, named after the club and
  the date); each download is audited. Only a system admin may export, whether or not they are
  also an organiser (approved 2026-12-11, NM-38). The whole-club requirement includes games not
  on BGG and their references; the BGG-only import-file shape needs extending to preserve them.
  That is a delivery gap, not an undecided permission to omit them.
- **FR-054** (design: [board 29](../../docs/design-canvas/AdminBackups.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Slice 1; decided 2026-12-10, NM-26.) Backup (`/admin/backups`; tools `list_backups`, `take_backup`,
  `restore_backup`) MUST let the person see the backups, take one now and restore one. Backups
  MUST be stored in blob storage, and a scheduled worker MUST take them into the blob container. A
  restore MUST be confirmed by typing the club's name and MUST take a backup automatically first
  (decided 2026-12-10). How often backups are taken and how long they are kept MUST be a setting
  the system admin chooses on the Backups page, with its API operation and MCP tool (decided
  2026-12-10, NM-26). SSBG's values are weekly on Tuesday, kept for 30 days; whether they are also
  the product default is not decided.
- **FR-054a** (design: [board 30](../../docs/design-canvas/AdminSystemAdmins.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Decided 2026-12-10, NM-24.) The System admin area MUST have a "System admins" page
  (`/admin/people`) where a system admin picks from the club's members who have an account and adds
  or removes a system admin, with its API operations (`GET /api/admin/system-admins`, `PUT` and
  `DELETE /api/admin/system-admins/{personId}`) and its MCP tools (`list_system_admins`,
  `add_system_admin`, `remove_system_admin`). A caller who is not a system admin MUST be refused
  with 403 `not-system-admin`. There MUST always be at least one system admin: removing the last is
  refused with 409 `system-admins-last`. Built (T227). The role lives in Membership,
  and every change MUST be audited.

**Navigation** (decided 2026-12-10; layout C approved the same day)

- **FR-055** (design: [navigation layout C](../../docs/design-canvas/navigation/project/OptionC.dc.html)): Navigation MUST serve members, organisers and system admins; organisers and system
  admins may also be members who take part. The whole navigation is to be rebuilt, following the
  design canvas. "Use with your AI assistant" MUST NOT be in any menu or on any tile: it is shown
  only on the person's own account page, which MUST have an MCP page telling them how to use it.
  Decided 2026-12-10: the account page is `/me`; Your emails is `/me/emails` (was `/me/channels`);
  the MCP page is `/me/ai-assistant`, reached only from inside `/me`. Theme and Email move to
  `/admin` as they are; any visual change to them needs an approved board. Board 5 (Your emails) is
  not approved (2026-12-10): it is to be redrawn as a Notifications page, with email and/or push
  for each notification; its route and names follow that design. Decided 2026-12-10 ("accept
  recommendations"): Notifications (board 19) is at `/me/notifications`, and `/me/emails` redirects
  there; Past nights sits under Nights in the menu; Home shows an Admin section to system admins,
  and no Notifications tile.
  **Layout C is approved for build** (decided 2026-12-10;
  `docs/design-canvas/navigation/project/OptionC.dc.html`; docs/design.md, Information architecture):
  - a short header: Nights; Organise, for organisers only; Admin, for system admins only; the
    person's name as a Me menu (My account, Sign out); the header stays within the page width and
    its items never wrap or overflow (decided 2026-12-11);
  - a footer on every page with the "Powered by BGG" logo and a link to the GameKnights repository
    (decided 2026-12-11);
  - a side menu inside Organise: Dashboard, Nights and series, Build tables, Members, Policies, Club
    settings, Audit trail; and inside Admin: Theme, Email, Import, Export, Backups, System admins;
  - on a phone, at most three bottom tabs (Nights, Organise, Me), with Admin under Me for system
    admins;
  - Organise and Admin items MUST be hidden, not disabled, for people without the role.
- **FR-055a** (design: [navigation layout C](../../docs/design-canvas/navigation/project/OptionC.dc.html)): (Decided 2026-12-10.) Nothing about the club link MUST be stored on the
  account. A deployment has one club, so for a signed-in member the app MUST resolve the club's
  current link itself, and Nights opens the club's nights (`/n/{link}`, with the current night first,
  FR-055b), whether or not the person has used the link before.
- **FR-055c** (design: [board 1](../../docs/design-canvas/Main.dc.html) with layout C's header): (Decided 2026-12-10.) The night's page MUST
  have layout C's header and the board's body as drawn, with: one phase pill per phase from the
  night's timeline, showing its close date and time or "until an organiser closes it" (once closed,
  the host call's pill reads "Host call closed", decided 2026-12-11); with no
  capacity set, "{n} coming" and no bar; the club link with a Copy button in the footer in place of a
  fixed bit.ly link; the games search (complexity band, host, BGG mechanism) beside the people
  search; published tables on the board 4 page, linked from the night once published; "Join the
  club" and sign-in only in layout C's header and Me menu; no "Game nights" list above the night;
  the help note at the end; one line in the hero for each state (voting closed, with late sign-up
  and no ballot; tables published; cancelled or moved). On a phone the sections stack in the board's
  order above the bottom tabs (accepted for now).
- **FR-055d** (design: [board 17](../../docs/design-canvas/NightsList.dc.html)): (Decided 2026-12-10.) The nights list MUST list every scheduled
  night, tagged "Open now" or "Next night"; an unopened night opens the night's page with "Not open
  yet — opens {when}" and no actions. "Join the club" (the name step) MUST show first, in its current
  look, only to a browser with no name. Each night MUST show its phase, its close time and "you're
  hosting"; the nights view's operation and MCP tool return the same fields. Phone tabs as drawn.
- **FR-055b** (design: [navigation layout C](../../docs/design-canvas/navigation/project/OptionC.dc.html), [board 1](../../docs/design-canvas/Main.dc.html)): (Decided 2026-12-10, like the sheet.) The default view MUST be the current night:
  arriving by the club link, at Home for a person whose club link is known, or through Nights, when
  exactly one night is active that night's page MUST be shown directly; when two or more are
  active, the nights list MUST be shown. Decided 2026-12-10: a night is active from when its Host call opens until the
  night has happened (its date and time have passed); with no active night, the nights list MUST
  show the next scheduled night at the top with a line saying when it opens.

**Closes soon reminders** (decided 2026-12-10)

- **FR-056**: Before a scheduled close, up to 3 "closes soon" reminders MUST be sent, each on its
  own timer, configurable. Each reminder MUST go to browser notifications, email, or both, as set.
  Browser notifications are new and are built in slice 1, alongside email (decided 2026-12-10,
  NM-25): email is unlikely to be available at launch, and it cannot reach people who do not sign
  in. The "turn on notifications" control, and where it lives, MUST NOT be built until Martin has
  approved its design. The reminders default to 12 hours, 5 hours and 1 hour before the close
  (decided 2026-12-10, NM-25); their default channels are not decided.

**Audit and privacy**

- **FR-031**: Every change through the club link, every proxy action and every organiser override,
  phase change and settings change MUST be recorded with actor, channel and time.
- **FR-032**: Votes are open, as on the sign-up sheet: anyone with the club link sees every participant's
  picks. Through the club link anyone can register under any name and change the picks of any person
  without an account. They can never change anything belonging to an account holder.
- **FR-033**: Every screen MUST meet WCAG 2.2 AA, and every drag action MUST have a button
  alternative.
- **FR-033a**: Every screen MUST offer plain-language help in the app, written for people with no
  technical skills: what the screen is for, what to do next, and what each choice means. Help MUST
  need no account and no document outside the app.

### Key Entities

- **Club**: the one club this deployment serves; its defaults: default venue, closing time, time
  zone, average table size, an optional capacity limit (none by default), default selection mode
  and stage settings.
- **Member**: a person in the club, either name-only (name) or with an account (name, email); role
  member or organiser.
- **Selection mode**: a preset or a combination of the four stage strategies, with each strategy's
  settings, the table building strategies the night offers and which is the default; set as a club
  default, per series and per game night.
- **Game night series**: a recurrence game nights are created from; a club can have several, each
  with its own venue, times, optional table limit and selection mode.
- **Game night**: one dated occurrence, from a series or one-off, with its venue, closing time,
  optional capacity limit (none by default), optional table limit (none by default), phases and settings snapshot
  (selection mode and stage settings).
- **Phase**: a timed part of selection declared by the night's selection mode, never by a strategy (decided 2026-12-10, NM-21; for Democracy: host
  call and voting), which closes when the organiser decides (the default) or at a scheduled time.
- **Registration**: a member's place on a game night.
- **Game**: a BGG game with cached details, its mechanisms and description included.
- **Nomination**: a game a host offers to bring, with whose copy, preferred flag, player limits and
  an optional tutorial link and a teaching choice ("Watch a video" by default, "Willing to teach"
  or "Must watch a video"); the host may be name-only.
- **Ballot**: a participant's ranked games and OK/no marks for one game night, collected by voting
  and assessed only at table building; and, for each game listed, an optional teach answer ("Needs
  a teach" or "Knows the game"), always the voter's own.
- **Table and Seat**: seats for one game that runs, each held by one player. The tables of a night
  are its games that run, decided at table building.
- **Table building strategy**: one way of deciding the games that run and the seats (By hand, Borda, STV;
  later Players claim seats); a night offers several with a default.
- **Placement rule**: a rule about where a person may or should sit, hard or soft, applied on top of
  any table building strategy (Keep-apart pairs, Newcomers off heavy games, Newcomers at teaching
  tables, Players who need a teach at teaching tables; later Fairness, Sit-with, Mixing). The organiser chooses which are on and their order,
  and can override any of them on any seat. Each rule has its own settings and data.
- **Keep-apart pair**: two people an organiser wants at different tables; the Keep-apart pairs
  rule's data, seen by organisers only.
- **Newcomer mark**: whether a member counts as new: automatic for the first N game nights of their
  person record, or set by an organiser. Membership's, read by the newcomer rules.
- **Audit entry**: who did what, when, through which channel.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A first-time participant with no account registers and votes from the club link in
  under 60 seconds on a phone.
- **SC-002**: The organiser publishes tables for about 50 participants in under 20 minutes, against
  their self-timed baseline on the sheet.
- **SC-003**: During the parallel run, at least 80% of participants register and vote in the app for
  two consecutive weeks.
- **SC-004**: Every week of the parallel run completes nominate → vote → build tables → publish with no
  sheet fallback needed.
- **SC-005**: Each game's points on past sheet weeks (the points the Build tables screen shows and
  Borda uses, at SSBG's confirmed values of 3, 2, 1 and 0.5) match the sheet's Vote Stats tab exactly.
- **SC-006**: 100% of club link changes, proxy actions and organiser overrides appear in the audit
  trail.
- **SC-007**: Members rate the app at least as easy as the sheet in the monthly three-question poll.
- **SC-008**: Slice 1 is done only when every journey in tasks.md, "Slice 1 done: end-to-end
  journeys", except J17 (withdrawn), J31 (release 1, after this slice) and J32 (release 2), works on the deployed site, has been used by hand there on a phone and a desktop, and
  its E2E test passes (AGENTS.md: no feature goes to Martin until its automated tests pass and it has
  been used by hand on the deployed site with real data, on a phone as well as a desktop).

## Assumptions

- SSBG's rhythm follows the sheet: Tuesday host call, Wednesday voting, Thursday table building,
  Monday 19:00–23:00 night. The organiser moves it on by closing each phase by hand (the default,
  decided 2026-12-09); a scheduled close is a setting per series and night, and no close time is a
  built-in default.
- Selection mode is chosen per series and per game night (FR-039). This slice builds the strategies
  Democracy uses, STV table building among them (decided 2026-12-09); Sortition's strategies (raffle hosts, Players claim seats) and curated offering arrive in
  feature 002 behind the same seams, and so does the Fairness placement rule. Raffle brings its
  own member setting, "Volunteer as Table Host", the opt-in to the host raffle, with it.
- The play data that helps a signed-in member choose "Needs a teach" or "Knows the game" (FR-016e)
  waits for play history and BGG plays in later releases; this slice builds the choice and its
  display only.
- A person's first N game nights are counted by attendance. Check-in is not in this slice, so until
  it is built the count is the nights the person registered for (decided 2026-12-09).
- When a participant's ranked and OK games don't run, the backup is their want-to-play list
  (arrives with the library in a later feature); in this slice the organiser seats them by hand.
- No reserve list, swaps between players, check-in, guests, requests,
  ranking algorithms or hover-card ratings in this slice. The hover in this slice shows only BGG's
  mechanisms and description; members' ratings, notes and predicted scores come with the full hover
  card in a later release.
- Club night history and the full club library retain their later release assignments (J31/J32
  are outside the SC-008 gate); approved individual additions such as host want-to-play counts
  remain required where explicitly brought into Slice 1. The published yearly summary remains
  release 4; it is distinct from the approved held-data Stats page (T249/T253). This slice must keep what they will need: Seating keeps each night's
  published tables with game, host and players, and no past night's tables are deleted when the
  next night opens.
- The standing open table (FR-047), the Going, Maybe and Can't make it answers (FR-048) and visible
  raffle tickets (FR-049) were decided on 2026-12-09 and are not built in this slice as it stands
  (tasks T181 to T183 record them). The open table and raffle tickets are feature 002, with
  Sortition; the Maybe answer is an optional club setting, off by default, built after the
  first slice (decided 2026-12-09).
- Sortition is not in this slice (confirmed 2026-12-09): raffle hosts, Players claim seats, the
  "Volunteer as Table Host" setting, visible raffle tickets and the standing open table are all
  feature 002. Where this spec describes them, it is to record a decision, not to build it here.
- No For sale section in this slice (decided 2026-12-09 as a later feature, in release
  2 with the library; tasks T187 to T190 record it). Payments stay out of scope.
- Email and browser Web Push are Slice 1 automatic channels (FR-028, FR-056); the older
  email-only/push-excluded assumption is superseded. WhatsApp is reached only by text the
  organiser pastes. Accountless browser opt-in is not yet an approved journey or contract;
  its scope must be decided separately (reconciliation.md, RQ-03).
- BGG data is fetched through a cached, throttled lookup; each deployment has its own BGG access.
- SSBG has two organisers with equal rights; the first comes from the one-time setup link.
- The sheet stays available, read-only after the switch, as a fallback.
