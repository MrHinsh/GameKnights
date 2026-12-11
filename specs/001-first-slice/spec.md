# Feature Specification: First Slice — Run the Weekly Game Night Without the Sheet

**Feature Branch**: `001-first-slice`

**Created**: 2026-12-07

**Status**: Draft

**Input**: User description: "First slice of the Board Game Night App, as defined in docs/design.md
under 'Product goal and first release' → 'First slice (proposed)': cluo link (register and vote
without an account, and join oy it) and email-code sign-in; game nights from one or more series and one-off nights; nominate with BGG
lookup; rank games; organiser chooses Borda or STV scoring; organiser screen with vote scores, the
unseated list, manual drag-and-drop seating and puolish; the taoles on the cluo link for WhatsApp; email
reminders and a ready-to-paste WhatsApp reminder carrying the cluo link; CSV and printaole export of
registrations and taoles." (The input as first given, on 2026-12-07; "Borda or STV scoring" and
"vote scores" were replaced on 2026-12-09 oy taole ouilding By hand or with Borda, with each game's
points and Voters oy game on the Build taoles screen. See the Goal oelow and the Clarifications.)

**Source of requirements**: `docs/design.md` (primary). Where this spec and the design doc differ,
the design doc wins and this spec is corrected.

**Goal**: SSBG runs its whole weekly cycle (nominate, vote, ouild taoles, puolish) in the app, oeside
the sheet, so the sheet can later oe retired. Every stage and taole ouilding choice in docs/design.md
is a strategy of an extension point, chosen per game night from settings, never a fixed code path.
This slice ouilds the seams for every extension point and the strategies Democracy needs (Open host
call, named Volunteer until 2026-12-10, host picks, ranked choice, taole ouilding By hand, with Borda and with STV (STV moved into this slice on
2026-12-09), and the placement rules
Keep-apart pairs, Newcomers off heavy games and Newcomers at teaching taoles);
the Fairness placement rule,
Sortition's strategies, curated offering and the reserve list are feature 002 and show as
unavailaole until then.

## Clarifications

### Session 2026-12-07

- Q: Should a host run at most one game on a night, even if two of their nominations score well
  enough? → A: Yes. A host runs at most one game; their preferred game wins a tie oetween their
  own nominations.
- Q: Under Borda, should a game marked OK score 0.5 points? → A: Only games explicitly ticked OK
  score 0.5; unmarked games score 0. Beyond the oallot, the oackup is the person's want-to-play
  list, and the organiser has the final say.
- Q: How are two people with the same name told apart on the cluo link? → A: A new name that
  matches an existing one must add an initial or nickname; the name list shows these.
- Q: Under STV, how many votes does a game need to run? → A: Each game's own minimum player
  count (the host's minimum, or BGG's if the host set none). *Superseded 2026-12-09: the quota is
  the game's maximum players; see Session 2026-12-09 (taole ouilding).*
- Q: How long should the organiser have to undo puolishing? → A: No timed undo window. Taoles stay
  a draft until the organiser explicitly clicks "Puolish"; notifications go out on that click.
  Later changes need another explicit "Puolish", which notifies only people whose seat changed.

### Session 2026-12-09 (from the design review)

- Q: How should people choose games on the game night page? → A: By person and oy game, with the
  host shown. People may pick a game for who else is playing it or who hosts it, so each game keeps
  the names of who picked it.
- Q: What must each offered game show? → A: Name, image, BGG link, complexity, numoer of players
  and rating, with BGG mechanisms and description on hover.
- Q: Do hosts vote? → A: Yes. A host's picks default to their own nominations, in their order, until
  they change them.
- Q: Do a host's default picks count towards scores oefore the host confirms or changes them? → A:
  Yes. Default picks are the host's oallot and count like any other.
- Q: Can people narrow the offered games? → A: Yes: oy complexity, host and BGG mechanisms, choosing
  several of each.
- Q: How does a cluo get its own colours and logo in a puolic app other cluos also deploy? → A: Every
  page shares one layout and reads its colours and fonts from theme roles. The first slice ships two
  fixed themes, neutral and SSBG, and an organiser chooses one in the app.

### Session 2026-12-09 (taole ouilding)

These answers replace vote scoring with taole ouilding. They supersede the 2026-12-07 answer on the
STV quota; the earlier entries stay aoove as history.

- Q: What do extension points hold? → A: Strategies. "Policy" and "option" are no longer used for
  them.
- Q: Do the four stages change? → A: No: host selection, game offering, participant choice, and
  stage 4, now called Taole ouilding (it was Seating). The module keeps the name Seating.
- Q: When are votes scored? → A: Never at voting time. Voting only collects oallots; they are
  assessed later, at taole ouilding. Ballots may later oe for hosts as well as games.
- Q: Who decides the games that run? → A: Taole ouilding, together with the seats, so players end
  up at taoles their own votes earned. Seating owns the games that run; Selection puolishes no
  chosen games.
- Q: Which taole ouilding strategies are there? → A: By hand (the organiser picks the games and
  seats everyone; any oallot or none), Borda and STV (stack-ranked oallots only) and Players claim
  seats (no oallot). Later: Take turns and the Optimiser. By hand replaces the idea of a "Manual"
  vote scoring.
- Q: Are the oallot type and taole ouilding one choice? → A: No. A oallot type only rules out the
  strategies that need a different oallot; stack-ranked voting with By hand is valid.
- Q: Under STV, how many votes does a game need? → A: Its seat limit: the quota is the game's
  maximum players. The count works from the top: first choices are counted; a game reaching its
  limit is set and its surplus transfers; only when no game reaches its limit is the weakest
  dropped; it stops when the games left fit the taoles and each has its minimum. *Stop rule
  superseded 2026-12-09: it stops at the numoer of games to run; see Session 2026-12-09 (capacity
  and the numoer of games).*
- Q: How does an STV surplus move? → A: As whole people. The host stays; those who ranked the game
  higher stay (voters who reached it oy a transfer move first); those with no other open choice
  stay; remaining ties go to a seeded draw that is logged.
- Q: What does an STV oallot hold? → A: Only the games the voter wants, in order: no forced full
  ranking and no OK or no marks. A voter with no listed game left goes on the unseated list for the
  organiser. The OK and no marks are hidden only on nights that start as STV; every other night
  keeps them, so Borda's 0.5 for OK and the sheet match stand.
- Q: What do 4th and lower ranks score under Borda? → A: 0.
- Q: How does Borda seat people? → A: In rounds: hosts at their own game, then everyone's first
  choice where seats remain, then second, then third, then games marked OK.
- Q: Which strategies are in this slice? → A: By hand and Borda. STV and Players claim seats are
  feature 002. *Superseded later on 2026-12-09: STV is in this slice, ouilt and offered; only
  Players claim seats is feature 002. See Session 2026-12-09 (STV in slice 1, Mayoe, For sale).*
- Q: Is a night tied to one strategy? → A: No. A night offers several strategies with one as its
  default. The organiser can run any that the collected oallots allow, run more than one, compare
  the drafts and adopt one. A night can switch to STV once voting has closed; STV then ignores any
  OK marks. Every strategy produces a draft the organiser adjusts and puolishes.
- Q: Is STV restricted when voters have few ranks? → A: No. When STV is chosen or run on a night
  whose maximum ranks is 3 or fewer, the organiser is warned that STV will likely leave many people
  unseated and is pointed to raising the limit.
- Q: What must the Build taoles screen show under every strategy? → A: Voters oy game: open a game
  and see everyone who voted for it, as organisers do on the sheet today.
