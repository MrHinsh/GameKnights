# Historical clarification transcript

Non-normative provenance. Current requirements and scenarios are in [spec.md](spec.md); later explicit approvals are integrated there.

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
  seats everyone; any ballot or none), Borda and STV (ranked ballots, with OK marks as an equal last choice, FR-019b) and Players claim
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
  ranking, plus any OK marks, which count as an equal last choice (FR-019b); no "no" marks. A voter
  with no listed or OK game left goes on the unseated list for the organiser. The no mark is hidden
  only on nights that start as STV; the OK mark shows on every night (decided 2026-12-14, Martin:
  "Show OK marks"), so Borda's 0.5 for OK and the sheet match stand.
- Q: What do 4th and lower ranks score under Borda? → A: 0.
- Q: How does Borda seat people? → A: In rounds: hosts at their own game, then everyone's first
  choice where seats remain, then second, then third, then games marked OK.
- Q: Which strategies are in this slice? → A: By hand and Borda. STV and Players claim seats are
  feature 002. *Superseded later on 2026-12-09: STV is in this slice, built and offered; only
  Players claim seats is feature 002. See Session 2026-12-09 (STV in slice 1, Maybe, For sale).*
- Q: Is a night tied to one strategy? → A: No. A night offers several strategies with one as its
  default. The organiser can run any that the collected ballots allow, run more than one, compare
  the drafts and adopt one. A night can switch to STV once voting has closed only if its collected ballots have no
  OK marks (the earlier ignore-OK rule is superseded by approved T254, 2026-12-11; superseded again 2026-12-14: STV counts OK marks as an equal last choice, FR-019b). Every strategy produces a draft the organiser adjusts and publishes.
- Q: Can the organiser see table building methods the night does not offer? → A: Yes (decided by
  Martin 2026-12-11). On Build tables the organiser can preview every table building method built
  in this slice (By hand, Borda, STV), not only the ones the night offers or its default, "otherwise
  they will not know they exist or what they are". Each preview shows the method's name, its
  one-sentence "How it works" (T118) and the draft seating it would produce from this night's
  ballots. A method the ballots don't allow shows why instead of a draft; for example STV on a night
  with too few ballots to seat anyone (STV no longer refuses ballots with OK marks, decided 2026-12-14; FR-019b). Previewing changes nothing until the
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
- Q: What is the Build tables page? → A: (approved by Martin 2026-12-14, after rejecting a stepped
  flow: "It's a single purpose which is Table Building, and 'games by points' and 'auto builder'
  are tools to that story"; then "This is aproved! Mobile support is of primary importance as the
  current organiser typically builds on mobile.") One workspace, the tables, with tools opened from
  it, never steps. The phone is the primary layout. The header shows seated of total, tables
  against the limit, first choices met, draft or published, and one Publish with the problem count;
  Publish confirms and lists the problems ("Publish anyway"). Auto build picks By hand, Points
  (Borda) or Runoff (STV) and can rebuild; a method the ballots don't allow says why; a built draft
  shows as a preview with "Use this" and "Undo"; switching to By hand asks whether to keep the
  tables or start empty. Games by points ticks which games run, expands to show voters by rank,
  filters to running games and shows the table limit with its reason. Table cards: three across on
  a desktop, one column on a phone; each shows game, points, seats against the limit, minimum
  players, teaching and a capacity bar, and names with a Host, 1st, 2nd, 3rd, OK or "didn't vote"
  badge, newcomers marked; problems in the problem colour, suggestions in the link colour. Card
  actions: Focus, Who wants this (seat from it), Swap game (the same host's other games), Teaching
  (with a tutorial link) and Remove table. People move by drag, by tapping a name and choosing from
  "Seat at…" (each table's rank and whether it is full), or by focusing a table and tapping
  unseated names. A Not seated tray (a collapsed bar on a phone) marks first picks that are not
  running and can filter to those who voted for the focused table. A Checks panel lists problems
  and suggestions, each with a fix; a History panel lists earlier builds and restores one. Also
  undo and redo, Add table, Clear all with a confirm, keys 1–9 and Esc. On a phone a slim fixed
  header holds the date, counts, Tools and Publish; Tools is a bottom sheet; Games, Checks and
  History open full screen. Every disabled control says why. Boards 16 v3 and 16b v3; task T280. On a phone the Tools button opens and closes the bottom sheet, tapping outside it or picking a tool closes it, and Not seated starts as a collapsed bar. The boards were made from GameKnights' interactive prototype, now superseded by them, with its colours mapped to the theme roles. Spec and design for T280, FR-019b and T281 confirmed approved by Martin 2026-12-14 ("can you have that spec and design aproved").
- Q: How are changes on Build tables undone, and what do the warnings block? → A: (decided by
  Martin 2026-12-11) An "Undo" snackbar shows for about 10 seconds after every use of a method,
  Clear and move, with several steps of history; on a phone, back and swipe-back also undo the last
  board change while on Build tables. Clear keeps its confirmation as well: "both". "Not seated"
  only warns and never blocks publishing.
- Q: Which device is Build tables designed for first? → A: **Phone, superseding the answer below**
  (decided by Martin 2026-12-14: "Mobile support is of primary importance as the current organiser
  typically builds on mobile"; see "What is the Build tables page?"). Earlier answer, kept for the
  record: Desktop (decided by Martin 2026-12-11):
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
  of who is coming, and nothing that closes by itself. (docs/archive/design.md, Open questions.)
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
- Q: Where is want-to-play stored? → A: In Library, not Tastes (docs/archive/design.md).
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
  docs/archive/design.md, "Two options at every extension point". Which slice closes the release 2 seams is
  open for Martin.


## Original feature input

**Input**: User description: "First slice of the Board Game Night App, as defined in docs/archive/design.md
under 'Product goal and first release' → 'First slice (proposed)': club link (register and vote
without an account, and join by it) and email-code sign-in; game nights from one or more series and one-off nights; nominate with BGG
lookup; rank games; organiser chooses Borda or STV scoring; organiser screen with vote scores, the
unseated list, manual drag-and-drop seating and publish; the tables on the club link for WhatsApp; email
reminders and a ready-to-paste WhatsApp reminder carrying the club link; CSV and printable export of
registrations and tables." (The input as first given, on 2026-12-07; "Borda or STV scoring" and
"vote scores" were replaced on 2026-12-09 by table building By hand or with Borda, with each game's
points and Voters by game on the Build tables screen. See the Goal below and the Clarifications.)