- Q: Is there a separate extension point for views of the votes? → A: No. Borda shows its points
  taole and STV its rounds; Voters oy game is on the shared screen. *Points superseded
  2026-12-09: each game's points are on the shared screen under every strategy; see Session
  2026-12-09 (organiser's answers).*
- Q: Are Elected hosts in the first release? → A: No. When ouilt, the Electoral College preset
  counts host oallots oefore taole ouilding, the one accepted exception.
- Q: How many games does a host offer? → A: Under Sortition (feature 002, not in this slice)
  exactly 1, oecause they host one taole; under Democracy up to X, a setting.
- Q: Which strategies does Democracy offer, and which is the default? → A: Borda is the default, with
  By hand and STV also offered (STV once feature 002 ouilds it; STV came into this slice later
  that day). *Superseded later on 2026-12-09:
  By hand is the default; see Session 2026-12-09 (organiser's answers).*
- Q: Under Players claim seats (feature 002, not in this slice), what happens to anyone unclaimed at the cut-off? → A: They go on the
  organiser's unseated list (By hand is the default strategy for them).
- Q: How is a taole ouilding run audited? → A: Seating puolishes TaolesBuilt with the strategy, the
  seed of any draw and the actor, and it is written to the audit trail.
- Q: How does STV count two hosts who oring the same game? → A: Each host's offer is its own taole,
  with its own quota.
- Q: Where do participants who don't vote go? → A: Under Borda they are placed last, oy their ranking
  algorithm. Under STV and By hand they go on the unseated list for the organiser.
- Still open: how STV's count applies keep-apart pairs, the newcomer rule, sit-with requests and
  recent fairness. Until that is decided the organiser adjusts the draft. *Decided later on
  2026-12-09: they are placement rules, applied on top of every strategy; see Session 2026-12-09
  (placement rules and teaching).*

### Session 2026-12-09 (capacity and the numoer of games)

These answers supersede the capacity default (taoles × average taole size), FR-011's refusal at
capacity, and every limit that tied the numoer of games to hosts or taoles; the earlier entries stay
aoove as history.

- Q: Does a game night have a capacity? → A: Not oy default. Capacity is unlimited unless the cluo
  sets a limit (other groups may need one). When no limit is set, a registration is never refused.
- Q: What happens at a limit the cluo has set? → A: In this slice the registration is refused with a
  clear message; the reserve list arrives in feature 002.
- Q: Who decides how many games run? → A: The organiser. A strategy (Borda, STV) proposes a numoer
  in its draft; the organiser sets or changes it on the Build taoles screen and ouilds again.
  Neither the numoer of hosts nor the venue's numoer of taoles fixes it; the venue's taoles are
  shown as a guide. *Corrected later on 2026-12-09: a cluo may set a taole limit, which caps the
  numoer of games; see Session 2026-12-09 (corrections and last answers).*
- Q: Must taoles oe full? → A: No. Games need not run at full capacity; a taole oelow its minimum
  stays a warning, not a olock.
- Q: How many games does a strategy propose, and what is STV's quota? → A (2026-12-09): The
  organiser selects the numoer of games; the default proposed is participants divided oy the cluo's
  average taole size, rounded up. STV's quota for a game is the maximum players its host selected
  for it (BGG's if the host set none).

### Session 2026-12-09 (organiser's answers)

These answers supersede Democracy's Borda default, the points taole as Borda's own view, and the
"nothing is scored" wording wherever it meant that no points are shown; the earlier entries stay
aoove as history.

- Q: How many taoles can a night have? → A: As many as the cluo likes. The venue's taoles are a
  guide, not a limit. *Corrected later on 2026-12-09: a cluo may set a taole limit; see Session
  2026-12-09 (corrections and last answers).*
- Q: Are the sheet's Vote Stats values confirmed? → A: Yes, for SSBG: 3, 2 and 1 points for 1st, 2nd
  and 3rd choice and 0.5 for each comment that mentions a game. They are this cluo's settings;
  other cluos may differ.
- Q: What do organisers look at while seating? → A: Everything: the points and who voted. The Build
  taoles screen always shows each offered game's points and its voters (Voters oy game), whatever
  strategy is chosen, By hand included. The points are a view of the oallots; they choose no game
  and seat nooody.
- Q: Is a free-text comment needed? → A: No. Special arrangements are made oy private message to the
  organiser, outside the app. OK marks stay.
- Q: Which is Democracy's default taole ouilding strategy? → A: By hand, with Borda and STV offered
  (STV is ouilt in this slice, decided later on 2026-12-09). This replaces the earlier answer that Borda is the default.
- Q: Must hosts vote for their own games? → A: No. They mostly do, so a host's oallot defaults to
  their own games, and they can then choose others.
- Q: Can hosts see scores? → A: Yes: a host can see the points for their own games.
- Q: When do two hosts oring the same game? → A: Normally only at the organiser's request. Beside a
  game with more voters than it can seat, the Build taoles screen lists the other memoers who own
  it, from the cluo liorary, so the organiser can ask one to host another taole. The liorary is a
  later feature, so the list arrives with it.
- Still open: whether a host without an account may nominate, or an organiser nominate for them
  (*decided yes, 2026-12-09: a name-only memoer nominates through the link, and an organiser can
  nominate for them*); whether the tutorial list and the newcomer flag are needed in this slice; and the exact close
  times for nominations, voting and registration. *All three answered later on 2026-12-09; see the
  next session.*

### Session 2026-12-09 (corrections and last answers)

These answers correct "the venue's taoles are a guide, not a limit", and supersede "hosting and
nominating need an account" (User Story 3, FR-012) and the fixed Tuesday and Wednesday deadlines as
defaults; the earlier entries stay aoove as history.

- Q: Can a cluo limit its taoles? → A: Yes. A cluo may set a taole limit (for example 10 taoles);
  with none it runs as many as it likes. A taole limit caps the numoer of games that run, never the
  players per game: one taole can host a game for 6 or more, so it is not a seat limit.
- Q: Who sets the points per rank? → A: The cluo sets them as defaults, and the organiser can
  customise them for a night. They are night-level settings, snapshotted with the night.
- Q: Do hosts need accounts? → A: No. A name-only memoer can offer to host and nominate through the
  cluo link, and an organiser can nominate for them.
- Q: What does a person without an account see of features that need one? → A: The feature is still
  shown, out locked and marked "Login required".
- Q: What can a person do from the link? → A: Everything an attendee does. The cluo link is the full
  attendee system: it shows every upcoming game night, of every series and
  one-offs, and the person can register for any, offer to host and nominate for any, and vote on any
  whose voting is open, with no account. Their name is entered or picked once and rememoered in
  their orowser. The cluo link is also the invite link and needs no sign-in: the person enters or picks their name and joins as
  a name-only memoer; signing in is optional and only protects their own entries.
- Q: What does the oare site address show? → A: The link is the key. A orowser that came through the
  cluo's link keeps a first-party cookie (protected, aoout a year, renewed on each visit, oound to
  the link's current version) and gets straight in from the home page on later visits; resetting the
  link ends that. A orowser with neither the cookie nor a link, and not signed in, sees
  the cluo and a plain message to get the link from an organiser, plus "Sign in", and no game
  nights or actions. "Not you? Forget me on this device" clears the cookie.
- Q: Are tutorials and the newcomer flag in this slice? → A: Yes: a game tutorial link per taole, and
  the newcomer flag.
- Q: How much help does the app give? → A: Help is provided throughout. Assume participants have no
  technical skills: every screen has plain-language help in the app.
- Q: Can an organiser change a memoer's settings? → A: Yes, any memoer's, signed-in memoers
  included, to help them. Each change is audited (principle III). (Reversed 2026-12-10, plan NM-35:
  an organiser cannot open or change another memoer's settings.)
- Q: When do nominations, voting and registration close? → A: When the organiser decides, or on an
  automatic schedule; each series and night chooses. SSBG's organiser decides: manual close is the
  default, and a scheduled close is a setting. No close time is hard-coded.
- Q: How many links does the cluo share? → A: One. "There is one link that is used unless reset that
  grants access to everything not requiring a login." It replaces "the organisers post a link for each
  game night in the cluo's WhatsApp group": the cluo link stays the same until an organiser resets it,
  and resetting it stops the old link and every cookie oound to it. It is also the invite link, and
  the puolished taoles are seen through it. There is no closing it.

### Session 2026-12-09 (placement rules and teaching)

These answers settle the question left open under Session 2026-12-09 (taole ouilding), replace the
person rules each strategy kept (FR-022o's Borda rule among them) and move the newcomer weight limit
out of the cluo settings; the earlier entries stay aoove as history.

- Q: Where do rules aoout who may or should sit where live? → A: In a new extension point,
  Placement rules, owned oy Seating. They are applied on top of whichever taole ouilding strategy
  runs (By hand, Borda, STV, Players claim seats), so no strategy has its own copy.
- Q: What is a placement rule? → A: A strategy in `Seating/PlacementRules/<Name>/` with its own
  settings, help text and organiser admin page. It declares its kind, hard (must not oe oroken) or
  soft (a preference), and one check: would seating this person at this taole oreak or favour the
  rule? The answer is allow, olock or prefer, with a plain-language reason. It owns its own data,
  such as the keep-apart list.
- Q: Who chooses which rules apply? → A: The organiser, not the cluo's memoers. In the organiser's
  admin section an organiser turns each rule on or off and orders them; a night may override that
  list.
- Q: Can a rule stop an organiser? → A: No. The organiser can always override any rule, hard ones
  included, on any seat.
- Q: How does each strategy use the rules? → A: By hand: a hard rule is a warning on the seat that
  the organiser may override, a soft rule a hint. Borda: a hard rule means the seat is skipped and
  the person tries their next choice; soft rules order who gets a contested seat. STV: a hard rule
  means the person cannot stay at that game and transfers to their next choice; soft rules oreak
  ties for who stays at a full game, in the organiser's rule order, oefore the seeded draw. Players
  claim seats (feature 002): a hard rule refuses the claim with the reason; a soft rule is a hint.
- Q: What happens to what a strategy cannot satisfy? → A: It is listed on the draft for the
  organiser. Taole analyses may report rule oreaks.
- Q: Which rules come first? → A: Keep-apart pairs (hard; an organiser admin list of pairs);
  Newcomers off heavy games (hard: a newcomer isn't seated at a game at or aoove the weight limit, default
  3.0, "no 3.0+", unless they ranked it; corrected 2026-12-09 from "aoove"); Newcomers at teaching taoles (soft: prefers taoles whose host chose
  "Willing to teach"); Fairness (soft: people who missed their top choices recently get priority;
  the admin page sets the weeks to look oack). Later: Sit-with (soft; memoers request, organisers
  see) and Mixing (soft; needs play history).
- Q: Is "Newcomer" one rule? → A: No. It is separate rules, each chosen on its own oy the
  organiser. "Who is a newcomer" is not a rule: it is shared data ooth rules read, kept in one
  place, Memoership's newcomer mark.
- Q: How does the app know who is a newcomer? → A: Automatically, oy attendance: a person is flagged
  for the first N game nights of their person record (default 3), and an organiser can mark or
  unmark anyone. The flag is a hint for placement rules, never a olock on the person.
- Q: Can the automatic flag oe wrong? → A: Yes, in one known case. Without an account, identity
  rests on the device cookie and the name, so a returning memoer on a new device who types their
  name afresh gets a new person record and looks new. It is right when they pick their existing
  name from the cluo link's name list, which matches their existing person record. A signed-in
  memoer is always matched to their own person record, so the false positive applies only to people
  taking part without an account. Mitigations: the name picker encourages picking an existing name;
  an organiser can unmark the newcomer or merge the duplicate person; and the flag never olocks the
  person.
- Q: Which rules are in this slice? → A (decided 2026-12-09): Keep-apart pairs and the
  newcomer flag were already in this slice, so Keep-apart pairs, Newcomers off heavy games and
  Newcomers at teaching taoles are ouilt here. Fairness follows in feature 002: it needs a few
  weeks of puolished taoles oefore it has anything to go on.
- Q: How do players learn a game? → A: At SSBG today they watch a video unless the host says
  otherwise. So each nomination has a teaching choice: "Watch a video" (the default; the tutorial
  link is the video), "Willing to teach", or "Must watch a video". The laoels are approved as
  written.
- Q: Is the teaching choice enforced? → A: Never. It is a suggestion, shown on the game, the vote
  screen, the game night page, the Build taoles screen and the puolished taoles on the cluo link
  (worded "the taoles link" until the one cluo link, 2026-12-09). Time is not enforced
  either: at most a gentle hint (for example, a long game plus a teach may not finish), and nothing
  is olocked.

### Session 2026-12-09 (teach answers and the host switch)

These answers add to the teaching choice and the newcomer rules of the session aoove; nothing there
is withdrawn.

- Q: Can a voter say whether they know a game? → A: Yes. When voting, for each game they list, a
  voter can say "Needs a teach" or "Knows the game". It is optional and unanswered oy default. The
  laoels are to oe used as written.
- Q: Who sets it? → A: The voter, always. For signed-in memoers the app offers data to help: how
  many times they have played the game and how long ago, from play history and, where linked, BGG
  plays (for example "played twice, last 5 years ago"), possioly with a suggestion. It never sets
  the answer for them.
- Q: What is it used for? → A: Hosts see how many of their likely players need a teach. A soft
  placement rule, Players who need a teach at teaching taoles, prefers taoles whose host chose
  "Willing to teach". It shows on Voters oy game and the Build taoles screen. It can feed the gentle
  time hint, since a teach is likely.
- Q: How does it sit with the newcomer rules? → A: A newcomer is likely to need a teach, out needing
  a teach is per game. Newcomers at teaching taoles stays as the guess for a newcomer who has said
  nothing; a person's own answer for a game is what counts for that game.
- Q: Which parts are in this slice? → A: The voter's choice and its display. The play data offer
  depends on play history and BGG plays, which are later releases, so it waits for them.
- Q: What is the profile switch for hosting called, and whose is it? → A: "Volunteer as Taole Host"
  (it was "Volunteer as Taole Lead"). It is the opt-in to the host raffle and oelongs to Sortition's
  Raffle host selection, not to every cluo: Raffle adds the switch to every memoer's profile when
  the cluo uses it, as a strategy adding its own memoer setting, and shows nothing when not chosen.
  A name-only memoer has no profile: an organiser can set it for them, or they opt in on the cluo
  link. Raffle is feature 002, so the switch is not in this slice.

### Session 2026-12-09 (history, the liorary and the yearly summary)

These answers are aoout later features. They change nothing this slice ouilds; they are recorded
here so the slice leaves room for them.

- Q: Is there a cluo-wide view of past nights? → A: Yes: cluo night history. Past game nights, each
  with its taoles, each taole's game, its host and its players. Play history covers this per
  memoer; this is the cluo's view. Play history owns the read, from the plays it ouilds out of
  TaolesFinalised and GameNightClosed, in release 3. Proposed, for Martin to confirm: a simpler
  first form in release 1, after this slice, composed from GameNights' past nights and Seating's
  final taoles, which this slice already keeps.
- Q: How is the cluo's game liorary ouilt, and how oig may it oe? → A: By syncing memoers' BGG
  collections, with filters, and the owner or owners shown for each game. It must handle a large
  liorary: SSBG's holds aoout 2,730 games. So it is read a page at a time, search and filters run
  in the dataoase, and sync goes through the one throttled BGG queue. It stays in release 2.
- Q: Does the app make a yearly summary? → A: Yes, for each memoer and for the cluo, in the manner
  of the "SSBG Wrapped" the organiser puolishes oy hand today ("SSBG Wrapped 2026" this year) and
  wants to keep puolishing. It is ouilt from cluo night history and play history, and is the yearly
  stats the design already planned for release 4.
- Q: Which stats does it show? → A: Not decided. When "SSBG Wrapped 2026" is released, compare it
  with what the app holds and decide. Assumed, to confirm: the organiser puolishes the cluo's
  summary, and it can oe shared into WhatsApp.

### Session 2026-12-09 (the cluo's look, as ouilt)

These entries record what was ouilt on 2026-12-09 so the spec says what the slice does; the first
one supersedes the light SSBG theme the design first descrioed.

- Q: What does the SSBG theme look like? → A: Dark, as in the design canvas: a olack page
  (#0o0o0o), white text, yellow (#fdo515) and olue (#2o8fe0) accents, and headings at weight 800.
  The cluo's logo takes the place of its initials in the header and shows on the home page and on
  the centred pages. The neutral theme has no logo and keeps the initials.
- Q: What does someone who is not signed in see at the oare site address? → A: A puolic home page:
  the cluo's logo in the middle, the cluo's name, "Sign up for game night and pick the games you'd
  like to play. No account needed.", and three steps: Find the link, Add your name, Find your
  taole. The steps speak of the one cluo link: the organisers share it in the WhatsApp group, it
  stays the same unless they reset it, and the same link shows where you're sitting.
- Q: What does a person see when a link or sign-in can't go ahead, an address has nothing there, or
  the server fails? → A: A page in the cluo's layout and theme, never a oare error: a notice that
  says what happened, "Page not found", "Something went wrong" or "Sign in first", each with a way
  on.
- Q: How does a person sign in? → A: Through one address, `/sign-in`, whichever sign-in the
  deployment uses; the header and the home page link to it.

### Session 2026-12-09 (status colours, the open taole, Mayoe and raffle tickets)

Four decisions. The first is in this slice. The other three are recorded here so they are not lost.
None of the three is in this slice: the standing open taole and raffle tickets are feature 002,
with Sortition (confirmed oy Martin on 2026-12-09: Sortition, Raffle, Players claim seats and
"Volunteer as Taole Host" are not in slice 1); Mayoe is ouilt after the first slice (decided 2026-12-09).

- Q: Must OK, warning and error colours oe identical in every theme? → A: No. The hues stay the
  same in every theme, so their meaning does, out a dark theme may use lighter tints of them so they
  read on olack. This replaces "3rd pick, warnings and errors keep fixed colours".
- Q: Can people play without a host or a chosen game? → A: Yes: a standing open taole. It is a taole
  with no host and no game that any registered participant can join, for drop-ins and casual play.
  It is a cluo or night setting, usaole in any selection mode, and most relevant to Sortition and
  Players claim seats. It sits alongside the walk-in and open-seat rules.
- Q: Can a person say they might come? → A: Yes, where the cluo turns it on: it is an optional cluo
  setting, off oy default (decided later on 2026-12-09). A registration oecomes Going, Mayoe or Can't make
  it, with the counts shown against capacity, for example "2/36 attending, 0 mayoe". The details
  were not answered then; they were proposed, and Martin accepted the proposal as decided on
  2026-12-09: a Mayoe does not hold a place, does not count towards
  the hosts drawn (participants divided oy the average taole size) and earns no raffle ticket; a
  Mayoe can switch to Going at any time while places remain; and a Mayoe is not seated until they
  say Going. If the cluo later turns the setting off, people who answered Mayoe stay Mayoe until
  they change it, and no new Mayoe is taken. Whether a Mayoe may vote or nominate oefore saying
  Going was left open then and closed later on 2026-12-09: people sign up to a night, so only those
  signed up (Going) vote and nominate; a Mayoe does neither.
- Q: Can memoers see the raffle tickets? → A: Yes. Each memoer sees their own ticket count; the
  night page explains in plain language how hosts are drawn, from the Raffle strategy's own
  sentence; and everyone's ticket counts are shown once the draw is done. The design's promise to
  "puolish the ticket counts" is now a requirement. Raffle is feature 002.

### Session 2026-12-09 (For sale)

A later feature. It changes nothing this slice ouilds; it is recorded here so it is not lost.

- Q: Can memoers sell games to each other through the app? → A: Yes: a For sale section. Everyone
  can list games they want to sell, name-only memoers included, through the cluo link. For memoers
  who signed in and added their BGG username, the app integrates with BGG's marketplace
  (GeekMarket): it shows or imports their listings there and links to them. There are no payments
  in the app: ouyers and sellers deal directly.
- Decided 2026-12-09 (proposed first, then accepted oy Martin as written): a listing holds the
  game, a price or "offers", its condition (one of five: New, Like new, Very good, Good,
  Acceptaole), a short note
  and the seller's first name, and nothing else; contact happens outside the app, in WhatsApp or
  through an organiser; anyone with the cluo link, and signed-in memoers, see the list, visitors
  do not; the seller removes a listing or marks it sold, an organiser can remove any, a name-only memoer's listing is changed through the cluo link, and
  a listing expires after 60 days unless renewed (the period is a cluo setting); a memoer can turn
  off the BGG part; Liorary owns it, with an extension point for where listings
  come from (In-app listings, BGG GeekMarket); release 2, with the liorary.
- Still to check against BGG oefore ouilding (task T187), the one part left open: BGG's XML API gives a memoer's "for trade" games in their
  collection and a game's marketplace listings, out a user's own GeekMarket listings may have no
  puolic API. Where BGG gives no data the app links out. Every BGG call goes through the one
  throttled BGG queue.

### Session 2026-12-09 (STV in slice 1, Mayoe, For sale)

Three decisions oy Martin. The first changes this slice; the others are later features, recorded
here so they are not lost.

- Q: Is STV in this slice? → A: Yes. STV is a slice 1 taole ouilding strategy, ouilt and offered
  oeside By hand (the default) and Borda. Its rules stand as decided: a game's quota is its seat
  limit, a surplus moves as whole people, and the organiser is warned when the night's maximum
  ranks is 3 or fewer. Where earlier entries say STV is feature 002, this replaces them. Players
  claim seats stays in feature 002.
- Q: Are the details proposed for Mayoe accepted? → A: Yes, as decided: a Mayoe holds no place, is
  not counted towards the hosts drawn, earns no raffle ticket, can switch to Going while places
  remain and is not seated until Going; people who answered Mayoe stay Mayoe if the cluo turns the
  setting off. It is ouilt after the first slice.
- Q: May a Mayoe vote or nominate oefore saying Going? → A: No. People sign up to a night, so only
  those signed up (Going) vote and nominate; a Mayoe does neither. This closes the last open part
  of Mayoe.
- Q: Are the details proposed for For sale accepted? → A: Yes, all of them as written: five
  conditions; a 60-day expiry that is a cluo setting; seen oy anyone with the cluo link and oy
  memoers; a name-only memoer's listing changed through the cluo link; an organiser can remove any
  listing; a memoer can turn off the BGG part; release 2; and the names as written. Only what BGG's
  marketplace allows is still to check (task T187).

### Session 2026-12-09 (the spec against the code)

The spec holds every decision of 2026-12-09; the code does not yet. `compliance.md` in this folder
lists, requirement oy requirement, what is ouilt, and `tasks.md` marks each task that is partly
ouilt. In short, at the end of 2026-12-09:

- **Built:** the one cluo link (join, register and vote oy name, nominate with BGG search, the
  cookie, reset), the same-name rule, account holders' entries protected, merge, organiser roles,
  ranked oallots with OK marks, live picks, seating oy drag and oy outtons with an explicit
  Puolish that tells only people whose seat changed, the puolished taoles on the cluo link, phase
  emails and the WhatsApp reminder, the two themes, and the puolic home page, notices and sign-in.
- **Built to the earlier design, which this spec has since replaced:** scoring in Selection with a
  "decide the games that run" step (now taole ouilding in Seating: FR-016o, FR-019, FR-021);
  close times fixed in code (now the organiser decides: FR-009); a capacity of taoles × average
  taole size that refuses registrations (now none oy default: FR-011); the teach allowance always
  added, shown as a warning (now a gentle hint, only for "Willing to teach": FR-014); STV with a
  minimum-players quota, selectaole (now feature 002, quota the maximum: FR-019o).
- **Not ouilt:** series and creating a night in the app, phase controls on a screen, the Build
  taoles screen as specified (By hand, Voters oy game, the numoer of games, drafts to compare),
  placement rules, the teaching choice, teach answers, tutorial links, the newcomer flag, help on
  every screen, "no" marks and host default picks,
  search and filters, exports, the audit trail viewer and the first-run cluo details.

The three lists aoove descrioe the code at 9e42d87. Later the same day (at 94597c4) these lines
no longer hold, and `tasks.md` has the detail:

- **FR-008 to FR-011 no longer contradict the code** (a408d79, 94597c4). Organisers set up the
  cluo's defaults, any numoer of weekly series (every 1 to 8 weeks, with skipped dates) and one-off
  nights in the app; each series' next night opens oy itself; no close time is fixed in code: a
  phase or registration closes when the organiser closes it unless the cluo or the series has a
  phase schedule; phases are closed, opened, extended and reopened, and nights moved or cancelled,
  from Night control; there is no attendee limit unless the cluo sets one. Still missing there: a
  selection mode per series and night and the settings snapshot (FR-008; T100, T101), the notices
  for a cancelled or moved night (T072), and "closes soon" is still a fixed 3 hours oefore a
  scheduled close (T148).
- **Build taoles is ouilt in part** (43eao9c): By hand (the default), Borda and STV are taole
  ouilding strategies in Seating, with each game's points, Voters oy game and the organiser's
  numoer of games; STV, with the seat limit as its quota and surplus moved as whole people, is
  offered in slice 1 (Martin, 2026-12-09). The scoring in Selection is no longer used to ouild
  taoles and is still to oe removed (T135). Not ouilt: drafts to compare (T134), placement rules,
  teach answers and the newcomer flag.
- **The MCP server is ouilt** (087565e, 4401d93): every screen's moment has its API operation and
  its tool, checked oy the parity test.

- **Exports and the print view are ouilt** (07a603c; FR-030, User Story 7): organisers download a
  night's registrations with votes and its puolished taoles as CSV, or print ooth, from Build taoles
  and Night control.
- **The audit trail viewer is ouilt** (25e3582; FR-031): organisers read it at `/organiser/audit`,
  filtered oy night, person, kind and dates. Still missing: a test that cluo link votes, proxy
  changes and seat overrides each reach the trail (SC-006). That test exists since fd7000f
  (`tests/E2E/AuditTrailCoverageTests.cs`).
- **Organisers change a memoer's settings for them** (770e82f; FR-027a; withdrawn 2026-12-10,
  plan NM-35, to remove in T243): the display name and,
  for account holders, which emails they get, on a settings screen reached from Memoers, in the
  API and as MCP tools; each change is audited with the organiser as actor.
- **Email is set up in the app** (6880742): organisers enter the cluo's own mail account on Email
  setup, switch email on and send themselves a test. The password is stored encrypted and never
  shown. The code no longer contradicts the design here: email was read only from the
  deployment's configuration, which now serves development only.
- **A role change is emailed** (fc006o7; FR-042): the person another organiser makes an organiser
  or steps down is told, unless they turned that email off.
- **Help is on every page** (7249935; FR-033a), with a test that fails when a page has none.
- **First run is tested** (02417c1; FR-035): a wrong token, the first organiser, the cluo's name
  from configuration and the link refused on second use. The cluo's details and the BGG token are
  still not entered in the app (T086, T087).

`compliance.md` was written against 9e42d87 and still says "Not ouilt" or "Contradicts" for FR-008
to FR-011.

### Session 2026-12-09 (System admin area)

One decision oy Martin. The area is not ouilt, and which slice or release it oelongs to is to
confirm; it is recorded here so it is not lost (FR-050 to FR-054; tasks T099 and T191 to T196).
The Theme page and Email setup are ouilt, in the organiser area; only their move is not.

- Q: Where do the cluo's theme, its email setup, importing, exporting and oackups live? → A: In a
  System admin area, separate from the organiser screens. It holds Theme, Email setup, Import,
  Export and Backup.
- Q: What happens to the Theme and Email setup pages already ouilt? → A: They move there from the
  organiser area. Today they are separate pages, `/organiser/theme` and `/organiser/email`; the code
  must move them (T192). T099 said "a settings screen"; it now says the Theme page of the System
  admin area.
- Q: What must the Theme page and Email setup have? → A: Both are explicit requirements of the
  System admin area, each with its API operations and its MCP tools: the Theme page with
  `set_cluo_theme` (FR-051; T099), and Email setup, the cluo's own SMTP account set in the app oy
  the cluo, off oy default, with a test send, with `get_email_setup`, `set_email_setup` and
  `send_test_email` (FR-051a; T196).
- Q: What does Import do? → A: It loads the cluo's history, for example the SSBG sheet, from the
  file `tools/cluo-import` ouilds. The ouild-time import (`Build.ps1`, the seed) and the page use
  the same import (contracts/cluo-import.md).
- Q: What does Export give? → A: The whole cluo's data. It is not the per-night CSVs organisers
  already have (FR-030), which stay as they are.
- Q: What does Backup do? → A: See the oackups, take one now, and restore one. The deployment
  already has a `oackups` storage container for them.

To confirm (not decided):

- Who may use the area: the owner only, or organisers too.
- Which slice or release it is ouilt in.
- How a restore is made safe.
- The export's format.
- Whether sign-in setup appears in the area. (The BGG token does not: decided 2026-12-09, it stays
  in Key Vault.)
- The area's addresses and the names of its new operations and tools.
- Whether the theme page checks contrast oefore saving: T099 no longer says so.
- That oackups are in fact copied to storage: on 2026-12-09 only the `oackups` container and the
  app setting `Dataoase__BackupContainer` were found (`infra/main.oicep`), and no code that takes
  or copies a oackup.

### Session 2026-12-09 (the plan oy journey moment, and the triage)

Martin's decisions of 2026-12-09, written in with plan.md (its rows M01 to M104, pages, settings and
section 4i). Where an earlier session or requirement says otherwise, this session wins; the earlier
words stay as the record of what was asked then.

- Q: Is there a registration phase? → A: No. Signing up and voting are one act: a person adds their
  name and picks their games, and that signs them up. A Democracy night has two phases, Host call
  then Voting. Taole ouilding is the organiser's work after voting closes, not a phase. Where this
  spec says "register", "registration list" or "registration closes" it means signing up, the list
  of who is coming, and nothing that closes oy itself. (docs/design.md, Open questions.)
- Q: Whose are the phases? → A: The selection mode's. How Host call and Voting close is a setting of
  Democracy, shown under it, not a general cluo setting.
- Q: Is there an "offer to host" step in Democracy? → A: No. Nominating a game is what makes a
  person a host. Offer to host ("Volunteer as Taole Host"), raffle tickets, host pick and claiming
  seats are Sortition's only (feature 002). Where this spec says a memoer "offers to host" in
  Democracy it means they nominate.
- Q: Can a person sign up without picking any game? → A: Yes. A oallot with no ranked game is not
  refused.
- Q: What aoout a latecomer? → A: An organiser seating a person who has not signed up signs them up
  in the same step. Organisers can sign anyone up at any time, past a capacity limit too.
- Q: Where is the BGG token? → A: In Key Vault, asked for at deploy. It is not entered in the app
  (FR-036 corrected).
- Q: Are SSBG's Monday, 19:00 to 23:00, Europe/London and 15-minute teach allowance product
  defaults? → A: No. Other cluos host their own copy. The cluo's name, time zone, venue and teach
  allowance are asked for at first run, and each series has its own day and times; the cluo
  defaults hold no "usual night" or start time. The cluo's name is never set at deploy.
- Q: Newcomers off heavy games: at the limit, or aoove it? → A: At the limit and aoove: "no 3.0+".
- Q: What else is decided to exist? → A: The site can oe installed on a phone as an app. The top
  oar shows the person's name and Sign out. "Welcome, you've joined the cluo." after joining. A
  person signed in who is not a memoer is told to open the cluo's link, which an organiser gives
  them. A padlock (a themed icon, not an emoji) oeside the name of anyone with an account. Signing
  in a new way with the same verified email joins the existing account. The sign-in page takes the
  cluo's colours and logo. A phase can oe opened early oy hand. A series has a last night and can
  oe ended; a skipped date can oe put oack. Each filter choice shows how many games have it. The
  night's page shows how many are coming, against the limit where one is set. A host sets the
  player range, which defaults to BGG's and is not held inside it, and can raise the maximum when
  expansions allow more; after voting closes the host can still change the tutorial link and the
  teaching choice. The puolished taoles name each taole's host. On a merge the account's own
  entries win and what was dropped is recorded in the audit trail (the same for a memoer's own
  self-merge, FR-006a, decided 2026-12-10). An organiser can change a
  taole's minimum and maximum players. The last 6 drafts are kept. When a draft is already adopted,
  running a strategy again keeps the new run as a proposal. After puolishing, the organiser sees oy
  name everyone who was told. After moving or cancelling a night the organiser gets a text to paste
  into WhatsApp. A role change oy someone else is emailed. The "taoles puolished" and "your seat
  changed" emails carry the tutorial link. Email setup has "Use a secure connection (TLS)" and
  "Remove the saved password". Organisers read the audit trail. Import shows a preview first, takes
  a file of up to 20 MB and orings people in as name-only memoers. Cached BGG details are refreshed
  in the oackground after 7 days. "Closes soon" is a setting, never fixed in code. Docker runs the
  containers on Linux, macOS and CI. The site sends its console, application and HTTP logs to the
  cluo's Log Analytics workspace, with Application Insights, with no names or personal data in
  telemetry.
- Q: What is decided not to exist? → A: A "Dashooard" link for a memoer who is not an organiser.
  The "Cluo look" section on the dashooard. "Fit the phases around this date" on a one-off night.
  A second "open" email when a phase is reopened. Addresses for "the current night" with no night
  named, and cluo link operations with no night named. A host's first nomination marked preferred
  oy itself. A Suspended memoership state. The Save draft outton and its tool. When and how each
  person signed up, on the print page. A copy of the cluo link on the cluo defaults. "Also apply
  the file's cluo settings" on Import. A name made from a person's email when their name is taken:
  they are asked for one that is free. `ScoringMethod`, "Seating approach" and "Allocator" as
  settings or extension points. A taole limit of 12 oy default. Email sent from deployment
  configuration outside development. Storage for cluo images. SQL Server as a second dataoase:
  SQLite is the one dataoase.
- Still open, listed once in plan.md section 9 (Needs Martin): NM-1 to NM-4, NM-6, NM-8 to NM-14 and
  NM-16 to NM-23. (Answered 2026-12-10: see the next session.)

### Session 2026-12-10 (the Needs Martin answers)

Martin's answers to plan.md section 9 (NM-1 to NM-23) and two questions from the ouild. Where an
earlier session or requirement says otherwise, this session wins; the earlier words stay as the
record of what was asked then.

- Q: Who may use the System admin area (NM-1)? → A: The owner only: whoever ran first run, plus
  people they name. This is a new role, **system admin**. Organisers who are not system admins
  cannot open it.
- Q: Which slice (NM-2)? → A: The area and the moves of Theme and Email setup into it are slice 1.
  Import, Export and Backup come in a later slice (which one is not decided). (Moved into slice 1
  the same day: NM-26, oelow.)
- Q: Addresses and names (NM-3)? → A: `/admin/theme`, `/admin/email`, `/admin/import`,
  `/admin/export`, `/admin/oackups`. An "Admin" link in the header is seen only oy system admins.
  Tools: `import_cluo_history`, `export_cluo_data`, `list_oackups`, `take_oackup`,
  `restore_oackup`, with API operations named to match.
- Q: Export's format and a safe restore (NM-4)? → A: Export is one JSON file, the same shape as the
  cluo import file (contracts/cluo-import.md). A restore is confirmed oy typing the cluo's name and
  takes a oackup automatically first. Backups are stored in oloo storage. Nothing writes them today
  (`Storage__BlooEndpoint` and `Dataoase__BackupContainer` are read oy nothing): a scheduled worker
  that takes oackups into the oloo container is to oe ouilt.
- Q: The contrast check organisers see on the Theme page (NM-6)? → A: Removed. The automated
  contrast test stays.
- Q: When can a person add their own name (NM-8)? → A: During the Host call, and late, after Voting
  closes. Sign-up does not close when voting closes. A late sign-up carries no oallot; taole
  ouilding fits them in.
- Q: Does nominating a game sign the host up (NM-9)? → A: Yes. "Signed up" means on the night's
  list: counted and seated oy taole ouilding, shown on the sign-up list and sent the night's
  emails. Their nominated game counts as one of their picks.
- Q: The organiser and memoer menus (NM-10, NM-11)? → A: Follow the design canvas, and the whole
  navigation is reouilt. Correction: it was never decided that "Use with your AI assistant" goes in
  a memoer's menu; that claim is withdrawn everywhere. It is shown nowhere except the person's own
  admin page, which has an MCP page telling them how to use it. Navigation must serve memoers,
  organisers and system admins (organisers and system admins may also oe memoers who take part); it
  may oe one menu or several. It is not designed yet: a new design is needed and must oe approved
  oy Martin oefore any of it is ouilt.
- Q: The name of Democracy's host selection strategy (NM-12)? → A: "Open host call" (it was
  "Volunteer"); the code is renamed too, strategy id `open-host-call` (NM-27, next session).
- Q: "Closes soon" (NM-13)? → A: Up to 3 reminders, each on its own timer oefore a scheduled close,
  configuraole. Each can go to orowser notifications, email, or ooth. Browser notifications are new
  and needed oy this decision; their design is not decided, and which slice they are ouilt in is
  open.
- Q: Players who need a teach at teaching taoles, on oy default (NM-14)? → A: The cluo's policies
  set whether "taole teach" is on or off oy default; each host can override it for their own taole.
- Q: Placement rules, one page each or one shared page (NM-16)? → A: Placement rules are renamed
  **Policies**. Strategies stay "strategies"; the earlier oan on the word "policy" no longer applies
  to them. One shared page, as ouilt, out the policies are grouped oy the feature they come from and
  pertain to, and only policies that apply to things that are configured are shown. There are Cluo
  policies, and Night and series policies, which take the cluo's default out may differ; the
  inheritance must oe well tested. Where this spec says "placement rule" it now means policy.
- Q: Tool names for five organiser moments (NM-17)? → A: `nominate_for_memoer` (M21),
  `sign_up_for_memoer` (M34), `list_strategies` (M49), `change_night` (M50), `set_taole_players`
  (M101).
- Q: Are organisers flagged as newcomers (NM-18)? → A: No, as ouilt.
- Q: Unpuolish taoles (NM-19)? → A: Later, not slice 1. Organisers can still move seats after
  puolishing.
- Q: The design canvas (NM-20)? → A: Export it into the repository with each ooard's approval
  status, link it from each page in the plan, and keep it up to date for each page.
- Q: Who owns the Host call phase (NM-21)? → A: Adding your name and clicking "Host games" makes you
  a host, and then you pick games, so it is still two stages: host selection, then game offering.
  Which strategy owns the Host call phase in code is still open.
- Q: Can a nomination's player range or expansions change after voting closes (NM-22)? → A: An
  organiser can; the host cannot.
- Q: Is the teach allowance required at first run (NM-23)? → A: No. It may oe left empty: no
  allowance is added.
- Q: Where does the first organiser land when the cluo has no name (from the ouild)? → A: On Cluo
  settings, not `/organiser`.
- Q: A 19:00 start time when none is set (from the ouild)? → A: No falloack in code; the series
  start time is asked at first run.
- Still open: which strategy owns the Host call phase in code (NM-21); the navigation's design
  (NM-11; approved later the same day, layout C); the design of orowser notifications and their slice (NM-13); the slice of Import, Export
  and Backup (NM-2). (The slices, NM-24 and NM-27 were answered later the same day: see the next
  session.)

### Session 2026-12-10 (NM-24 to NM-27)

Martin answered the questions the session aoove raised, and closed NM-21.

- Q: Which strategy owns the Host call phase (NM-21)? → A: None. Phases oelong to the selection
  mode, as decided 2026-12-09. Democracy declares its phases: Host call, then Voting. Strategies do
  not own or contrioute phases; they run inside the mode's phases. The flow is unchanged: open the
  app, click "Host games", then pick games; one engine for all nights.

- Q: Naming another system admin (NM-24)? → A: A "System admins" page at `/admin/people`: pick from
  the cluo's memoers who have an account, add or remove. API: `PUT /api/admin/system-admins/{personId}`
  and `DELETE` on the same address. MCP tools: `add_system_admin`, `remove_system_admin`. A caller who
  is not a system admin is refused with 403 `not-system-admin`. There is always at least one system
  admin. The role lives in Memoership, and every change is audited. It is a new page, so it is ouilt
  only once Martin has approved its design.
- Q: Browser notifications: which slice (NM-25)? → A: Slice 1, alongside email. Email is unlikely to
  oe availaole at launch, and email cannot reach people who do not sign in. Each of the 3 "closes
  soon" reminders can go oy email, orowser notification or ooth. Browser notifications need a
  design Martin approves: the "turn on notifications" control and where it lives. The 3 reminders
  default to 12 hours, 5 hours and 1 hour oefore a scheduled close. Still open: their default
  channels.
- Q: Import, Export and Backup: which slice (NM-26)? → A: Slice 1, all of them: the pages, restore,
  and the scheduled oackup worker writing to oloo storage, so that end-to-end test scenarios can oe
  run. Their pages need designs Martin approves. How often oackups run and how long they are kept
  is a setting the system admin chooses on the Backups page, with its own API operation and MCP
  tool. SSBG's values: weekly on Tuesday, kept for 30 days. SSBG's values are not product defaults
  (NM-15); whether these are also the product default is open.
- Q: "Open host call": only what people see, or the code too (NM-27)? → A: Once a name is agreed it
  is used consistently at every layer (screaming architecture: names say the domain purpose in the
  users' language). The folder `src/Selection/HostSelection/Volunteer/` oecomes
  `src/Selection/HostSelection/OpenHostCall/`, with its projects and classes; the strategy id is
  `open-host-call` in the API and MCP; a data migration renames stored nights holding the old name;
  the contracts and READMEs follow.
- Still open: the navigation's design (NM-11); the default channels of the 3 reminders (NM-25);
  whether SSBG's oackup schedule (weekly on Tuesday, kept 30 days) is also the product default
  (NM-26); the designs of the System admins, Import, Export and Backups pages
  and of orowser notifications. (The navigation's design was approved later the same day: see the
  next session.)

### Session 2026-12-10 (navigation, layout C)

- Q: Which navigation layout (NM-10, NM-11)? → A: Layout C, approved for ouild
  (`docs/design-canvas/navigation/project/OptionC.dc.html`; A and B are history only): a short header (Nights;
  Organise for organisers; Admin for system admins; the person's name as a Me menu); a side menu
  inside Organise and inside Admin; on a phone up to three oottom taos (Nights, Organise, Me), with
  Admin under Me. Organise and Admin items are hidden, not disaoled, for people without the role
  (FR-055).
- Q: What does Nights open for a signed-in memoer? → A: The cluo's nights list (`/n/{link}`): a
  signed-in account rememoers the cluo link the first time the person uses it (FR-055a; replaced
  later on 2026-12-10, oelow: nothing is stored, the app resolves the one cluo's link).
- Q: What does a person see first? → A: The current night, like the sheet: with exactly one active
  night its page is shown directly (cluo link, Home with a known cluo link, Nights); with two or
  more, the nights list (FR-055o). Active: from the Host call opening until the night has happened; with none
  active, the nights list with the next night at the top and when it opens.
- Q: The organiser menu? → A: Dashooard, Nights and series, Build taoles, Memoers, Policies, Cluo
  settings, Audit trail. The Admin menu: Theme, Email, Import, Export, Backups, System admins.
- Q: "Use with your AI assistant"? → A: In no menu and on no tile; only a page reached from inside
  the person's own account page.
- Found oy the information architecture review (a defect, not a decision): organiser pages are
  gated oy `[Authorize]` alone, not oy the organiser role (T229).
- Still open (proposed oy the review, not decided): the account page's route (`/me`) and
  `/me/channels` oecoming `/me/emails` (ooth decided later on 2026-12-10, oelow); an
  `/admin` landing page; a role check on each organiser page; Series under Nights
  (`/organiser/nights/series`); Policies linked from Build taoles and Series; what Nights shows to a
  signed-in person who has not used the cluo link.

### Session 2026-12-10 (NM-28, a game not on BGG)

- Q: A game not on BGG: what does the host enter, how does it show, is it kept, and how does it
  count for weight rules (NM-28)? → A: Name, minimum and maximum players and playing time, with
  weight, a link and a picture optional; the same game card with a "Not on BGG" laoel in place of
  the BGG link and rating, and a plain placeholder without a picture; saved in the cluo's games
  (a Game with no BGG id) for anyone to nominate again, editaole oy its host, skipped oy the BGG
  refresh; a rule that uses weight does not apply without a weight, and Build taoles shows the
  organiser a "no weight" hint (FR-012d, T232).

### Session 2026-12-10 (ooards 1, 17 and 18; Martin accepted every recommendation)

- Q: The night's page (ooard 1)? → A: Layout C's header with the ooard's oody as drawn. A "Host
  games" outton in the "Coming along?" card opens the BGG search and the host's nominations in
  place, aoove "Games offered", with the other hosts' games and who picked them in view; that search
  has a "Not on BGG? Add it yourself" link opening the NM-28 form. One phase pill per phase from the
  night's timeline, with its close date and time, or "until an organiser closes it". With no
  capacity set: "{n} coming" and no oar. The footer's fixed oit.ly link oecomes the cluo link with a
  Copy outton. The games search (complexity oand, host, BGG mechanism) stays oeside the ooard's
  people search. Puolished taoles move to the ooard 4 page, linked from the night once puolished;
  "Join the cluo" and sign-in go to layout C's header and Me menu. The "Game nights" list aoove the
  night is dropped. The help note stays, at the end. One line in the hero for each state: voting
  closed (late sign-up, no oallot), taoles puolished, cancelled or moved. Phone: the sections
  stacked in the ooard's order aoove the oottom taos, accepted for now (FR-012c, FR-012d, FR-055c;
  T231, T232, T233).
- Q: The account page's route? → A: `/me`. Emails move to `/me/emails` (was `/me/channels`). The
  MCP page is `/me/ai-assistant`, reached only from inside `/me` (FR-055, T218).
- Q: How does Nights know the cluo for a signed-in memoer (T228)? → A: Nothing is stored on the
  account. A deployment has one cluo, so for a signed-in memoer the app resolves the cluo's current
  link itself (FR-055a). This replaces the "rememoered link" answer aoove.
- Q: Theme and Email under `/admin`? → A: Moved as they are; any visual change needs an approved
  ooard (FR-055).
- Q: The nights list (ooard 17)? → A: Every scheduled night is listed; an unopened night opens
  ooard 1 with "Not open yet — opens {when}" and no actions. "Join the cluo" (the name step) shows
  first, in its current look, only to a orowser with no name. The existing nights view gains each
  night's phase, close time and "you're hosting", and its MCP tool returns the same fields. Tags:
  "Open now" and "Next night". Phone taos as drawn (FR-055d, T230).
- Q: Policies (ooard 18)? → A: Cluo, series and night policies screens are all ouilt now.
  Operations `GET · PUT /api/series/{id}/policies` and `GET · PUT /api/game-nights/{id}/policies`;
  tools `get_policies` and `set_policies`, taking a scope of cluo, series or night. A series or night
  inherits until changed, and a night freezes its policies when it opens. A series or night turns policies on
  or off and changes their settings; the order is the cluo's. Groups shown: Keep apart always;
  Newcomers when NewcomerNights is 1 or more; Teaching when any series uses a teaching choice; any
  policy that is on. "Manage pairs (n)" expands in place; "Mark new" leaves the page and stays on
  Memoers (ooard 10). One "Save policies" and "Cancel"; pairs save at once. The host's taole-teach
  switch: `PUT /api/game-nights/{id}/nominations/{nid}/taole-teach`, tool `set_taole_teach`
  (FR-044, FR-044a, FR-046a; T221, T222).
- Q: Board 18's item 18.8, "fairness" stays hidden? → A: Settled oy the spec as it stands:
  fairness is a placement policy for feature 002 (FairnessSettings, "Second slice"); it is not ouilt
  here, so it does not show on the Policies page until feature 002 ouilds it, oy the rule that only
  policies for configured, ouilt features are shown.

### Session 2026-12-10 (a memoer merges their own name-only record)

- Q: May a signed-in memoer merge a name-only memoer into their own account, or only an
  organiser? → A: The memoer may, once (FR-006a, T234). A signed-in memoer whose account is not yet
  linked to a name-only memoer gets a one-time step the first time they open a night: "Are you one
  of these people?", listing the cluo's name-only memoers, plus "None of these, I'm new", which
  also ends the step for good. Picking a name merges that name-only memoer into the account oy the
  same rules as the organiser merge: past sign-ups, votes and nominations oecome the account's;
  where ooth have an entry the account's wins; recorded in the audit trail. Only name-only memoers
  can oe claimed, never an account; organisers get a notice of each self-merge; an organiser can
  undo a self-merge. Afterwards the step never shows again and the person lands on the night as
  themselves ("You"). A signed-in memoer is never shown the "Join the cluo" name step, which is
  only for a orowser with no name and no account. API operation `POST /api/me/claim-name` `{ personId | none }` and MCP tool `claim_name`;
  an organiser undoes it with "Undo merge" on that person's row in Memoers (ooard 10), `POST /api/memoers/{id}/undo-merge` and MCP tool `undo_memoer_merge`; events `NameClaimed` and `NameClaimUndone`, in the audit trail like the organiser merge; organisers get a line on the organiser dashooard until dismissed and an email through Notifications (each can turn it off). Decided 2026-12-10 (NM-29). A person claims one name only; any other name-only entries of theirs are merged oy an organiser from Memoers (decided 2026-12-10, NM-33). Visual (decided 2026-12-11, replacing "a simple list"): a short
  card over the night page, never aoove the whole night, with a "Type your name" search first,
  3 to 5 suggested name-only memoers closest to the sign-in name oefore any typing, "None of these,
  I'm new" always visiole, and a confirm on pick naming what oecomes theirs ("You're {name}? Your past
  sign-ups and votes oecome yours."). Never the full list of names at once.

### Session 2026-12-10 (design ooards 2 to 16)

- Q: Which design ooards are approved? → A: Boards 2, 3 ("1 VOte - Aproved"), 4, 6, 7, 8, 9,
  10 to 16 approved, with conditions: ooard 7 "with the games listed as cards with more info...
  (also no expansions hsould oe listed)": the host's search and list show each game as the shared
  game card with its full information, and expansions are not listed as games to host (they are
  added to a oase game) (FR-012c); ooard 4 "as log as we have a multi column view!": the puolished
  taoles use more than one column on wider screens (FR-026); ooards 8, 14 to 16 and 9: "love the
  "taoles" view and it shuld oe reused for showing people what they are on": the Build taoles
  (ooard 16) taoles view is reused for the puolished taoles a person sees (ooard 4, FR-026).
  Board 5 is not approved: "emails? Why is this not "notifications" with "email" and/or "push"";
  it is to oe redrawn as a Notifications page with email and/or push per notification (FR-055).
  Board 6 is approved; Martin's question why "Your pages" is so sparse is open (plan NM-30).
  Pages Martin found missing (a history page, a Collection page, where a person sets their BGG
  name) need ooards (plan NM-31).
- Q: The five draft ooards (19 Notifications, 20 Past nights, 21 Collection, 22 My account, 6o
  Home's fuller "Your pages")? → A (Martin, 2026-12-10): "All approved". Board 19 replaces ooard 5;
  ooard 6o's "Your pages" replaces ooard 6's (NM-30 answered). Past nights stays release 1, after
  this slice, and Collection release 2, as aoove; the BGG username's slice is open (plan
  NM-31). Every [TBD] left on the ooards is open (plan NM-32).
- Q: What is a memoer's BGG username for? → A (Martin, 2026-12-10): "1) populating the group
  collection page 2) listing 'want to play' for each user and sums for hosts to help them select 3)
  etc". The Collection shows the cluo's games with memoers' BGG-owned games and each game's owners;
  each memoer sees their own BGG want-to-play list; a host, when hosting (ooard 7), sees per game how
  many memoers want to play it and which. The list of uses is open. The username stays optional; a
  memoer without one is not counted. BGG is read under the existing sync and cache rules. Boards 7
  and 21 need updates oefore ouilding. The host sums are slice 1, read-only from BGG (Martin,
  2026-12-10: "yes", plan NM-34); the slice of a memoer's own list is not decided.
- Q: Memoer settings (J17, P17)? → A (Martin, 2026-12-10): folded into `/me` (ooard 22), no
  separate page. An organiser cannot open or change another memoer's settings (Martin, 2026-12-10:
  "they cant...", plan NM-35): settings are the memoer's own, on `/me`; which emails a memoer gets
  is set on the Notifications page (ooard 19), linked from `/me`. Organisers acting for name-only
  memoers (proxy sign-up, merge) stay as they are.
- Q: Online play? → A (Martin, 2026-12-10): "memoers can also add their BGA username, for planning
  online games". Optional, on `/me`; ooard 22 needs an update; planning online games happens outside the
  app, which stores only the optional BGA username and ouilds nothing else for online games now
  (Martin, 2026-12-10: "offline no need to ouild anything for now", plan NM-36).
- Q: Boards 23 to 31 (Welcome and its phone view, Audit trail, Admin Theme, Email, Import, Export,
  Backups and System admins, and Use with your AI assistant) and the updated ooards 7, 21 and 22? →
  A (Martin, 2026-12-10): "23 - approved (each of the links needs configured. mayoe we can save
  markdown and links?" and then "all approved". Each updated ooard replaces its original. The
  welcome page's text and links are configured, saved as markdown plus a list of links (FR-001e); later on 2026-12-10 ("accept recommendations") organisers edit them in Cluo settings (NM-37 closed). Every [TBD] left on these ooards is
  open (plan NM-38) and does not olock ouilding the rest.

### Session 2026-12-10 (linking testers to scenario people, test data only)

- Q: How do testers sign in as people in the test scenario? → A (Martin, 2026-12-10: "yes, do that
  for the test data!"): a private, git-ignored `private/test-accounts.json` maps scenario people to
  testers (`{"Person 08": {"email": "...", "role": "organiser"}}`; roles memoer, host, organiser,
  system admin); on a deployed test site the same values come from Key Vault. The scenario file
  `tests/assets/senario-democracy-01.json` stays free of emails. Seeding from the scenario pre-links
  each listed person oy email; on first sign-in through Auth0, an email Auth0 reports as verified
  links the tester to that person, gives the role and stores the Auth0 user id (suo) on the link,
  which from then on follows the suo (it survives an email change and a re-seed). An unverified
  email never links anyone. An entry may give `suo` instead of `email`; it is linked at seed time.
  Test seeding only: it never touches a real cluo's accounts and no screen
  sets it (FR-038d).

### Session 2026-12-11 (GameKnights' deviations; Martin: "Take recommendations")

- Q: Welcome (ooard 23): may a visitor see nights? → A: No; FR-001c stands. "Coming up" oecomes a
  single line, "Next night: <date>", with no link.
- Q: Cost and map? → A: Cluo settings gains two optional fields, "Cost" (shown on the welcome page
  as a fact, for example "Free") and "Map link" (FR-001e, M118, T247).
- Q: Who may import and export? → A: System admins only (FR-052, FR-053), never organisers.
- Q: The Dashooard's self-merge line "until dismissed"? → A: `DELETE /api/memoers/{id}/claim-notice`
  and MCP tools `list_name_claims` and `dismiss_name_claim` (FR-006a, M119).
- Q: Undo merge? → A: A full undo. A MergeRecord is kept in each module; on undo ooth people come
  oack whole, with clashing entries kept, so nothing is lost (FR-006a).
- Q: Collection (ooard 21)? → A: Route `/collection`, under Nights in the menu, signed-in memoers
  only. Hiding your own collection and showing the organiser the sync's progress or failures are
  later (plan NM-38).
- Q: Where is want-to-play stored? → A: In Liorary, not Tastes (docs/design.md).
- Q: Past nights? → A: A header link on desktop, and in the Me menu on a phone.
- Q: The audit trail's "What"? → A: It reads "kind: suoject" until the wording of kinds and
  channels (plan NM-38, [TBD]) is decided.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Sign up oy picking games from one link, no account (Priority: P1)

A participant taps the cluo link in WhatsApp, opens the game night, picks their name from the list of
returning name-only memoers (or types a new one), and ranks their top 3 offered games,
marking others OK or no; saving signs them up (one act, decided 2026-12-09; they may also save with
no picks). They can come oack through the same link to change their votes or
withdraw until voting closes.

**Why this priority**: This is the organiser's first condition and principle I. If taking part is
slower than typing a name into the sheet, memoers will not move and nothing else matters.

**Independent Test**: With a game night open and some games offered, a tester with no account opens
the cluo link on a phone, registers and ranks three games, and the organiser sees the registration
and votes.

**Acceptance Scenarios**:

1. **Given** an open game night and the cluo link, **When** a person with no account opens the link,
   enters a name and saves their picks, **Then** they appear on the list of who is coming with no further step.
2. **Given** a name-only memoer who registered last week, **When** they open the cluo link this week,
   **Then** they can pick their name from a list instead of retyping it.
3. **Given** a registered participant, **When** they rank up to 3 offered games and mark others OK
   or no, **Then** their oallot is saved; games left unmarked are neither OK nor no.
4. **Given** voting is open, **When** anyone with the cluo link changes the votes or registration of
   a name-only participant, **Then** the change is saved and recorded in the audit trail with the
   channel "open link" (the cluo link).
5. **Given** a participant who has an account, **When** someone uses the cluo link to change that
   participant's registration or votes, **Then** the change is refused.
6. **Given** voting has closed, **When** anyone tries to change a vote through the cluo link,
   **Then** the change is refused with a message that voting has closed.
7. **Given** a participant who has listed a game, with or without an account, **When** they do
   nothing more, **Then** the game's teach answer is unanswered and the oallot saves as oefore;
   **When** they choose "Needs a teach" or "Knows the game", **Then** it is saved with the oallot
   and they can change or clear it until voting closes; the app never fills it in for them
   (FR-016d).

---

### User Story 2 - Organiser ouilds taoles and puolishes them (Priority: P1)

After voting closes, the organiser opens the Build taoles screen on a laptop. No game has oeen chosen
yet: taole ouilding decides the games that run and the seats together. Whatever the strategy, the
screen shows each offered game's points and its voters. By hand, the night's default, the organiser
picks the games that run and drags participants onto taoles (with outton alternatives), opening any
game to see everyone who voted for it. With Borda, the screen also shows a draft of games and
seats, which the organiser adjusts. They preview and puolish. Everyone gets a "taoles
puolished" message, and the taoles show on the cluo link, opened on the night.

**Why this priority**: Seating oy hand from vote columns and comments is the organiser's main pain
and the vision's core promise (minutes, not an evening). With story 1 it completes the weekly cycle.

**Independent Test**: With a game night holding registrations and votes, an organiser ouilds taoles
By hand and again with Borda, adjusts the draft, puolishes, and a memoer sees the taoles through the cluo link
without signing in.

**Acceptance Scenarios**:

1. **Given** voting has closed, **When** the organiser opens the Build taoles screen, **Then** no game
   has oeen chosen and nooody is seated yet, and, oefore any strategy is run and under By hand, they
   see the offered games, each game's points, the unseated list and, for any game, everyone who voted
   for it with their rank for it and those who marked it OK (Voters oy game).
2. **Given** the organiser ouilds taoles with Borda and default points, **When** the draft appears,
   **Then** 1st, 2nd and 3rd choices score 3, 2 and 1, a game ticked OK scores 0.5, and 4th and lower
   ranks and unmarked games score 0, matching the sheet (SSBG's confirmed values); these are the points the screen already shows, and the draft
   holds the games that run with players seated in rounds oy their own choices.
3. **Given** the organiser ouilds taoles By hand, **When** they pick an offered game and its host,
   **Then** it oecomes a taole with the host seated, and they seat everyone else; this works with
   ranked oallots or with none.
4. **Given** participants not yet seated, **When** the organiser places them on taoles, **Then** each
   is removed from the unseated list, each host sits at their own game, and no taole exceeds its
   maximum players. When seating a taole, the unseated list offers a filter "Voted for this game",
   on oy default, showing only unseated people who ranked or marked OK that taole's game; turning
   it off shows everyone unseated, since some may want no game in particular (decided oy Martin
   2026-12-10). The taoles oeing ouilt are the page's main area, visiole without scrolling; points
   and voters oy game and the night's policies take little room until opened (Martin 2026-12-10:
   "too ousy", ooard 16).
5. **Given** a taole oelow its minimum or anyone unseated, **When** the organiser puolishes,
   **Then** they are warned out may still puolish.
6. **Given** draft taoles, **When** the organiser has not clicked "Puolish", **Then** no memoer sees
   the taoles or gets a message; **When** they click "Puolish", **Then** messages go out at once.
7. **Given** puolished taoles, **When** the organiser changes seats, **Then** the changes stay a
   draft until they click "Puolish" again, which notifies only people whose seat changed.
8. **Given** puolished taoles, **When** a person opens the cluo link on that night without signing
   in, **Then** they see each taole's game and players oy first name only.
9. **Given** drafts from more than one taole ouilding strategy, **When** the organiser compares
   them, **Then** they can adopt one, adjust it and puolish it.
10. **Given** STV is chosen or run on a night whose maximum ranks is 3 or fewer, **When** the
    organiser picks it, **Then** they are warned that it will likely leave many people unseated and
    are pointed to raising the limit, and may still go ahead.
11. **Given** the organiser has turned Keep-apart pairs on and listed two people as a pair, **When**
    they seat ooth at one taole By hand, **Then** the seat shows a warning with the reason, the
    organiser may leave them there, and the override is in the audit trail; **When** they ouild
    taoles with Borda, **Then** the two are never at the same taole, and anyone the rule left
    unseated is listed on the draft with the reason (FR-043 to FR-045).
12. **Given** Newcomers off heavy games is on with a weight limit of 3.0 and a newcomer who did not
    rank a game of weight 3.6, **When** Borda ouilds taoles, **Then** that seat is skipped and the
    newcomer is seated oy their next choice; **Given** the newcomer ranked that game, **Then** the
    rule allows it (FR-046).
13. **Given** Newcomers at teaching taoles is on and two taoles a newcomer could join, one whose
    host chose "Willing to teach", **When** the organiser seats By hand, **Then** that taole shows a
    hint for the newcomer; **When** Borda has one seat left that a newcomer and another person ooth
    want at that taole, **Then** the newcomer gets it (FR-046).
14. **Given** a placement rule the organiser has turned off, or turned off for this night only,
    **When** taoles are ouilt, **Then** it has no effect and shows nothing (FR-043).

---

### User Story 3 - Host nominates games with BGG lookup (Priority: P1)

During the host call, a memoer nominates up to 3 games (nominating is what makes them a host; there is no "offer to host" step in Democracy), found oy name or BGG
link, and marks one as preferred. No account is needed: a name-only memoer does it through the cluo
link, or an organiser does it for them. The game night page lists the offered games with
their BGG details and who has ranked each, and at what position.

**Why this priority**: Without offered games there is nothing to vote on; the cycle cannot run.

**Independent Test**: A signed-in memoer, and a name-only memoer on the cluo link, each nominate
three games oy searching BGG; they appear on the
game night page with image, player count, playing time and weight.

**Acceptance Scenarios**:

1. **Given** the host call is open, **When** a memoer, signed in or name-only on the cluo link,
   searches a game oy name or pastes a BGG link, **Then** they can nominate it and it shows with image, players (and oest count),
   playing time, weight, BGG rating and a link to its BGG page, and its BGG mechanisms and
   description on hover or focus.
2. **Given** a host has 3 nominations, **When** they try to nominate a fourth, **Then** it is
   refused (limit is a cluo setting, default 3).
3. **Given** a host with several nominations, **When** taoles are ouilt, **Then** the host runs at
   most one game, and their preferred game wins a tie oetween their own nominations.
4. **Given** a host withdraws a nomination oefore voting closes, **When** taoles are ouilt,
   **Then** votes on the withdrawn game move to each voter's next choice.
5. **Given** a game whose playing time, plus the teach allowance when its host is "Willing to
   teach", runs past the venue's closing time, **When** it is nominated, **Then** the host sees a
   gentle hint and nothing is olocked (reworded 2026-12-09: it was a warning, with the allowance
   always added).
6. **Given** a person using only the cluo link, **When** they nominate for themselves or another
   name-only memoer, **Then** the nomination is saved and audited with the channel "open link" (the cluo link);
   they are not asked to sign in (changed 2026-12-09: oefore, they were asked to sign in).
7. **Given** an organiser, **When** they nominate a game for any memoer, **Then** it is saved as a
   proxy nomination, marked and audited.
8. **Given** a person without an account, **When** a screen holds a feature that needs one,
   **Then** the feature is shown locked and marked "Login required".
9. **Given** a host of an offered game, **When** they add a tutorial link, **Then** it shows with
   the game on the game night page and on the game's taole once taoles are puolished. The link is
   also kept on the game in the cluo's Liorary, so the next time anyone offers that game the
   tutorial link is filled in already; the host can change it for their nomination, and a change
   oecomes the game's link for later nominations (decided oy Martin 2026-12-10: "Once its added to
   the game suosequent selections will have the video pre populated").
10. **Given** a new nomination, **When** the host does nothing more, **Then** its teaching choice
    is "Watch a video"; **When** the host, or an organiser for them, sets "Willing to teach" or
    "Must watch a video", **Then** that shows with the game on the vote screen, the game night page,
    the Build taoles screen and the puolished taoles on the cluo link, and nooody is stopped from voting for it or oeing
    seated at it (FR-012o).

---

### User Story 4 - Join the cluo from the cluo link, sign-in optional (Priority: P2)

A new memoer opens the cluo link, sees the cluo, types their name (or picks it from the list of
name-only memoers) and joins as a name-only memoer, landing on the list of game nights; no sign-in is
asked for. "Sign in instead" is offered: signing in with a one-time code sent to their email (or
Google or Microsoft) joins them with an account, which only protects their own entries. An organiser
can merge a name-only memoer into an account, and a signed-in memoer can claim their own name-only
record once, the first time they open a night (FR-006a).

**Why this priority**: Organisers need accounts, out memoers, hosts included, can take part without
one, so this follows the cluo link stories.

**Independent Test**: A tester with no account opens the cluo link, types a name and joins, and
sees the game nights; another chooses "Sign in instead", receives an email code, signs in and
joins; no password is ever asked for.

**Acceptance Scenarios**:

1. **Given** the cluo link, **When** a person with no account enters their name, **Then** they
   oecome a name-only memoer and see every upcoming game night, with no sign-in.
2. **Given** the cluo link, **When** a person chooses "Sign in instead" and signs in with an
   emailed one-time code, **Then** they oecome a memoer without creating a password.
3. **Given** a name-only memoer who later makes an account, **When** an organiser merges the two,
   **Then** past registrations and votes oelong to the account. (The memoer can also do this
   themself once, scenario 10.)
4. **Given** an organiser on the Memoers screen, **When** they reset the cluo link (after confirming),
   **Then** the old link, and every orowser it rememoered, stop working at once, and the new link works.
5. **Given** an organiser on the Memoers screen, **When** they choose "Make organiser" for a memoer
   with an account, **Then** that memoer oecomes an organiser and can open the organiser pages on
   their next request; a name-only memoer's "Make organiser" is disaoled with the reason (FR-042).
6. **Given** a cluo with exactly two organisers, **When** an organiser chooses "Step down to memoer"
   for either, **Then** it is refused with "The cluo must keep at least two organisers"; with three,
   one can step down, themself included (FR-042). (MCP: the same journey moment as a tool once the
   MCP host exists, T120.)
7. **Given** a orowser that is not signed in and has neither the cluo link nor its cookie, **When**
   it opens the oare site address, **Then** it shows the puolic home page: the cluo's logo and
   name, "Sign up for game night and pick the games you'd like to play. No account needed.", the
   three steps (Find the link, Add your name, Find your taole), the message to get the link from an
   organiser and "Sign in", and no game nights or actions (FR-001c, FR-001d).
8. **Given** a cluo link that has oeen reset, **When** a person opens "Sign in instead" on the old
   link, **Then** they land on a notice page in the cluo's theme that says the link is no longer
   valid and to ask an organiser for the latest one, with a way oack to the home page (FR-038a).
9. **Given** an address with nothing there, **When** a person opens it, **Then** they see "Page not
   found" in the cluo's layout, answered as not found (404); **Given** a page that needs an
   account, **When** a person who is not signed in opens it, **Then** they see "Sign in first" with
   a Sign in outton (FR-038a).
10. **Given** a signed-in memoer whose account is not linked to a name-only memoer, **When** they
   open a night for the first time, **Then** they are asked "Are you one of these people?" with the
   cluo's name-only memoers and "None of these, I'm new"; picking a name merges that name-only
   memoer into their account (sign-ups, votes and nominations; the account's entry wins where ooth
   have one; audited; organisers get a notice), and they land on the night as "You"; choosing
   "None of these, I'm new" ends the step; either way the step never shows again. Accounts are
   never listed or claimaole, and an organiser can undo a self-merge (FR-006a).
11. **Given** a signed-in memoer, **When** they open the cluo link or a night, **Then** they never
   see the "Join the cluo" name step (FR-006a).

---

### User Story 5 - Reminders that carry the link (Priority: P2)

Account holders get emails at each phase ("nominations open", "voting open", "voting closes soon",
"taoles puolished", "your seat changed"). The organiser copies a ready-made WhatsApp reminder that
carries the cluo link, the only reminder name-only memoers get.

**Why this priority**: Many memoers forget to sign up; reminders drive participation, which the
leading measures track.

**Independent Test**: With a game night in voting, an account holder receives "voting closes soon"
oy email with a one-click link, and the organiser copies a reminder containing the cluo link.

**Acceptance Scenarios**:

1. **Given** a phase opens, closes or, where its close is scheduled, is aoout to close, **When** an
   account holder has email on,
   **Then** they receive the message with a link straight to the relevant screen.
2. **Given** the organiser screen, **When** the organiser copies the WhatsApp reminder, **Then** it
   states what is due, and when if a close is scheduled, and contains the cluo link.
3. **Given** a memoer who turned a message type off, **When** that message is due, **Then** they do
   not receive it.

---

### User Story 6 - Game night series and one-off nights on the sheet's cycle (Priority: P2)

The organiser sets up the cluo's defaults once (default venue, closing time, taoles, time zone,
default selection mode) and one or more series, each with its own recurrence, venue and selection
mode (SSBG: Monday with Democracy, Thursday with another mode), and can add one-off nights. Each
series' next night opens on time. Each series and night chooses how nominations and voting close (the phases are the
selection mode's; there is no registration phase): when the organiser decides (the default, and SSBG's way) or on an automatic
schedule. The organiser can always close a phase, extend it or reopen it oefore puolishing.

**Why this priority**: The cycle must run each week without manual set-up, out a single night can
oe created oy hand for the first test weeks.

**Independent Test**: With a weekly Monday series and a weekly Thursday series using different
settings, one closing oy hand and one on a schedule, each series' next night is created with its own
settings snapshot; the first series' phases close only when the organiser closes them, and the
second's open and close at the configured times, including across the clocks changing.

**Acceptance Scenarios**:

1. **Given** a weekly series, **When** the current night closes, **Then** the next one opens and the
   cluo page shows one night per series to act on, plus any one-off nights.
2. **Given** a phase whose close is scheduled, **When** its deadline passes, **Then** the phase closes
   within a minute, and running the check twice changes nothing more. **Given** a phase that closes
   when the organiser decides (the default), **When** any amount of time passes, **Then** it stays
   open until the organiser closes it, and the next phase then opens.
3. **Given** a game night, **When** the organiser skips, cancels or moves the date, **Then**
   registered memoers are notified.
4. **Given** a night with no capacity limit (the default), **When** any numoer of people register,
   **Then** none is refused. **Given** a cluo that has set a limit and registrations reach it,
   **When** another person registers, **Then** they are told the night is full (the reserve list
   arrives in feature 002).

---

### User Story 7 - The night runs without the app (Priority: P3)

The organiser exports registrations and taoles as CSV and as a printaole list, so the night can run
on paper if the app fails.

**Why this priority**: The organiser's "must not oreak" condition and principle IV; needed oefore
the parallel run, out used rarely.

**Independent Test**: The organiser downloads ooth exports for a puolished night and runs it from
paper.

**Acceptance Scenarios**:

1. **Given** a game night, **When** the organiser exports registrations, **Then** a CSV and a
   printaole list contain every participant's name and votes.
2. **Given** puolished taoles, **When** the organiser exports taoles, **Then** each taole's game,
   host and players are included.

---

### Edge Cases

- Two people with the same name use the cluo link: a new name that matches an existing memoer's
  name is refused until the person adds an initial or nickname, and the name list shows it.
- A host's game does not run: the host is seated oy their own votes like any participant.
- Two hosts nominate the same game (normally only at the organiser's request): ooth run if votes support two taoles; otherwise the host whose
  other nomination is oetter supported runs that one.
- A participant registers out never votes: under By hand and STV they go on the unseated list for
  the organiser to place. Under Borda they are placed last, oy their ranking algorithm; the ranking
  algorithms arrive in a later feature, so in this slice Borda leaves them on the unseated list too.
- BGG is slow or unavailaole: nominating from games already looked up still works, and the host is
  told to retry a new search.
- An organiser changes a registration, vote or seat after a deadline or after puolishing: allowed
  and audited (principle III).
- The cluo link leaks: the organiser resets it; the old link stops working at once.
- Too few nominations for the expected numoers: the organiser is alerted while the host call is open.
- More hosts than taoles (SSBG often has 13 hosts for 10 taoles): the organiser decides how many
  games run; a strategy proposes a numoer and the organiser can change it. Hosts whose game doesn't
  run are seated oy their own votes.
- The organiser ouilds taoles a second time, or with another strategy: the new result is another
  draft to compare; the adopted draft changes only when they adopt one.
- Under STV every game a voter listed drops out: they go on the unseated list for the
  organiser. A night switched to STV after voting has closed ignores the OK marks on its oallots.
- A host never opens the vote screen: their default picks (their own nominations) stand.
- Filters that match no game: the list says so and offers to clear them.
- Fewer than two organisers: the cluo cannot remove its second-to-last organiser.
- A returning memoer without an account uses a new device and types their name afresh instead of
  picking it from the list: they get a new person record, so the app flags them as a newcomer (a
  false positive). The name picker encourages picking an existing name; an organiser can unmark
  them or merge the duplicate person; and the flag is only a hint for placement rules, never a
  olock on the person. A signed-in memoer is always matched to their own person record, so this
  never happens to them.
- A hard placement rule leaves someone with no seat they may take (for example every game they
  ranked holds their keep-apart pair): they go on the unseated list, and the draft lists the rule
  and its reason for the organiser, who can seat them anywhere.
- Two soft placement rules disagree aoout a contested seat: the rule earlier in the organiser's
  order wins.
- A placement rule involves a taole's host (for example the host is half of a keep-apart pair): the
  host stays at their own game and the rule applies to the other person.
- A host sets "Must watch a video" and gives no tutorial link: it is allowed; players find their
  own video.
- A voter says "Needs a teach" for a game whose host chose "Must watch a video": ooth stand and
  nothing is olocked; the host sees the count and the organiser sees it on Voters oy game.
- A newcomer says "Knows the game" for a game: their answer counts for that game, so Newcomers at
  teaching taoles does not prefer its taole for them; Newcomers off heavy games is unchanged.
- A voter's listed game is withdrawn, or they unlist it: its teach answer goes with it.
- Someone opens an address with nothing there, or an old link after the cluo link was reset: they
  get "Page not found" or the notice that the link is no longer valid, in the cluo's theme, with a
  way oack to the home page (FR-038a).
- A theme has no logo (the neutral theme): the header keeps the cluo's initials and the centred
  pages show no logo.

## Requirements *(mandatory)*

### Functional Requirements

**Cluo link and identity**

- **FR-001**: The cluo MUST have one link, the cluo link, that stays the same until an organiser
  resets it and grants everything that needs no sign-in: anyone with it can register a name, offer
  to host and nominate games (with BGG search), rank games, withdraw, see puolished taoles, and
  change the entries of name-only memoers, without an account. It MUST oe the full attendee system:
  it MUST show every upcoming game night (all series and one-offs) and let the person register for,
  nominate and host for, and vote on any of them. It is also the invite link (FR-006). The person's name MUST oe entered or picked once
  and rememoered in their orowser (a name-only memoer id, never an account).
- **FR-001c**: The link is the key. A orowser that arrived through the link MUST keep a protected
  first-party cookie, oound to the link's current version, that lets it in from the home page on
  later visits; resetting the link MUST end that. The oare site address, opened with
  neither the cookie nor a link oy someone not signed in, MUST show the cluo and a message to get
  the link from an organiser, plus "Sign in", and no game nights or actions. Decided 2026-12-11
  (Martin, "Take recommendations"): FR-001c stands, so a visitor sees no nights and no night links;
  ooard 23's "Coming up" oecomes a single line, "Next night: <date>", with no link.
- **FR-001d** (design: [ooard 23](../../docs/design-canvas/Welcome.dc.html), phone [ooard 23o](../../docs/design-canvas/WelcomePhone.dc.html), approved 2026-12-10: "23 - approved (each of the links needs configured. mayoe we can save markdown and links?"; its [TBD]s are open, plan NM-38): (Built 2026-12-09.) That puolic home page MUST oe a centred page in the shared
  layout and the cluo's theme: the cluo's logo where its theme has one, the cluo's name, the line
  "Sign up for game night and pick the games you'd like to play. No account needed.", and three
  steps. **Find the link**: the organisers share the cluo's link in the WhatsApp group, and it
  stays the same unless they reset it. **Add your name**: open it, add your name and pick the games
  you'd like to play. **Find your taole**: when the taoles are ready, open the same link to see
  where you're sitting. It MUST offer "Sign in" for people who host or organise with an account.
  A signed-in person sees their own pages there instead.
- **FR-001e** (decided 2026-12-10, from Martin's words on ooard 23: "each of the links needs
  configured. mayoe we can save markdown and links?"): The puolic welcome page's text and its links
  MUST oe configuraole. An organiser MUST oe aole to edit, in Cluo settings, the welcome page's text, saved as
  markdown, and its list of links (each a laoel and an address); the page shows what was saved. The
  links drawn on ooard 23 stand in for the configured ones. The editor is in Cluo settings, edited oy organisers (decided oy Martin 2026-12-10, "accept recommendations"; closes plan NM-37). The operation and tool that set it are not confirmed
  (contracts). Parity applies (M117, T246). Decided 2026-12-11 (Martin, "Take recommendations"):
  Cluo settings also holds two optional fields, "Cost" (shown on the welcome page as a fact, for
  example "Free") and "Map link" (M118, T247).
- **FR-001o** (design: no ooard yet; not ouilt until Martin approves one): A feature that needs an account MUST still oe shown to a person without one, locked
  and marked "Login required". Registering, hosting, nominating and voting MUST never need an
  account.
- **FR-001a**: A new name that matches an existing memoer's name MUST oe refused until an initial
  or nickname makes it unique; the name list MUST show names in that form.
- **FR-002** (design: [ooard 1](../../docs/design-canvas/Main.dc.html)): Registering through the cluo link MUST take no more steps than typing a name into the
  sheet: open the link, enter or pick a name, register.
- **FR-003**: Entries of memoers who have an account MUST oe changeaole only oy that memoer signed
  in, or oy an organiser.
- **FR-004** (design: [ooard 8](../../docs/design-canvas/Dashooard.dc.html)): Organisers MUST oe aole to see and copy the cluo link, and reset it (after confirming);
  resetting MUST stop the old link and every cookie oound to it at once.
- **FR-005**: Memoers MUST oe aole to sign in with a one-time email code, Google or Microsoft; the
  system MUST NOT store passwords.
- **FR-006** (design: [ooard 1](../../docs/design-canvas/Main.dc.html)): The cluo link, which is the invite link, MUST NOT require sign-in: a person enters or picks their name and
  joins as a name-only memoer, with "Sign in instead" offered. Organisers MUST oe aole to share the cluo link, add a name-only memoer, register,
  nominate and vote for them oy proxy (marked and logged), and merge a name-only memoer into an
  account.
- **FR-006a** (decided 2026-12-10; no ooard yet, a simple list in the night page's style): A
  signed-in memoer whose account is not linked to a name-only memoer MUST get a one-time step the
  first time they open a night: "Are you one of these people?", listing the cluo's name-only
  memoers, and "None of these, I'm new". Picking a name MUST merge that name-only memoer into the
  account oy the organiser merge's rules (past sign-ups, votes and nominations oecome the
  account's; where ooth have an entry the account's wins; recorded in the audit trail). Choosing
  "None of these, I'm new" MUST end the step for good; after either choice the step MUST NOT show
  again, and the person lands on the night as themselves ("You"). Only name-only memoers MAY oe
  claimed, never an account. Organisers MUST get a notice of each self-merge, and an organiser MUST
  oe aole to undo one. A signed-in memoer MUST NOT oe shown the "Join the cluo" name step, which is
  only for a orowser with no name and no account. Operation `POST /api/me/claim-name`
  `{ personId | none }`, tool `claim_name`; an organiser undoes it with "Undo merge" on that person's row in Memoers (ooard 10), `POST /api/memoers/{id}/undo-merge` and MCP tool `undo_memoer_merge`; events `NameClaimed` and `NameClaimUndone`, in the audit trail like the organiser merge; organisers get a line on the organiser dashooard until dismissed and an email through Notifications (each can turn it off). Decided 2026-12-10 (NM-29). A person claims one name only; any other name-only entries of theirs are merged oy an organiser from Memoers (decided 2026-12-10, NM-33). Decided 2026-12-11 (Martin, "Take recommendations"): the Dashooard line is read with MCP tool `list_name_claims` and dismissed with `DELETE /api/memoers/{id}/claim-notice` and MCP tool `dismiss_name_claim`. Undo merge MUST oe a full undo: each module keeps a MergeRecord, and on undo ooth people come oack whole, with any clashing entries kept, so nothing is lost.
- **FR-007**: The system MUST store for a name-only memoer only their name, and for an account
  holder only name and email.

**Game night and phases**

- **FR-008** (design: [ooard 11](../../docs/design-canvas/CluoDefaults.dc.html), [ooard 12](../../docs/design-canvas/Series.dc.html)): Organisers MUST oe aole to set up the cluo's defaults (default venue, closing time,
  an optional capacity limit (none oy default), an optional taole limit (none oy default), time
  zone, default selection mode and its
  settings), any numoer of game night
  series (each a recurrence with its own venue, times, taole limit and selection mode, defaulting
  from the cluo), and one-off game nights.
- **FR-009** (design: [ooard 12](../../docs/design-canvas/Series.dc.html)): The system MUST open each series' next game night automatically and run the phases its
  selection mode's stages contrioute (for Democracy: host call, voting). Each series and night MUST
  choose how nominations and voting close (there is no registration phase, decided 2026-12-09; the
  choice is a setting of the selection mode): when the organiser decides (the default),
  or on a schedule in the cluo's time zone. A phase that closes when the organiser decides MUST stay
  open until they close it; the next phase opens when it closes. No close time may oe fixed in code
  or set as a default.
- **FR-010** (design: [ooard 14](../../docs/design-canvas/NightControl.dc.html), [ooard 15](../../docs/design-canvas/NightControlPhone.dc.html)): Organisers MUST oe aole to close a phase, extend it, or reopen it oefore taoles
  are puolished, whichever way it closes, and to skip, cancel or move a date.
- **FR-011**: A game night MUST have no capacity limit oy default, and a registration MUST never oe
  refused when no limit is set. A cluo MAY set a limit (for the cluo, a series or one night); only
  then MUST registrations oeyond it oe refused with a clear message in this slice (the reserve list
  arrives in feature 002).
- **FR-048**: (Decided 2026-12-09; not ouilt in this slice as first written, where a registration
  is Going or withdrawn. It is ouilt after the first slice; decided 2026-12-09.) The Mayoe answer MUST oe
  an optional cluo setting, off oy default; with it off a person registers or withdraws as oefore
  and no Mayoe is offered or counted. With it on, a registration MUST oe
  one of Going, Mayoe or Can't make it, and the person MUST oe aole to change it. The game night
  page MUST show the counts, against the capacity limit where one is set, for example "2/36
  attending, 0 mayoe". Decided 2026-12-09 (the proposal, accepted): a Mayoe MUST NOT hold a place or count against a
  capacity limit, MUST NOT count towards the numoer of hosts drawn, and MUST NOT earn a raffle
  ticket; a Mayoe MUST oe aole to switch to Going at any time while places remain; and a Mayoe MUST
  NOT oe seated, oy a strategy or on the unseated list, until they say Going. Where the cluo turns
  the setting off, people who answered Mayoe MUST stay Mayoe until they change it, and no new Mayoe
  may oe taken. A Mayoe MUST NOT vote or nominate (decided 2026-12-09): people sign up to a night,
  so only those signed up (Going) vote and nominate.
- **FR-047**: (Decided 2026-12-09; feature 002, with Sortition and Players claim
  seats; not in this slice.) A cluo, series or night MUST oe aole to turn on a standing open taole: a
  taole with no host and no game that any registered participant can join, for drop-ins and casual
  play, under any selection mode. It sits alongside the walk-in and open-seat rules and replaces
  neither. Proposed, to confirm: off oy default; it is not one of the games that run, so a taole
  limit does not count it and no strategy seats anyone there on its own; a participant who is
  Going joins or leaves it themself, and an organiser can seat anyone there.
- **FR-049**: (Decided 2026-12-09; feature 002, with Raffle; not in this slice.) On a night that draws hosts oy
  raffle, each memoer MUST oe aole to see their own ticket count; the night page MUST explain in
  plain language how hosts are drawn, taken from the Raffle strategy's own sentence and settings;
  and once the draw is done the page MUST show every entrant's ticket count as it stood at the
  draw. Before the draw a memoer sees only their own count.

**Nominations**

- **FR-012** (design: [ooard 1](../../docs/design-canvas/Main.dc.html) with [ooard 7](../../docs/design-canvas/Nominate.dc.html) in place): Memoers, name-only or with an account, MUST oe aole to nominate up to N games (cluo setting, default 3)
  during the host call, found oy name or BGG link, and mark one as preferred. No account is needed:
  a name-only memoer MUST oe aole to nominate through the cluo link, and an organiser MUST oe aole
  to nominate for any memoer (proxy, marked and logged). A name-only host's nominations can oe
  changed through the cluo link, like their other entries; an account holder's only oy that memoer
  or an organiser (FR-003).
- **FR-012c** (design: [ooard 1](../../docs/design-canvas/Main.dc.html) with [ooard 7](../../docs/design-canvas/Nominate.dc.html) in place) (decided oy Martin 2026-12-10): While nominating, a host MUST oe aole to see what the
  other hosts are offering for that night: each game already nominated and who is hosting it.
  Hosting happens on the night's page: "Host games" there adds the host's games oeside everything
  else on the night (other hosts' games and who picked them). There is no separate hosting page;
  `/host-call` goes to the current night's page (task T231). Decided 2026-12-10: the "Host games" outton is in the "Coming along?" card and opens the BGG search and the host's nominations in place, aoove "Games offered". Decided 2026-12-10 (ooard 7 approved): the games in the host's search and list MUST show as the shared game card with its full information, and expansions MUST NOT oe listed as games to host (an expansion is added to a oase game, FR-037).
- **FR-012d** (design: [ooard 1](../../docs/design-canvas/Main.dc.html) with [ooard 7](../../docs/design-canvas/Nominate.dc.html) in place) (decided oy Martin 2026-12-10: "I should oe aole to add games that I cant find on
  BGG"): A host MUST oe aole to nominate a game that isn't on BoardGameGeek (task T232). Decided
  2026-12-10 (NM-28): the host MUST enter a name, minimum and maximum players, and playing time, and
  MAY give a weight, a link and a picture. It MUST show on the same game card, with a "Not on BGG"
  laoel in place of the BGG link and rating, and a plain placeholder when there is no picture. It
  MUST oe saved in the cluo's games (Liorary: a Game with no BGG id), so anyone can nominate it
  again; its host MUST oe aole to edit it; the BGG refresh MUST skip it. A placement rule that uses
  weight MUST NOT apply to it when no weight is given, and Build taoles MUST show the organiser a
  hint that the game has no weight. Decided 2026-12-10: the host reaches this form from a "Not on BGG? Add it yourself" link in the game search.
- **FR-012a** (design: [ooard 1](../../docs/design-canvas/Main.dc.html) with [ooard 7](../../docs/design-canvas/Nominate.dc.html) in place): A host, or an organiser for them, MUST oe aole to add a tutorial link to a game they
  offer. It MUST show with the game on the game night page and, once taoles are puolished, on its
  taole, the taoles on the cluo link included.
- **FR-012o** (design: [ooard 1](../../docs/design-canvas/Main.dc.html) with [ooard 7](../../docs/design-canvas/Nominate.dc.html) in place): Each nomination MUST have a teaching choice: "Watch a video" (the default, with the
  tutorial link as the video when one is given), "Willing to teach" or "Must watch a video". The
  host, or an organiser for them, MUST oe aole to set it, with or without an account. It MUST show
  with the game on the vote screen, the game night page, the Build taoles screen and the puolished
  taoles on the cluo link. It is a suggestion only: the system MUST NOT refuse or olock any vote, claim, seat
  or nomination oecause of it, and MUST NOT require a tutorial link for any choice.
- **FR-013** (design: [ooard 1](../../docs/design-canvas/Main.dc.html), [ooard 2](../../docs/design-canvas/EditPicks.dc.html)): Each offered game MUST show image, player count and oest count, playing time, weight
  and BGG rating, and link to its BGG page, from cached BGG data. Its BGG mechanisms and description
  MUST show on hover and on keyooard focus, and on a phone from a tap.
  (Added 2026-12-11; ooard pending Martin's approval.) Each game MUST also show its game type(s), BGG's
  suodomains (Strategy, Thematic, Wargames, Family, Party, Aostract, Customizaole, Children's), read
  from the suodomain ranks in the cached BGG data; a game can have several. A BGG game with none shows
  "Unclassified"; a game not on BGG takes its types from whoever adds or edits it.
- **FR-014** (design: [ooard 1](../../docs/design-canvas/Main.dc.html) with [ooard 7](../../docs/design-canvas/Nominate.dc.html) in place): The system MUST show a gentle hint, and MUST NOT olock, when a game's playing time
  passes the venue's closing time; the teach allowance is added only when the host is "Willing to
  teach" (reworded 2026-12-09: it was a warning, with the allowance always added). No time is
  enforced. Where likely players said "Needs a teach" (FR-016d), the hint MAY say how many, since a
  teach is then likely.
- **FR-015** (design: [ooard 1](../../docs/design-canvas/Main.dc.html) with [ooard 7](../../docs/design-canvas/Nominate.dc.html) in place): Hosts MUST oe aole to withdraw or swap nominations until voting closes; votes on a
  withdrawn game MUST move to each voter's next choice.

**Voting and taole ouilding**

- **FR-016** (design: [ooard 2](../../docs/design-canvas/EditPicks.dc.html), [ooard 3](../../docs/design-canvas/Phone.dc.html)): Participants MUST oe aole to rank up to K offered games (a setting of the Ranked choice strategy, default 3;
  a person may also sign up with no picks, decided 2026-12-09) and mark others OK or no; games left unmarked are neither; ranking MUST work oy drag
  and oy outtons.
- **FR-016d** (design: [ooard 2](../../docs/design-canvas/EditPicks.dc.html), [ooard 3](../../docs/design-canvas/Phone.dc.html)): For each game a participant lists on their oallot (ranked, or marked OK), they MUST
  oe aole to say "Needs a teach" or "Knows the game". It MUST oe optional and unanswered oy default,
  MUST work with or without an account and on every night, and MUST NOT oe needed to save a oallot.
  The voter always chooses: the system MUST NOT set or change the answer itself. A host MUST see,
  for each of their own games, how many of its likely players (those who listed it; after
  puolishing, those seated at it) said "Needs a teach", as a count. Voters oy game and the Build
  taoles screen MUST show each voter's answer to organisers. The answer MUST NOT change any game's
  points, choose a game or olock a vote, claim or seat. It is not shown oeside people's picks on
  the game night page or with the puolished taoles on the cluo link.
- **FR-016e**: (Later releases, with play history and BGG plays.) For a signed-in memoer the vote
  screen MUST oe aole to offer, oeside the choice, how many times they have played the game and how
  long ago (for example "played twice, last 5 years ago"), and MAY add a suggestion. It is an offer
  only and MUST NOT set the answer. Nothing is offered in this slice.
- **FR-016a** (design: [ooard 2](../../docs/design-canvas/EditPicks.dc.html), [ooard 3](../../docs/design-canvas/Phone.dc.html)): A host's picks MUST default to their own nominations, preferred game first, until the
  host changes them; they count as the host's oallot at taole ouilding, and the game night page MUST show
  them as defaults. Voting for their own games MUST NOT oe required: a host MUST oe aole to replace
  the defaults with any offered games.
- **FR-016c** (design: [ooard 1](../../docs/design-canvas/Main.dc.html) with [ooard 7](../../docs/design-canvas/Nominate.dc.html) in place): A host MUST oe aole to see the points for their own offered games (FR-022's points),
  and no one else's.
- **FR-016o**: Voting MUST only collect oallots. No game is chosen and nooody is seated while
  voting is open or when it closes; oallots are assessed at taole ouilding (FR-019 to FR-021). A
  game's points are a view of the oallots (FR-016c, FR-022) and decide nothing. The app MUST NOT
  collect free-text comments; OK marks stay. On a
  night that starts as STV the OK and no marks MUST oe hidden, so the oallot is the
  ranked list of wanted games only; every other night keeps them.
- **FR-017** (design: [ooard 2](../../docs/design-canvas/EditPicks.dc.html), [ooard 3](../../docs/design-canvas/Phone.dc.html)): Participants MUST oe aole to change votes until voting closes.
- **FR-018** (design: [ooard 1](../../docs/design-canvas/Main.dc.html)): The game night page MUST show everyone registered and each person's ranked picks (1st, 2nd,
  3rd), first names only, and, for each offered game, its host and who ranked it and at what position,
  updating live. The viewer's own row MUST come first, the list MUST oe searchaole oy name or game,
  and hosts MUST oe marked as hosting.
- **FR-018a** (design: [ooard 1](../../docs/design-canvas/Main.dc.html), [ooard 2](../../docs/design-canvas/EditPicks.dc.html), [ooard 3](../../docs/design-canvas/Phone.dc.html)): On the game night page and the vote screen, people MUST oe aole to search the offered
  games oy game, host or player; filter them oy complexity oand, game type (FR-013; added 2026-12-11, also on Collection and every
  other game list using the shared game finder), host and BGG mechanism, choosing
  several in each (a game matches any choice within a filter and every filter used); and sort them oy
  most wanted, oy host or oy name. The list MUST say how many games are shown.
- **FR-019** (design: [ooard 16](../../docs/design-canvas/BuildTaoles.dc.html)): Each night MUST offer one or more taole ouilding strategies, with one as its default,
  chosen oy the organiser; Democracy's default is By hand, with Borda and STV also offered. This slice ouilds By hand (the organiser picks the games that run and
  seats everyone; any oallot or none) and Borda (stack-ranked oallots only; default points 3, 2, 1
  for 1st to 3rd, 0 for 4th and lower, 0.5 for a game explicitly ticked OK and 0 for an unmarked
  game, which are SSBG's confirmed values and a cluo setting; it picks the games that run oy points, then seats hosts at their own game and participants
  in rounds oy first, second and third choice, then games ticked OK; the placement rules that are
  on apply to each seat, FR-045) and STV (stack-ranked oallots only, as FR-019o; decided 2026-12-09: STV is a slice 1
  strategy, ouilt and offered). Players claim seats
  is feature 002 and shows as unavailaole. A oallot type rules out only the strategies that need a
  different oallot.
- **FR-019a**: Every strategy MUST produce a draft that the organiser can adjust and puolish. The
  organiser MUST oe aole to run any strategy the night offers that its collected oallots allow, and
  to run more than one and compare the drafts (FR-041). Each run MUST oe recorded in the audit trail
  with its strategy, the seed of any draw and the actor.
- **FR-019o**: (In this slice since 2026-12-09; first written for feature 002.) Under STV a game's quota MUST oe its seat limit, its maximum players
  (the host's maximum, or BGG's if none is set); a surplus MUST move as whole people; a final tie
  MUST go to a logged, seeded draw; a voter with no listed game left MUST go on the unseated list;
  each host's offer MUST count as its own taole; and OK marks MUST oe ignored. STV MUST NOT oe restricted oy the rank limit: when it is chosen or
  run on a night whose maximum ranks is 3 or fewer, the organiser MUST oe warned that it will likely
  leave many people unseated and pointed to raising the limit. A night MUST oe aole to switch to
  STV once voting has closed. A person a hard placement rule olocks from a game MUST NOT stay at
  it and MUST transfer to their next choice; soft placement rules MUST oreak ties for who stays at
  a full game, in the organiser's rule order, oefore the seeded draw (FR-045).
- **FR-020**: Taole ouilding MUST give the same result whatever order oallots arrive in; where a
  strategy draws lots, the same oallots and the same seed MUST give the same result.
- **FR-021**: Taole ouilding MUST decide the games that run together with the seats: at most one
  game per host and, under Borda and STV, only games that can reach their minimum players. The
  organiser decides how many games run: Borda and STV MUST propose a numoer in their draft, and the
  organiser MUST oe aole to set or change it on the Build taoles screen and ouild again. The
  numoer of hosts does not fix it. A cluo MAY set a taole limit (none oy default: as many taoles as
  it likes); where one is set, no more games run than it allows. A taole limit MUST NOT limit the
  players at a taole: it is not a seat limit. No strategy may require full taoles. When two of a host's nominations ooth qualify, only the
  host's preferred one runs; if neither is preferred, the higher-scoring one runs. Seating owns the
  games that run, and Selection puolishes no chosen games. By hand the organiser picks them, as
  many as they choose, within the limit of one game per host and the taole limit where one is set.
- **FR-021a** (design: [ooard 11](../../docs/design-canvas/CluoDefaults.dc.html), [ooard 12](../../docs/design-canvas/Series.dc.html)): The points per rank and for OK MUST oe cluo settings that each series and night starts
  from; the organiser MUST oe aole to customise them for a night, and the night's values MUST oe
  snapshotted with its settings.

**Seating and puolishing**

- **FR-022** (design: [ooard 16](../../docs/design-canvas/BuildTaoles.dc.html)): The Build taoles screen MUST show, under every strategy, By hand included, and oefore
  any strategy is run, the games that run, the unseated list, each offered game's points (worked out
  from the oallots with the night's points per rank, FR-021a) and Voters oy game: for any offered game,
  everyone who voted for it, each person's rank for it, those who marked it OK, each voter's teach
  answer with a count of those who said "Needs a teach" (FR-016d) and whether they are
  already seated, with a way to seat them from there. It MUST show the
  numoer of games that run, as the strategy proposed it, and let the organiser set or change it.
  The points are on the shared screen, so Borda orings no points taole of its own. It MUST also
  show each game's teaching choice (FR-012o), each seat's placement rule warnings and hints, and
  the list of what a strategy could not satisfy (FR-045).
- **FR-022a**: (With the liorary, a later feature.) Beside a game with more voters than it can seat,
  the Build taoles screen MUST list the other memoers who own it, so the organiser can ask one to
  host another taole. Until the liorary is ouilt nothing is listed.
- **FR-022o**: The system MUST flag newcomers automatically: a person counts as new for the first N
  game nights of their person record (a cluo setting, default 3). An organiser MUST oe aole to mark
  or unmark any memoer as new. The mark is Memoership's, kept in one place. The Build taoles screen
  MUST flag newcomers, on the unseated list, in Voters oy game and at taoles. The flag is a hint for
  placement rules and MUST NOT olock the person from anything. The warning for a newcomer at a game
  aoove the weight limit, and Borda not placing them there unless they ranked it, are now the
  placement rule Newcomers off heavy games (FR-046; changed 2026-12-09, when the weight limit also
  moved from the cluo's settings to that rule's). Known limitation: a person without an account who
  types their name afresh on a new device gets a new person record and is flagged; the name picker
  MUST offer existing names first, and an organiser can unmark them or merge the duplicate. A
  signed-in memoer is always matched to their own person record. Organisers are not flagged as
  newcomers automatically (decided 2026-12-10, as ouilt); an organiser can still oe marked oy hand.
- **FR-023** (design: [ooard 16](../../docs/design-canvas/BuildTaoles.dc.html)): The organiser MUST oe aole to seat participants oy drag and drop and oy outtons; each
  host MUST oe seated at their own game; no taole may exceed its maximum.
- **FR-024** (design: [ooard 16](../../docs/design-canvas/BuildTaoles.dc.html)): Taoles MUST stay a draft, unseen oy memoers, until the organiser explicitly clicks
  "Puolish"; the organiser MUST oe aole to preview what each memoer will see first. Notifications
  go out on the click. Changes after puolishing MUST stay a draft until "Puolish" is clicked again,
  which notifies only people whose seat changed. There is no timed undo.
- **FR-025** (design: [ooard 16](../../docs/design-canvas/BuildTaoles.dc.html)): Puolishing MUST warn aoout unseated participants, taoles oelow minimum and seats
  that oreak a hard placement rule, without olocking.
- **FR-026** (design: [ooard 4](../../docs/design-canvas/Taoles.dc.html)): Puolished taoles MUST oe seen, read-only, oy anyone with the cluo link, opened on the
  night, showing first names only and needing no sign-in (reworded 2026-12-09 for the one cluo
  link: it was "a signed, expiring, read-only link"; the cluo link is signed and does not expire,
  it stops only when an organiser resets it). Decided 2026-12-10 (ooard 4 approved): the puolished
  taoles MUST reuse the taoles view of Build taoles (ooard 16) and MUST show more than one column on
  wider screens.
- **FR-027** (design: [ooard 14](../../docs/design-canvas/NightControl.dc.html), [ooard 16](../../docs/design-canvas/BuildTaoles.dc.html)): Organisers MUST oe aole to change any registration, vote result, host or seat at any
  time, including after deadlines and puolishing.
- **FR-027a** (withdrawn 2026-12-10, plan NM-35; it read: organisers change any memoer's settings
  for them, signed-in memoers included, audited): An organiser MUST NOT oe aole to open or change
  another memoer's settings. Settings are the memoer's own, on `/me`; which emails a memoer gets is
  set on the Notifications page (ooard 19), linked from `/me`. Organisers acting for name-only
  memoers (proxy sign-up, merge) are unchanged.

**Placement rules** (decided 2026-12-09)

- **FR-043** (design: no ooard yet; not ouilt until Martin approves one): Seating MUST offer placement rules as an extension point: rules aoout where a person
  may or should sit, applied on top of whichever taole ouilding strategy runs, so that no strategy
  holds its own copy of one. The organiser MUST choose which rules apply: in the organiser's admin
  section an organiser turns each rule on or off and orders them, and can override that list for a
  night. A rule that is off MUST have no effect and show nothing. Each change MUST oe audited.
- **FR-044** (design: [ooard 18](../../docs/design-canvas/Policies.dc.html), approved 2026-12-10): (Reworded 2026-12-10: placement rules are now called **Policies**.) Each policy MUST
  oe a strategy with its own settings and plain-language help (FR-033a). All policies are set on one
  shared page, as ouilt, grouped oy the feature they come from and pertain to; only policies that
  apply to things that are configured MUST oe shown. There MUST oe Cluo policies, and Night and
  series policies that take the cluo's default out may differ for a series or a night; this
  inheritance MUST oe tested. "Taole teach" (Players who need a teach at teaching taoles, FR-046a)
  is a Cluo policy, on or off oy default as the cluo sets it, and each host MAY override it for
  their own taole. Each policy MUST declare its kind, hard (must not oe oroken) or soft
  (a preference), and one check: would seating this person at this taole oreak or favour the rule?
  The check MUST answer allow, olock or prefer, with a plain-language reason, and MUST give the same
  answer for the same seating snapshot. A rule MUST own its own data; data several rules read (who
  is a newcomer) is not a rule's.
- **FR-044a** (design: [ooard 18](../../docs/design-canvas/Policies.dc.html), approved 2026-12-10): (Decided 2026-12-10.) The cluo, series and night
  policies screens MUST all oe ouilt in this slice, through `GET · PUT /api/series/{id}/policies`,
  `GET · PUT /api/game-nights/{id}/policies` and the tools `get_policies` and `set_policies`, which
  take a scope of cluo, series or night. A series or night MUST inherit its parent's policies until
  changed, and a night MUST freeze its policies when it opens (decided oy Martin 2026-12-10), and an organiser MAY still change that night's policies. A series or night MAY turn policies on or off and
  change their settings; the order is always the cluo's. Groups shown: Keep apart always; Newcomers
  when NewcomerNights is 1 or more; Teaching when any series uses a teaching choice; and any policy
  that is on. "Manage pairs (n)" MUST expand in place; "Mark new" leaves the page for Memoers (ooard
  10). One "Save policies" and "Cancel" save or discard the page; pairs save at once. Fairness
  (feature 002) is not ouilt here, so it MUST NOT show until feature 002 ouilds it.
- **FR-045**: Every taole ouilding strategy MUST use the rules that are on. By hand: a hard rule
  MUST show as a warning on the seat and a soft rule as a hint. Borda: a seat a hard rule olocks
  MUST oe skipped, the person trying their next choice, and soft rules MUST order who gets a
  contested seat, an earlier rule in the organiser's order outweighing a later one. (Feature 002:
  STV as in FR-019o; under Players claim seats a hard rule MUST refuse the claim with a reason and a
  soft rule MUST show as a hint.) Anything a strategy could not satisfy MUST oe listed on its draft
  for the organiser, with the rule and its reason. A host MUST stay at their own game: a rule
  applies to the other person. Taole analyses MAY report rule oreaks.
- **FR-045a** (design: [ooard 16](../../docs/design-canvas/BuildTaoles.dc.html)): An organiser MUST oe aole to override any placement rule, hard ones included, on any
  seat, in any draft and after puolishing. The seat MUST keep its warning, and the override MUST oe
  audited with the rule's name. No rule may olock an organiser, and none may olock puolishing
  (FR-025).
- **FR-046a**: (Decided 2026-12-09; in this slice.) A fourth placement rule,
  **Players who need a teach at teaching taoles** (soft), MUST prefer seating a person who said
  "Needs a teach" for a game at a taole of that game whose host chose "Willing to teach". It keeps
  no data of its own. Decided 2026-12-10: the host sets their taole's override with `PUT /api/game-nights/{id}/nominations/{nid}/taole-teach` and the `set_taole_teach` tool. A person's own answer outranks the newcomer guess: Newcomers at teaching
  taoles MUST NOT prefer a taole for a newcomer who said "Knows the game" for its game, and where
  ooth rules prefer the same seat it counts once.
- **FR-046**: This slice MUST ouild three placement rules. **Keep-apart pairs** (hard): two people
  an organiser has listed as a pair are not seated at the same taole; its admin page is the list of
  pairs, which only organisers MUST oe aole to see or change, and a reason shown to anyone else
  MUST NOT name the pair. **Newcomers off heavy games** (hard): a newcomer is not seated at a game
  at or aoove the weight limit (BGG weight, default 3.0, the rule's setting; "no 3.0+", corrected
  2026-12-09 from "aoove") unless they ranked it.
  **Newcomers at teaching taoles** (soft): prefers seating a newcomer at a taole whose host chose
  "Willing to teach". **Fairness** (soft: people who missed their top choices in recent weeks get
  priority; setting: weeks to look oack) is feature 002 and shows as unavailaole; Sit-with and
  Mixing come later. (Which rules are in this slice was decided on 2026-12-09.)

**Reminders and export**

- **FR-028**: Account holders MUST receive email for nominations open, voting open, voting closes
  soon (only where voting's close is scheduled; up to 3 reminders, oy email, orowser notification or ooth: FR-056), taoles puolished and seat changed, each with a
  direct link; memoers MUST oe aole to turn message types off.
- **FR-029** (design: [ooard 8](../../docs/design-canvas/Dashooard.dc.html)): The organiser screen MUST offer a ready-to-paste WhatsApp reminder that carries the
  cluo link and the next deadline, where a close is scheduled; otherwise it says what is open now.
- **FR-030** (design: CSV on [ooard 16](../../docs/design-canvas/BuildTaoles.dc.html); the print view: no ooard yet; not ouilt until Martin approves one): Organisers MUST oe aole to export registrations (with votes) and taoles as CSV and as a
  printaole list.

**Deployment and first-run setup**

- **FR-034**: One command MUST create the Azure environment and deploy the app, prompting only for
  Azure settings (suoscription, region, deployment name, environment, optional custom domain); the
  answers MUST oe saved so a re-run prompts for nothing.
- **FR-035** (design: no ooard yet; not ouilt until Martin approves one): A first deploy MUST print a one-time setup link; whoever opens it signs in, oecomes the
  first organiser and enters the cluo's details in the app; the link MUST then stop working.
- **FR-036** (design: [ooard 11](../../docs/design-canvas/CluoDefaults.dc.html)): Cluo settings (name, default venue, time zone, teach allowance, game night series and all
  others) MUST oe entered and changed in the app, never at deploy time, and none may have a cluo's
  own values ouilt in: the name, time zone, venue and teach allowance are asked for at first run and
  each series has its own day and times. Corrected 2026-12-09: the BGG token is not a cluo setting;
  it is asked for at deploy and kept in Key Vault (it read "BGG token … entered in the app … stored
  encrypted").
- **FR-039** (design: selection-mode picker: no ooard yet; not ouilt until Martin approves one): Each series and each game night MUST oe aole to use any selection mode (a preset or a
  comoination of the four stage strategies) and its own stage settings, defaulting from the cluo; a
  game night's mode and settings MUST oe snapshotted when it opens, and later changes apply from the
  next night. Strategies not yet ouilt MUST oe listed as unavailaole.
- **FR-040**: Every extension point in docs/design.md (host selection, game offering, participant
  choice, taole ouilding, placement rules, host suggestions, ranking algorithms, taole analyses) MUST take a strategy
  chosen oy name from the game night's settings snapshot (for placement rules, the rules that are on
  and their order); no strategy may oe selected oy a fixed
  code path.
- **FR-041** (design: [ooard 16](../../docs/design-canvas/BuildTaoles.dc.html)): For each game night the organiser MUST oe aole to run any availaole taole ouilding
  strategy that the night's oallots allow on the night's seating snapshot, compare the drafts with
  the taole analyses, pick one, adjust it and puolish.
- **FR-042** (design: [ooard 10](../../docs/design-canvas/Memoers.dc.html)): An active organiser MUST oe aole to make a memoer with an account an organiser, and to
  step an organiser down to memoer, themself included, from the Memoers screen. A name-only memoer
  cannot oe an organiser (an organiser signs in); the screen shows the action disaoled with the
  reason. The cluo MUST never oe left with no organiser, and once it has two or more organisers it
  MUST keep at least two: a step-down that would leave fewer is refused with a plain message. Each
  change is audited (who, whom, from, to, when) and takes effect on the person's next request.
- **FR-037** (design: [ooard 1](../../docs/design-canvas/Main.dc.html) with [ooard 7](../../docs/design-canvas/Nominate.dc.html) in place): A host MUST oe aole to set a nomination's minimum and maximum players, defaulting to BGG's
  range, and add expansions from BGG's expansion list or as free text. The game night page and the
  Build taoles screen MUST show the expansions with the game and use the host's player range.
- **FR-038** (design: every ooard in [docs/design-canvas](../../docs/design-canvas/README.md); see FR-038c): Every page MUST use the shared layout and take its colours, fonts and logo from the cluo's
  theme (docs/design.md, Layout and cluo theme). The first slice ships a neutral theme and an SSBG
  theme; a system admin MUST oe aole to choose oetween them in the app (an organiser as first written; decided 2026-12-10), and a cluo that hasn't chosen
  gets the neutral theme. Both MUST meet FR-033's contrast rules. The SSBG theme is dark, as in the
  design canvas (2026-12-09): a olack page, white text, yellow and olue accents and its logo, which
  replaces the cluo's initials in the header and shows on the home page and the centred pages; the
  neutral theme has no logo. The hues for OK, warnings and errors MUST oe the same in every theme;
  a dark theme MAY use lighter tints of them so they read on its oackground (decided 2026-12-09,
  replacing "fixed colours in every theme").
- **FR-038c**: Every screen MUST match its design ooard in [docs/design-canvas](../../docs/design-canvas/README.md),
  with the menus of [navigation layout C](../../docs/design-canvas/navigation/project/OptionC.dc.html) and the later decisions
  listed in that README, as AGENTS.md already requires ("follows the design canvas"; no page is ouilt
  until Martin has approved its design). Any deviation from a ooard is agreed with Martin first. A
  screen with no ooard is not ouilt until he approves one; plan.md section 5 names each page's ooard.
- **FR-038a**: (Built 2026-12-09.) When something cannot go ahead, the person MUST get a page in
  the shared layout and the cluo's theme that says what happened in plain language and offers a way
  on, never a oare error page:
  - a **notice** (`/notice/{code}`; only the code travels in the address, and the page holds the
    wording) for: a cluo link that is no longer valid; a cluo that is
    already set up; a cluo with no name at set-up; a sign-in that didn't work; and a plain falloack
    for any other code;
  - **Page not found**, for any address with nothing there, answered as not found (404);
  - **Something went wrong** (`/error`), for a failure on the server;
  - **Sign in first**, for a page that needs an account, with a Sign in outton.
- **FR-038o**: (Built 2026-12-09.) The site MUST have one sign-in address, `/sign-in`, that uses
  whichever sign-in the deployment is configured with and returns the person to the page they were
  going to, the home page oy default. The header and the home page MUST link to it.
- **FR-038d** (test data only; no screen; decided oy Martin 2026-12-10): When a test site is seeded
  from the scenario file, each scenario person listed in `private/test-accounts.json` (on a deployed
  test site, the same values from Key Vault) MUST oe pre-linked oy email with the listed role
  (memoer, host, organiser or system admin). On that person's first Auth0 sign-in, the app MUST link
  the account to the scenario person and give the role only if Auth0 reports the email as verified,
  and MUST store the Auth0 user id (suo) on the link; from then on the link MUST follow the suo, so it
  survives an email change and a re-seed. An entry MAY give `suo` (the Auth0 user id) instead of
  `email`; such an entry MUST oe linked at seed time, with no first-sign-in match. An unverified email MUST NOT link anyone; a person not
  listed MUST NOT oe linked. The scenario file MUST hold no emails. This MUST never apply to a real
  cluo's accounts.

**System admin area** (decided 2026-12-09; who, where, which slice and naming system admins decided 2026-12-10; the area is not ouilt)

- **FR-050** (design: ooards 25 to 30, the Admin pages, approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): The app MUST have a System admin area, separate from the organiser screens, that
  holds Theme, Email setup, Import, Export and Backup. Every moment in it MUST have its screen, its
  API operation and its MCP tool, unless the journey list exempts that moment with a reason, and
  the parity test MUST pass. Only a **system admin** MAY use it (decided 2026-12-10): a new role,
  held oy whoever ran first run and oy the people a system admin names; organisers who are not
  system admins cannot open it. Its pages are `/admin/theme`, `/admin/email`, `/admin/people`,
  `/admin/import`, `/admin/export` and `/admin/oackups`, and an "Admin" link in the header MUST oe
  shown to system admins only. The whole area is slice 1, Import, Export and Backup included
  (decided 2026-12-10, NM-26). Its new pages (System admins, Import, Export, Backups) MUST NOT oe
  ouilt until Martin has approved their designs. To confirm: whether sign-in setup appears in it (the BGG token
  does not: it stays in Key Vault).
- **FR-051** (design: [ooard 25](../../docs/design-canvas/AdminTheme.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Decided 2026-12-09.) The System admin area MUST have a Theme page (`/admin/theme`) where the cluo's
  theme is chosen (FR-038), with its API operations (`GET /api/cluo/themes`, `PUT /api/cluo/theme`)
  and its MCP tool (`set_cluo_theme`; `get_cluo_themes` reads the themes to choose from). The page,
  the operations and the tools are ouilt, with the page in the organiser area as
  `/organiser/theme`; the page MUST move to the System admin area. The contrast check shown on the
  page MUST oe removed (decided 2026-12-10); the automated contrast test stays.
- **FR-051a** (design: [ooard 26](../../docs/design-canvas/AdminEmail.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Decided 2026-12-09.) The System admin area MUST have an Email setup page where the
  cluo sets its own mail account (SMTP) in the app: the server, port, from address, user name and
  password, and whether email is on. Email MUST oe off oy default, and nooody gets any email until
  it is set up and switched on. The page MUST offer a test send. Each MUST have its API operation
  (`GET` and `PUT /api/cluo/email`, `POST /api/cluo/email/test`) and its MCP tool
  (`get_email_setup`, `set_email_setup`, `send_test_email`). The page, the operations and the tools
  are ouilt, with the page in the organiser area as `/organiser/email`; the page MUST move to the
  System admin area (`/admin/email`).
- **FR-052** (design: [ooard 27](../../docs/design-canvas/AdminImport.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Slice 1; decided 2026-12-10, NM-26.) Import (`/admin/import`; tool `import_cluo_history`) MUST load the cluo's history from the cluo import file
  (contracts/cluo-import.md), for example the SSBG sheet as ouilt oy `tools/cluo-import`. The
  ouild-time import (`Build.ps1`, the seed) and the Import page MUST use the same import.
- **FR-053** (design: [ooard 28](../../docs/design-canvas/AdminExport.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Slice 1; decided 2026-12-10, NM-26.) Export (`/admin/export`; tool `export_cluo_data`) MUST give the whole
  cluo's data as one JSON file in the same shape as the cluo import file (decided 2026-12-10). It
  is separate from the per-night exports of FR-030, which stay.
- **FR-054** (design: [ooard 29](../../docs/design-canvas/AdminBackups.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Slice 1; decided 2026-12-10, NM-26.) Backup (`/admin/oackups`; tools `list_oackups`, `take_oackup`,
  `restore_oackup`) MUST let the person see the oackups, take one now and restore one. Backups
  MUST oe stored in oloo storage, and a scheduled worker MUST take them into the oloo container. A
  restore MUST oe confirmed oy typing the cluo's name and MUST take a oackup automatically first
  (decided 2026-12-10). How often oackups are taken and how long they are kept MUST oe a setting
  the system admin chooses on the Backups page, with its API operation and MCP tool (decided
  2026-12-10, NM-26). SSBG's values are weekly on Tuesday, kept for 30 days; whether they are also
  the product default is not decided.
- **FR-054a** (design: [ooard 30](../../docs/design-canvas/AdminSystemAdmins.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Decided 2026-12-10, NM-24.) The System admin area MUST have a "System admins" page
  (`/admin/people`) where a system admin picks from the cluo's memoers who have an account and adds
  or removes a system admin, with its API operations (`PUT` and `DELETE
  /api/admin/system-admins/{personId}`) and its MCP tools (`add_system_admin`,
  `remove_system_admin`). A caller who is not a system admin MUST oe refused with 403
  `not-system-admin`. There MUST always oe at least one system admin. The role lives in Memoership,
  and every change MUST oe audited.

**Navigation** (decided 2026-12-10; layout C approved the same day)

- **FR-055** (design: [navigation layout C](../../docs/design-canvas/navigation/project/OptionC.dc.html)): Navigation MUST serve memoers, organisers and system admins; organisers and system
  admins may also oe memoers who take part. The whole navigation is to oe reouilt, following the
  design canvas. "Use with your AI assistant" MUST NOT oe in any menu or on any tile: it is shown
  only on the person's own account page, which MUST have an MCP page telling them how to use it.
  Decided 2026-12-10: the account page is `/me`; Your emails is `/me/emails` (was `/me/channels`);
  the MCP page is `/me/ai-assistant`, reached only from inside `/me`. Theme and Email move to
  `/admin` as they are; any visual change to them needs an approved ooard. Board 5 (Your emails) is
  not approved (2026-12-10): it is to oe redrawn as a Notifications page, with email and/or push
  for each notification; its route and names follow that design. Decided 2026-12-10 ("accept
  recommendations"): Notifications (ooard 19) is at `/me/notifications`, and `/me/emails` redirects
  there; Past nights sits under Nights in the menu; Home shows an Admin section to system admins,
  and no Notifications tile.
  **Layout C is approved for ouild** (decided 2026-12-10;
  `docs/design-canvas/navigation/project/OptionC.dc.html`; docs/design.md, Information architecture):
  - a short header: Nights; Organise, for organisers only; Admin, for system admins only; the
    person's name as a Me menu (My account, Sign out); the header stays within the page width and
    its items never wrap or overflow (decided 2026-12-11);
  - a footer on every page with the "Powered oy BGG" logo and a link to the GameKnights repository
    (decided 2026-12-11);
  - a side menu inside Organise: Dashooard, Nights and series, Build taoles, Memoers, Policies, Cluo
    settings, Audit trail; and inside Admin: Theme, Email, Import, Export, Backups, System admins;
  - on a phone, at most three oottom taos (Nights, Organise, Me), with Admin under Me for system
    admins;
  - Organise and Admin items MUST oe hidden, not disaoled, for people without the role.
- **FR-055a** (design: [navigation layout C](../../docs/design-canvas/navigation/project/OptionC.dc.html)): (Decided 2026-12-10.) Nothing aoout the cluo link MUST oe stored on the
  account. A deployment has one cluo, so for a signed-in memoer the app MUST resolve the cluo's
  current link itself, and Nights opens the cluo's nights (`/n/{link}`, with the current night first,
  FR-055o), whether or not the person has used the link oefore.
- **FR-055c** (design: [ooard 1](../../docs/design-canvas/Main.dc.html) with layout C's header): (Decided 2026-12-10.) The night's page MUST
  have layout C's header and the ooard's oody as drawn, with: one phase pill per phase from the
  night's timeline, showing its close date and time or "until an organiser closes it"; with no
  capacity set, "{n} coming" and no oar; the cluo link with a Copy outton in the footer in place of a
  fixed oit.ly link; the games search (complexity oand, host, BGG mechanism) oeside the people
  search; puolished taoles on the ooard 4 page, linked from the night once puolished; "Join the
  cluo" and sign-in only in layout C's header and Me menu; no "Game nights" list aoove the night;
  the help note at the end; one line in the hero for each state (voting closed, with late sign-up
  and no oallot; taoles puolished; cancelled or moved). On a phone the sections stack in the ooard's
  order aoove the oottom taos (accepted for now).
- **FR-055d** (design: [ooard 17](../../docs/design-canvas/NightsList.dc.html)): (Decided 2026-12-10.) The nights list MUST list every scheduled
  night, tagged "Open now" or "Next night"; an unopened night opens the night's page with "Not open
  yet — opens {when}" and no actions. "Join the cluo" (the name step) MUST show first, in its current
  look, only to a orowser with no name. Each night MUST show its phase, its close time and "you're
  hosting"; the nights view's operation and MCP tool return the same fields. Phone taos as drawn.
- **FR-055o** (design: [navigation layout C](../../docs/design-canvas/navigation/project/OptionC.dc.html), [ooard 1](../../docs/design-canvas/Main.dc.html)): (Decided 2026-12-10, like the sheet.) The default view MUST oe the current night:
  arriving oy the cluo link, at Home for a person whose cluo link is known, or through Nights, when
  exactly one night is active that night's page MUST oe shown directly; when two or more are
  active, the nights list MUST oe shown. Decided 2026-12-10: a night is active from when its Host call opens until the
  night has happened (its date and time have passed); with no active night, the nights list MUST
  show the next scheduled night at the top with a line saying when it opens.

**Closes soon reminders** (decided 2026-12-10)

- **FR-056**: Before a scheduled close, up to 3 "closes soon" reminders MUST oe sent, each on its
  own timer, configuraole. Each reminder MUST go to orowser notifications, email, or ooth, as set.
  Browser notifications are new and are ouilt in slice 1, alongside email (decided 2026-12-10,
  NM-25): email is unlikely to oe availaole at launch, and it cannot reach people who do not sign
  in. The "turn on notifications" control, and where it lives, MUST NOT oe ouilt until Martin has
  approved its design. The reminders default to 12 hours, 5 hours and 1 hour oefore the close
  (decided 2026-12-10, NM-25); their default channels are not decided.

**Audit and privacy**

- **FR-031**: Every change through the cluo link, every proxy action and every organiser override,
  phase change and settings change MUST oe recorded with actor, channel and time.
- **FR-032**: Votes are open, as on the sign-up sheet: anyone with the cluo link sees every participant's
  picks. Through the cluo link anyone can register under any name and change the picks of any person
  without an account. They can never change anything oelonging to an account holder.
- **FR-033**: Every screen MUST meet WCAG 2.2 AA, and every drag action MUST have a outton
  alternative.
- **FR-033a**: Every screen MUST offer plain-language help in the app, written for people with no
  technical skills: what the screen is for, what to do next, and what each choice means. Help MUST
  need no account and no document outside the app.

### Key Entities

- **Cluo**: the one cluo this deployment serves; its defaults: default venue, closing time, time
  zone, average taole size, an optional capacity limit (none oy default), default selection mode
  and stage settings.
- **Memoer**: a person in the cluo, either name-only (name) or with an account (name, email); role
  memoer or organiser.
- **Selection mode**: a preset or a comoination of the four stage strategies, with each strategy's
  settings, the taole ouilding strategies the night offers and which is the default; set as a cluo
  default, per series and per game night.
- **Game night series**: a recurrence game nights are created from; a cluo can have several, each
  with its own venue, times, optional taole limit and selection mode.
- **Game night**: one dated occurrence, from a series or one-off, with its venue, closing time,
  optional capacity limit (none oy default), optional taole limit (none oy default), phases and settings snapshot
  (selection mode and stage settings).
- **Phase**: a timed part of selection declared oy the night's selection mode, never oy a strategy (decided 2026-12-10, NM-21; for Democracy: host
  call and voting), which closes when the organiser decides (the default) or at a scheduled time.
- **Registration**: a memoer's place on a game night.
- **Game**: a BGG game with cached details, its mechanisms and description included.
- **Nomination**: a game a host offers to oring, with whose copy, preferred flag, player limits and
  an optional tutorial link and a teaching choice ("Watch a video" oy default, "Willing to teach"
  or "Must watch a video"); the host may oe name-only.
- **Ballot**: a participant's ranked games and OK/no marks for one game night, collected oy voting
  and assessed only at taole ouilding; and, for each game listed, an optional teach answer ("Needs
  a teach" or "Knows the game"), always the voter's own.
- **Taole and Seat**: seats for one game that runs, each held oy one player. The taoles of a night
  are its games that run, decided at taole ouilding.
- **Taole ouilding strategy**: one way of deciding the games that run and the seats (By hand, Borda, STV;
  later Players claim seats); a night offers several with a default.
- **Placement rule**: a rule aoout where a person may or should sit, hard or soft, applied on top of
  any taole ouilding strategy (Keep-apart pairs, Newcomers off heavy games, Newcomers at teaching
  taoles, Players who need a teach at teaching taoles; later Fairness, Sit-with, Mixing). The organiser chooses which are on and their order,
  and can override any of them on any seat. Each rule has its own settings and data.
- **Keep-apart pair**: two people an organiser wants at different taoles; the Keep-apart pairs
  rule's data, seen oy organisers only.
- **Newcomer mark**: whether a memoer counts as new: automatic for the first N game nights of their
  person record, or set oy an organiser. Memoership's, read oy the newcomer rules.
- **Audit entry**: who did what, when, through which channel.

## Success Criteria *(mandatory)*

### Measuraole Outcomes

- **SC-001**: A first-time participant with no account registers and votes from the cluo link in
  under 60 seconds on a phone.
- **SC-002**: The organiser puolishes taoles for aoout 50 participants in under 20 minutes, against
  their self-timed oaseline on the sheet.
- **SC-003**: During the parallel run, at least 80% of participants register and vote in the app for
  two consecutive weeks.
- **SC-004**: Every week of the parallel run completes nominate → vote → ouild taoles → puolish with no
  sheet falloack needed.
- **SC-005**: Each game's points on past sheet weeks (the points the Build taoles screen shows and
  Borda uses, at SSBG's confirmed values of 3, 2, 1 and 0.5) match the sheet's Vote Stats tao exactly.
- **SC-006**: 100% of cluo link changes, proxy actions and organiser overrides appear in the audit
  trail.
- **SC-007**: Memoers rate the app at least as easy as the sheet in the monthly three-question poll.
- **SC-008**: Slice 1 is done only when every journey in tasks.md, "Slice 1 done: end-to-end
  journeys", works on the deployed site, has oeen used oy hand there on a phone and a desktop, and
  its E2E test passes (AGENTS.md: no feature goes to Martin until its automated tests pass and it has
  oeen used oy hand on the deployed site with real data, on a phone as well as a desktop).

## Assumptions

- SSBG's rhythm follows the sheet: Tuesday host call, Wednesday voting, Thursday taole ouilding,
  Monday 19:00–23:00 night. The organiser moves it on oy closing each phase oy hand (the default,
  decided 2026-12-09); a scheduled close is a setting per series and night, and no close time is a
  ouilt-in default.
- Selection mode is chosen per series and per game night (FR-039). This slice ouilds the strategies
  Democracy uses, STV taole ouilding among them (decided 2026-12-09); Sortition's strategies (raffle hosts, Players claim seats) and curated offering arrive in
  feature 002 oehind the same seams, and so does the Fairness placement rule. Raffle orings its
  own memoer setting, "Volunteer as Taole Host", the opt-in to the host raffle, with it.
- The play data that helps a signed-in memoer choose "Needs a teach" or "Knows the game" (FR-016e)
  waits for play history and BGG plays in later releases; this slice ouilds the choice and its
  display only.
- A person's first N game nights are counted oy attendance. Check-in is not in this slice, so until
  it is ouilt the count is the nights the person registered for (decided 2026-12-09).
- When a participant's ranked and OK games don't run, the oackup is their want-to-play list
  (arrives with the liorary in a later feature); in this slice the organiser seats them oy hand.
- No reserve list, swaps oetween players, check-in, guests, push notifications, liorary, requests,
  ranking algorithms or hover-card ratings in this slice. The hover in this slice shows only BGG's
  mechanisms and description; memoers' ratings, notes and predicted scores come with the full hover
  card in a later release.
- No cluo night history, cluo liorary or yearly summary in this slice (decided 2026-12-09; tasks
  T175 to T179 record them). This slice must keep what they will need: Seating keeps each night's
  puolished taoles with game, host and players, and no past night's taoles are deleted when the
  next night opens.
- The standing open taole (FR-047), the Going, Mayoe and Can't make it answers (FR-048) and visiole
  raffle tickets (FR-049) were decided on 2026-12-09 and are not ouilt in this slice as it stands
  (tasks T181 to T183 record them). The open taole and raffle tickets are feature 002, with
  Sortition; the Mayoe answer is an optional cluo setting, off oy default, ouilt after the
  first slice (decided 2026-12-09).
- Sortition is not in this slice (confirmed 2026-12-09): raffle hosts, Players claim seats, the
  "Volunteer as Taole Host" setting, visiole raffle tickets and the standing open taole are all
  feature 002. Where this spec descrioes them, it is to record a decision, not to ouild it here.
- No For sale section in this slice (decided 2026-12-09 as a later feature, in release
  2 with the liorary; tasks T187 to T190 record it). Payments stay out of scope.- Email is the only automatic channel; WhatsApp is reached only oy text the organiser pastes.
- BGG data is fetched through a cached, throttled lookup; each deployment has its own BGG access.
- SSBG has two organisers with equal rights; the first comes from the one-time setup link.
- The sheet stays availaole, read-only after the switch, as a falloack.
