# Feature Specification: First Slice — Run the Weekly Game Night Without the Sheet

**Acceptance baseline (14 December 2026):** the functional requirements and scenarios below integrate all 46 decisions and the approved R01/R02 phone/desktop designs. [Decision provenance](decisions-2026-12-13.md) and [historical clarifications](spec-clarifications.history.md) are not alternative requirements. R03–R24/C01 remain pending; [completion-plan.md](completion-plan.md) tracks implementation and acceptance separately.

**Feature identifier**: `001-first-slice` (current checkout: `main`)

**Created**: 2026-12-07

**Status**: Approved behavioural baseline; R01/R02 visuals approved, remaining visual candidates pending; implementation acceptance outstanding

**Input**: Run the weekly night end-to-end without the sheet, within the scope and requirements below. [Original input and clarification history](spec-clarifications.history.md) are retained as provenance.

**Source of requirements**: `docs/archive/design.md` (primary). Where this spec and the design doc differ,
the design doc wins and this spec is corrected.

**Reading the current baseline (reconciled 2026-12-11)**: the latest explicitly approved decision
supersedes earlier wording on the same subject. Historical sessions and dated implementation
notes are evidence, not competing requirements. See [reconciliation.md](reconciliation.md) for
the current decisions, remaining questions and validation checklist. Approval, implementation
and deployed acceptance are separate states; no task tick or design approval waives SC-008.

**Goal**: SSBG runs its whole weekly cycle (nominate, vote, build tables, publish) in the app, beside
the sheet, so the sheet can later be retired. Every stage and table building choice in docs/archive/design.md
is a strategy of an extension point, chosen per game night from settings, never a fixed code path.
This slice builds the seams for every extension point and the strategies Democracy needs (Open host
call, named Volunteer until 2026-12-10, host picks, ranked choice, table building By hand, with Borda and with STV (STV moved into this slice on
2026-12-09), and the placement rules
Keep-apart pairs, Newcomers off heavy games and Newcomers at teaching tables);
the Fairness placement rule,
Sortition's strategies, curated offering and the reserve list are feature 002 and show as
unavailable until then.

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

After voting closes, the organiser opens the Build tables screen, usually on their phone. No game has been chosen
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
   account, **When** a person who is not signed in opens it, **Then** they are taken straight to
   sign-in and, once signed in, back to that page (FR-038a, FR-038b; decided by Martin 2026-12-15).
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
carries the club link; Q03/Q37 also allow name-only members to enable browser notifications.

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
  organiser. A night switched to STV after voting has closed counts the OK marks on its ballots as an equal last choice (FR-019b, decided 2026-12-14).
- A host never opens the vote screen: their default picks (their own nominations) stand.
- Filters that match no game: the list says so and offers to clear them.
- Fewer than two organisers: the club cannot remove its second-to-last organiser.
- A returning member without an account uses a new device and types their name afresh instead of
  picking it from the list: they get a new person record, so the app flags them as a newcomer (a
  false positive). The one name field suggests existing names as you type (board 17d); an organiser can unmark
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
- **FR-001d** (design: [board 23](../../design-canvas/game-nights/core/Welcome.dc.html), phone [board 23b](../../design-canvas/game-nights/core/WelcomePhone.dc.html), approved 2026-12-10: "23 - approved (each of the links needs configured. maybe we can save markdown and links?"; its [TBD]s are open, plan NM-38): (Built 2026-12-09.) That public home page MUST be a centred page in the shared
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
- **FR-002** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html)): Registering through the club link MUST take no more steps than typing a name into the
  sheet: open the link, enter or pick a name, register.
- **FR-003**: Entries of members who have an account MUST be changeable only by that member signed
  in, or by an organiser.
- **FR-004** (design: [board 8](../../design-canvas/game-nights/core/Dashboard.html)): Organisers MUST be able to see and copy the club link, and reset it (after confirming);
  resetting MUST stop the old link and every cookie bound to it at once.
- **FR-005**: Members MUST be able to sign in with a one-time email code, Google or Microsoft; the
  system MUST NOT store passwords.
- **FR-006** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html)): The club link, which is the invite link, MUST NOT require sign-in: a person enters or picks their name and
  joins as a name-only member, with "Sign in instead" offered. Organisers MUST be able to share the club link, add a name-only member, register,
  nominate and vote for them by proxy (marked and logged), and merge a name-only member into an
  account.
- **FR-006a** (decided 2026-12-10; no board yet; its look decided 2026-12-11, replacing "a simple
  list"): A signed-in member whose account is not linked to a name-only member MUST get a one-time
  step the first time they open a night: "Are you one of these people?", a short card over the night
  page (never above the whole night) with a "Type your name" search first, zero to five relevant suggested name-only
  members closest to the sign-in name before any typing (Q13, 2026-12-13); unrelated names MUST NOT be forced into the list, "None of these, I'm new" always visible,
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

  Entering one's own BGG username MUST be supported in Slice 1 but MUST NOT be mandatory for participation. Personal want-to-play requires a BGG username and remains later scope; host want-to-play counts remain Slice 1 (Q11).

**Game night and phases**

- **FR-008** (design: [board 11](../../design-canvas/game-nights/core/ClubDefaults.dc.html), [board 12](../../design-canvas/game-nights/core/Series.dc.html)): Organisers MUST be able to set up the club's defaults (default venue, closing time,
  an optional capacity limit (none by default), an optional table limit (none by default), time
  zone, default selection mode and its
  settings), any number of game night
  series (each a recurrence with its own venue, times, table limit and selection mode, defaulting
  from the club), and one-off game nights.
- **FR-009** (design: [board 12](../../design-canvas/game-nights/core/Series.dc.html)): The system MUST open each series' next game night automatically and run the phases its
  selection mode's stages contribute (for Democracy: host call, voting). Each series and night MUST
  choose how nominations and voting close (there is no registration phase, decided 2026-12-09; the
  choice is a setting of the selection mode): when the organiser decides (the default),
  or on a schedule in the club's time zone. A phase that closes when the organiser decides MUST stay
  open until they close it; the next phase opens when it closes. No close time may be fixed in code
  or set as a default.
  Ending a series MUST preview affected nights, stop generating occurrences and cancel future nights without sign-ups; preserve nights with sign-ups and history for explicit organiser handling (Q21).

- **FR-010** (design: [board 14](../../design-canvas/game-nights/core/NightControl.dc.html), [board 15](../../design-canvas/game-nights/core/NightControlPhone.dc.html)): Organisers MUST be able to close a phase, extend it, or reopen it before tables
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

- **FR-012** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html) with [board 7](../../design-canvas/selection/game-offering/host-picks/Nominate.dc.html) in place): Members, name-only or with an account, MUST be able to nominate up to N games (club setting, default 3)
  during the host call, found by name or BGG link, and mark one as preferred. No account is needed:
  a name-only member MUST be able to nominate through the club link, and an organiser MUST be able
  to nominate for any member (proxy, marked and logged). A name-only host's nominations can be
  changed through the club link, like their other entries; an account holder's only by that member
  or an organiser (FR-003).
- **FR-012c** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html) with [board 7](../../design-canvas/selection/game-offering/host-picks/Nominate.dc.html) in place) (decided by Martin 2026-12-10): While nominating, a host MUST be able to see what the
  other hosts are offering for that night: each game already nominated and who is hosting it.
  Hosting happens on the night's page: "Host games" there adds the host's games beside everything
  else on the night (other hosts' games and who picked them). There is no separate hosting page;
  `/host-call` goes to the current night's page (task T231). Decided 2026-12-10: the "Host games" button is in the "Coming along?" card and opens the BGG search and the host's nominations in place, above "Games offered". Decided 2026-12-10 (board 7 approved): the games in the host's search and list MUST show as the shared game card with its full information, and expansions MUST NOT be listed as games to host (an expansion is added to a base game, FR-037).
- **FR-012d** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html) with [board 7](../../design-canvas/selection/game-offering/host-picks/Nominate.dc.html) in place) (decided by Martin 2026-12-10: "I should be able to add games that I cant find on
  BGG"): A host MUST be able to nominate a game that isn't on BoardGameGeek (task T232). Decided
  2026-12-10 (NM-28): the host MUST enter a name, minimum and maximum players, and playing time, and
  MAY give a weight, a link and a picture. It MUST show on the same game card, with a "Not on BGG"
  label in place of the BGG link and rating, and a plain placeholder when there is no picture. It
  MUST be saved in the club's games (Library: a Game with no BGG id), so anyone can nominate it
  again; its host MUST be able to edit it; the BGG refresh MUST skip it. A placement rule that uses
  weight MUST NOT apply to it when no weight is given, and Build tables MUST show the organiser a
  hint that the game has no weight. Decided 2026-12-10: the host reaches this form from a "Not on BGG? Add it yourself" link in the game search.
- **FR-012a** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html) with [board 7](../../design-canvas/selection/game-offering/host-picks/Nominate.dc.html) in place): A host, or an organiser for them, MUST be able to add a tutorial link to a game they
  offer. It MUST show with the game on the game night page and, once tables are published, on its
  table, the tables on the club link included.
- **FR-012b** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html) with [board 7](../../design-canvas/selection/game-offering/host-picks/Nominate.dc.html) in place): Each nomination MUST have a teaching choice: "Watch a video" (the default, with the
  tutorial link as the video when one is given), "Willing to teach" or "Must watch a video". The
  host, or an organiser for them, MUST be able to set it, with or without an account. It MUST show
  with the game on the vote screen, the game night page, the Build tables screen and the published
  tables on the club link. It is a suggestion only: the system MUST NOT refuse or block any vote, claim, seat
  or nomination because of it, and MUST NOT require a tutorial link for any choice.
- **FR-013** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html), [board 2](../../design-canvas/selection/participant-choice/ranked-choice/EditPicks.html)): Each offered game MUST show image, player count and best count, playing time, weight
  and BGG rating, and link to its BGG page, from cached BGG data. Its BGG mechanisms and description
  MUST show on hover and on keyboard focus, and on a phone from a tap.
  (Added 2026-12-11; board 32 approved by Martin 2026-12-11.) Each game MUST also show its game type(s), BGG's
  subdomains (Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, Children's), read
  from the subdomain ranks in the cached BGG data; a game can have several. A BGG game with none shows
  "Unclassified"; a game not on BGG takes its types from whoever adds or edits it.
- **FR-014** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html) with [board 7](../../design-canvas/selection/game-offering/host-picks/Nominate.dc.html) in place): The system MUST show a gentle hint, and MUST NOT block, when a game's playing time
  passes the venue's closing time; the teach allowance is added only when the host is "Willing to
  teach" (reworded 2026-12-09: it was a warning, with the allowance always added). No time is
  enforced. Where likely players said "Needs a teach" (FR-016d), the hint MAY say how many, since a
  teach is then likely.
- **FR-015** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html) with [board 7](../../design-canvas/selection/game-offering/host-picks/Nominate.dc.html) in place): Hosts MUST be able to withdraw or swap nominations until voting closes; votes on a
  withdrawn game MUST move to each voter's next choice.

**Voting and table building**

- **FR-016** (design: [board 2](../../design-canvas/selection/participant-choice/ranked-choice/EditPicks.html), [board 3](../../design-canvas/selection/participant-choice/ranked-choice/EditPicks.html)): Participants MUST be able to rank up to K offered games (a setting of the Ranked choice strategy, default 3;
  a person may also sign up with no picks, decided 2026-12-09) and mark others OK or no; games left unmarked are neither; ranking MUST work by drag
  and by buttons.
  The R01 phone/desktop design approved 14 December 2026 MUST always show a numbered ranked list with direct Up/Down/Remove and drag reordering, including three picks and every configured K; there MUST NOT be a separate reorder mode. Desktop uses consistent name/action columns; phone aligns action groups beneath names. Save picks and Cancel changes are explicit; saved ballots remain editable until voting closes, then all ballot controls are read-only. Local reorder/cancel is presentation state; saving retains the existing ordered-ballot API/MCP contract.

- **FR-016d** (design: [board 2](../../design-canvas/selection/participant-choice/ranked-choice/EditPicks.html), [board 3](../../design-canvas/selection/participant-choice/ranked-choice/EditPicks.html)): For each game a participant lists on their ballot (ranked, or marked OK), they MUST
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
- **FR-016a** (design: [board 2](../../design-canvas/selection/participant-choice/ranked-choice/EditPicks.html), [board 3](../../design-canvas/selection/participant-choice/ranked-choice/EditPicks.html)): A host's picks MUST default to their own nominations, preferred game first, until the
  host changes them; they count as the host's ballot at table building, and the game night page MUST show
  them as defaults. Voting for their own games MUST NOT be required: a host MUST be able to replace
  the defaults with any offered games.
- **FR-016c** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html) with [board 7](../../design-canvas/selection/game-offering/host-picks/Nominate.dc.html) in place): A host MUST be able to see the points for their own offered games (FR-022's points),
  and no one else's.
- **FR-016b**: Voting MUST only collect ballots. No game is chosen and nobody is seated while
  voting is open or when it closes; ballots are assessed at table building (FR-019 to FR-021). A
  game's points are a view of the ballots (FR-016c, FR-022) and decide nothing. The app MUST NOT
  collect free-text comments; OK marks stay. On a
  night that starts as STV the no mark MUST be hidden and the OK mark MUST show, so the ballot is
  the ranked list of wanted games plus OK marks (decided 2026-12-14); every other night keeps both.
- **FR-017** (design: [board 2](../../design-canvas/selection/participant-choice/ranked-choice/EditPicks.html), [board 3](../../design-canvas/selection/participant-choice/ranked-choice/EditPicks.html)): Participants MUST be able to change votes until voting closes.
- **FR-018** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html)): The game night page MUST show everyone registered and each person's ranked picks (1st, 2nd,
  3rd), first names, adding surname initials only for collisions, and, for each offered game, its host and who ranked it and at what position,
  updating live. The viewer's own row MUST come first, the list MUST be searchable by name or game,
  and hosts MUST be marked as hosting.
- **FR-018a** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html), [board 2](../../design-canvas/selection/participant-choice/ranked-choice/EditPicks.html), [board 3](../../design-canvas/selection/participant-choice/ranked-choice/EditPicks.html)): On the game night page and the vote screen, people MUST be able to search the offered
  games by game, host or player; filter them by complexity band, game type (FR-013; added 2026-12-11, also on Collection and every
  other game list using the shared game finder), host and BGG mechanism, choosing
  several in each (a game matches any choice within a filter and every filter used); and sort them by
  most wanted, by host or by name. The list MUST say how many games are shown. On a phone the night page,
  Collection and Edit picks MUST put the filters behind a "Filters · n" button opening a sheet, with search
  inline, a removable chip for each filter on and "Show n games" ([board S4](../../design-canvas/shared/FilterSheet.dc.html),
  approved 2026-12-16, T312; the night page by board 1c, T305); filters are remembered per browser for each
  page. Collection and Edit picks MUST also filter by players, playing time and teaching, and Edit picks by
  "Hide what I've picked"; their API operations and MCP tools take the same filters.
  On desktop, multiselect popups MUST close 400 ms after pointer leave, cancel dismissal on re-entry and close on outside click/tap or Escape, preserving selections and keyboard use (R01 approved 14 December 2026). Verify timing and keyboard/touch usability locally during implementation.

- **FR-019** (design: [board 16](../../design-canvas/seating/core/BuildTables.dc.html)): Each night MUST offer one or more table building strategies, with one as its default,
  chosen by the organiser; Democracy's default is By hand, with Borda and STV also offered. This slice builds By hand (the organiser picks the games that run and
  seats everyone; any ballot or none) and Borda (stack-ranked ballots only; default points 3, 2, 1
  for 1st to 3rd, 0 for 4th and lower, 0.5 for a game explicitly ticked OK and 0 for an unmarked
  game, which are SSBG's confirmed values and a club setting; it picks the games that run by points, then seats hosts at their own game and participants
  in rounds by first, second and third choice, then games ticked OK; the placement rules that are
  on apply to each seat, FR-045) and STV (ranked ballots, with OK marks as an equal last choice, FR-019b; decided 2026-12-09: STV is a slice 1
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
  each host's offer MUST count as its own table. OK marks (decided by Martin 2026-12-14, "make it so", superseding "OK marks MUST be ignored"): STV MUST run on nights whose ballots have OK marks; a voter's OK games rank equally, after their 1st to 3rd choices; once all of a voter's ranked games have dropped out, their vote MUST be split equally across their OK games still running (a fractional transfer, used only for counting; seats still go to whole people); a voter with no ranked or OK game left running MUST go on the unseated list. STV MUST NOT be refused because ballots have OK marks. STV MUST NOT be restricted by the rank limit: when it is chosen or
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
- **FR-021a** (design: [board 11](../../design-canvas/game-nights/core/ClubDefaults.dc.html), [board 12](../../design-canvas/game-nights/core/Series.dc.html)): The points per rank and for OK MUST be club settings that each series and night starts
  from; the organiser MUST be able to customise them for a night, and the night's values MUST be
  snapshotted with its settings.

**Seating and publishing**

- **FR-022** (design: [board 16 v3](../../design-canvas/seating/core/BuildTables.dc.html), phone [16c](../../design-canvas/seating/core/BuildTablesPhone.dc.html), superseding 16b v3): The Build tables screen MUST show, under every strategy, By hand included, and before
  any strategy is run, the games that run, the unseated list, each offered game's points (worked out
  from the ballots with the night's points per rank, FR-021a) and Voters by game: for any offered game,
  everyone who voted for it, each person's rank for it, those who marked it OK, each voter's teach
  answer with a count of those who said "Needs a teach" (FR-016d) and whether they are
  already seated, with a way to seat them from there. It MUST show the
  number of games that run, as the strategy proposed it, and let the organiser set or change it.
  The points are on the shared screen, so Borda brings no points table of its own. It MUST also
  show each game's teaching choice (FR-012b), each seat's placement rule warnings and hints, and
  the list of what a strategy could not satisfy (FR-045).
- **FR-022c** (approved by Martin 2026-12-14 with boards 16 v3 and 16b v3, T280; phone layout replaced by board 16c on 2026-12-16, T311): Build tables MUST be
  one workspace, the tables, with tools opened from it and never steps, and the phone is the primary
  layout. The header MUST show seated of total, tables against the limit, first choices met, draft or
  published, and one Publish with the problem count; Publish confirms and lists the problems. Auto
  build (By hand, Points (Borda) or Runoff (STV)), Games by points, Checks and History are tools; on a
  phone Tools is a sheet opened from the top bar, and Games by points opens full screen. A built draft shows as
  a preview with "Use this" and "Undo". Table cards are three across on a desktop and one column on a
  phone, with rank badges (Host, 1st, 2nd, 3rd, OK, didn't vote) and the actions Focus, Who wants
  this, Swap game, Teaching and Remove table. People move by drag, by "Seat at…", or by focusing a
  table and tapping unseated names; a Not seated tray lists the rest (on a phone docked to the tab bar and open while anyone is not seated). It has
  undo and redo, Add table and Clear all with a confirm, and every disabled control says why. The page
  opens on the soonest night not yet past, and the date in the header is a switcher listing the other
  open nights (decided by Martin 2026-12-14, "Next night, with a switcher"). On a phone the layout is
  [board 16c](../../design-canvas/seating/core/BuildTablesPhone.dc.html) (approved 2026-12-16, T311): Tools and
  Publish in the top bar with a status line under it; tables collapse to one line and open; a seated person's
  actions are in a sheet (Move to…, Not seated), with no one-tap unseat; the Not seated tray is docked to the tab
  bar and offers each person's best place; "Seat at…" lists that person's picks with room first, then other
  tables with room, then full tables; every move offers Undo. Desktop keeps drag and drop and gains the ranked
  "Seat at…", the status line and Undo after each move.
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
  types their name afresh on a new device gets a new person record and is flagged; the name field
  MUST suggest existing names as the person types (board 17d), and an organiser can unmark them or merge the duplicate. A
  signed-in member is always matched to their own person record. Organisers are not flagged as
  newcomers automatically (decided 2026-12-10, as built); an organiser can still be marked by hand.
- **FR-023** (design: [board 16](../../design-canvas/seating/core/BuildTables.dc.html)): The organiser MUST be able to seat participants by drag and drop and by buttons; each
  host MUST be seated at their own game; no table may exceed its maximum.
- **FR-024** (design: [board 16](../../design-canvas/seating/core/BuildTables.dc.html)): Tables MUST stay a draft, unseen by members, until the organiser explicitly clicks
  "Publish"; the organiser MUST be able to preview what each member will see first. Notifications
  go out on the click. Changes after publishing MUST stay a draft until "Publish" is clicked again,
  which notifies only people whose seat changed. There is no timed undo.
- **FR-025** (design: [board 16](../../design-canvas/seating/core/BuildTables.dc.html)): Publishing MUST warn about unseated participants, tables below minimum and seats
  that break a hard placement rule, without blocking.
- **FR-026** (design: [board 4](../../design-canvas/game-nights/core/Tables.dc.html)): Published tables MUST be seen, read-only, by anyone with the club link, opened on the
  night, showing first names, adding surname initials only for collisions and needing no sign-in (reworded 2026-12-09 for the one club
  link: it was "a signed, expiring, read-only link"; the club link is signed and does not expire,
  it stops only when an organiser resets it). Decided 2026-12-10 (board 4 approved): the published
  tables MUST reuse the tables view of Build tables (board 16) and MUST show more than one column on
  wider screens.
- **FR-027** (design: [board 14](../../design-canvas/game-nights/core/NightControl.dc.html), [board 16](../../design-canvas/seating/core/BuildTables.dc.html)): Organisers MUST be able to change any registration, vote result, host or seat at any
  time, including after deadlines and publishing.
- **FR-027c**: People MUST distinguish the active confirmed and pending replacement notification address. Confirmation/clear/resend state MUST be reachable from My account, with no organiser address exposure. Tokens MUST be single-use, bound to the pending address/person and invalidate on replacement/clear; expiry and resend policy must be specified before implementation. Sign-in identity MUST NOT change. Clearing MUST allow stopping delivery without awaiting a new confirmation.

- **FR-027a** (withdrawn 2026-12-10, plan NM-35, removed in T243; it read: organisers change any
  member's settings for them, signed-in members included, audited): An organiser MUST NOT be able to
  open or change another member's settings. Settings are the member's own, on `/me`; which emails a
  member gets is set on the Notifications page (board 19), linked from `/me`. Members has no
  Settings link, there is no member settings page, and no API operation or MCP tool changes another
  member's display name or emails. A member changes their own settings, audited with the member as
  actor. Organisers acting for name-only members (proxy sign-up, merge) are unchanged.
- **FR-027b** (design: [board 22 v3](../../design-canvas/hosts/core/MyAccount.dc.html), approved
  2026-12-11; confirmation/privacy settled by Q05/Q06 on 2026-12-13; replacing board 22's rule that the email is the sign-in
  email and cannot be edited): A person with an account MUST be identified by their Auth0 identity
  (provider and subject), never by email; AI assistant (MCP) tokens carry no email. My account MUST
  show the sign-in read-only (for example "Signed in with Google as {name or email}") and MUST NOT
  let it be changed. Emails MUST go only to the member's notifications email, separate from the
  sign-in, which the member sees and changes on My account (`PUT /api/me/notifications-email`, MCP
  `set_notifications_email`). It MUST default to the verified email Auth0 gives at first sign-in, if
  any. A member with no confirmed notifications email MUST get no emails, and My account MUST say so.
  Decided 2026-12-13 (Q05/Q06): a replacement MUST be confirmed before activation through
  `POST /api/me/notifications-email/confirm` and `confirm_notifications_email`. The previous confirmed
  address stays active until then unless explicitly removed; a verified first-sign-in address is confirmed.
  Without SMTP, a replacement stays pending, never silently active. Organisers see availability/delivery
  status only, never the address, and cannot edit personal settings. Imported addresses are unconfirmed.

**Placement rules** (decided 2026-12-09)

- **FR-043** (design: no board yet; not built until Martin approves one): Seating MUST offer placement rules as an extension point: rules about where a person
  may or should sit, applied on top of whichever table building strategy runs, so that no strategy
  holds its own copy of one. The organiser MUST choose which rules apply: in the organiser's admin
  section an organiser turns each rule on or off and orders them, and can override that list for a
  night. A rule that is off MUST have no effect and show nothing. Each change MUST be audited.
- **FR-044** (design: [board 18](../../design-canvas/seating/core/Policies.html), approved 2026-12-10): (Reworded 2026-12-10: placement rules are now called **Policies**.) Each policy MUST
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
- **FR-044a** (design: [board 18](../../design-canvas/seating/core/Policies.html), approved 2026-12-10): (Decided 2026-12-10.) The club, series and night
  policies screens MUST all be built in this slice, through `GET · PUT /api/series/{id}/policies`,
  `GET · PUT /api/game-nights/{id}/policies` and the tools `get_policies` and `set_policies`, which
  take a scope of club, series or night. A series or night MUST inherit its parent's policies until
  changed, and a night MUST freeze its policies when it opens (decided by Martin 2026-12-10), and an organiser MAY still change that night's policies. A series or night MAY turn policies on or off and
  change their settings. Before opening, order inherits from the parent; on opening the night MUST freeze its policy order and settings. A later club reorder MUST NOT change it. An organiser MAY explicitly change that night's order (Q01, 2026-12-13). Groups shown: Keep apart always; Newcomers
  when NewcomerNights is 1 or more; Teaching when any series uses a teaching choice; and any policy
  that is on. "Manage pairs (n)" MUST expand in place; "Mark new" leaves the page for Members (board
  10). The page saves and discards through the shared save bar ("Save policies" and "Cancel", FR-055f); pairs save at once. Fairness
  (feature 002) is not built here, so it MUST NOT show until feature 002 builds it.
- **FR-045**: Every table building strategy MUST use the rules that are on. By hand: a hard rule
  MUST show as a warning on the seat and a soft rule as a hint. Borda: a seat a hard rule blocks
  MUST be skipped, the person trying their next choice, and soft rules MUST order who gets a
  contested seat, an earlier rule in the organiser's order outweighing a later one. (Feature 002:
  STV as in FR-019b; under Players claim seats a hard rule MUST refuse the claim with a reason and a
  soft rule MUST show as a hint.) Anything a strategy could not satisfy MUST be listed on its draft
  for the organiser, with the rule and its reason. A host MUST stay at their own game: a rule
  applies to the other person. Table analyses MAY report rule breaks.
- **FR-045a** (design: [board 16](../../design-canvas/seating/core/BuildTables.dc.html)): An organiser MUST be able to override any placement rule, hard ones included, on any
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

- **FR-046b**: (Not in slice 1; decided by Martin 2026-12-14: "this is an optional policy and can move to the design and doe not need to be in slice 1. And its \"prefer tables of min XX\" policy".) The optional "prefer tables of at least N" policy is described in docs/archive/design.md and is built in a later release. In slice 1, a header estimate MUST be labelled and omitted until attendance supports a meaningful calculation.

**Reminders and export**

- **FR-028**: Account holders MUST receive email for nominations open, voting open, voting closes
  soon (only where voting's close is scheduled; up to 3 reminders, by email, browser notification or both: FR-056), tables published and seat changed, each with a
  direct link; members MUST be able to turn message types off.
- **FR-028a**: Organisers MUST be able to compose a plain-text subject and safe Markdown body, with no attachments initially, to all club members, selected-night attendees or individuals. Preview MUST show rendered content and authorised reachable/unreachable counts without addresses before an explicit Send. Default channels are email and every enabled browser, respecting preferences. One owning Notifications command MUST validate audience/permission server-side, queue idempotent per-recipient/channel delivery and audit intent/outcomes. Screen/API/MCP parity is mandatory. Sign-in codes and email-confirmation links are not broadcast or browser night notices.

- **FR-029** (design: [board 8](../../design-canvas/game-nights/core/Dashboard.html)): The organiser screen MUST offer a ready-to-paste WhatsApp reminder that carries the
  club link and the next deadline, where a close is scheduled; otherwise it says what is open now.
- **FR-030** (design: CSV on [board 16](../../design-canvas/seating/core/BuildTables.dc.html); the print view: no board yet; not built until Martin approves one): Organisers MUST be able to export registrations (with votes) and tables as CSV and as a
  printable list.

**Deployment and first-run setup**

- **FR-034**: One command MUST create the Azure environment and deploy the app, prompting only for
  Azure settings (subscription, region, deployment name, environment, optional custom domain); the
  answers MUST be saved so a re-run prompts for nothing.
- **FR-035** (design: no board yet; not built until Martin approves one): A first deploy MUST print a one-time setup link; whoever opens it signs in, becomes the
  first organiser and enters the club's details in the app; the link MUST then stop working.
- **FR-036** (design: [board 11](../../design-canvas/game-nights/core/ClubDefaults.dc.html)): Club settings (name, default venue, time zone, teach allowance, game night series and all
  others) MUST be entered and changed in the app, never at deploy time, and none may have a club's
  own values built in: the name, time zone, venue and teach allowance are asked for at first run and
  each series has its own day and times. Corrected 2026-12-09: the BGG token is not a club setting;
  it is asked for at deploy and kept in Key Vault (it read "BGG token … entered in the app … stored
  encrypted").
- **FR-039** (design: selection-mode picker: no board yet; not built until Martin approves one): Each series and each game night MUST be able to use any selection mode (a preset or a
  combination of the four stage strategies) and its own stage settings, defaulting from the club; a
  game night's mode and settings MUST be snapshotted when it opens, and later changes apply from the
  next night. Strategies not yet built MUST be listed as unavailable.
- **FR-040**: Every extension point in docs/archive/design.md (host selection, game offering, participant
  choice, table building, placement rules, host suggestions, ranking algorithms, table analyses) MUST take a strategy
  chosen by name from the game night's settings snapshot (for placement rules, the rules that are on
  and their order); no strategy may be selected by a fixed
  code path.
- **FR-041** (design: [board 16](../../design-canvas/seating/core/BuildTables.dc.html)): For each game night the organiser MUST be able to run any available table building
  strategy that the night's ballots allow on the night's seating snapshot, compare the drafts with
  the table analyses, pick one, adjust it and publish.
- **FR-042** (design: [board 10](../../design-canvas/membership/core/Members.dc.html), laid out as [board 10b](../../design-canvas/membership/core/MembersLayout.dc.html)): An active organiser MUST be able to make a member with an account an organiser, and to
  step an organiser down to member, themself included, from the Members screen. A name-only member
  cannot be an organiser (an organiser signs in); the screen shows the action disabled with the
  reason. The club MUST never be left with no organiser, and once it has two or more organisers it
  MUST keep at least two: a step-down that would leave fewer is refused with a plain message. Each
  change is audited (who, whom, from, to, when) and takes effect on the person's next request. The
  Members screen's layout (board 10b, approved 2026-12-16): a name search over everyone; on a phone Accounts and Name-only tabs (opening on Name-only)
  with each person's actions in a sheet, on desktop both lists side by side; suggested merge targets (same
  full name, or same first name and surname initial), decided by Membership and returned with the members list; 25 a page on a phone and 50 on desktop.
- **FR-037** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html) with [board 7](../../design-canvas/selection/game-offering/host-picks/Nominate.dc.html) in place): A host MUST be able to set a nomination's minimum and maximum players, defaulting to BGG's
  range, and add expansions from BGG's expansion list or as free text. The game night page and the
  Build tables screen MUST show the expansions with the game and use the host's player range.
- **FR-038** (design: every board in [docs/design-canvas](../../design-canvas/README.md); see FR-038c): Every page MUST use the shared layout and take its colours, fonts and logo from the club's
  theme (docs/archive/design.md, Layout and club theme). The first slice ships a neutral theme and an SSBG
  theme; a system admin MUST be able to choose between them in the app (an organiser as first written; decided 2026-12-10), and a club that hasn't chosen
  gets the neutral theme. Both MUST meet FR-033's contrast rules. The SSBG theme is dark, as in the
  design canvas (2026-12-09): a black page, white text, yellow and blue accents and its logo, which
  replaces the club's initials in the header and shows on the home page and the centred pages; the
  neutral theme has no logo. The hues for OK, warnings and errors MUST be the same in every theme;
  a dark theme MAY use lighter tints of them so they read on its background (decided 2026-12-09,
  replacing "fixed colours in every theme").
- **FR-038c**: Every screen MUST match its design board in [docs/design-canvas](../../design-canvas/README.md),
  with the menus of [navigation layout C](../../design-canvas/shared/Navigation.dc.html) and the later decisions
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
  - a page that needs an account, opened by someone not signed in, has no page of its own: it
    sends them straight to `/sign-in`, which brings them back to it (decided by Martin 2026-12-15;
    it replaces the "Sign in first" page).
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
  Backups is T195. Decided Q12: sign-in setup stays deployment-managed; Admin MUST show readiness and safe setup guidance, not editable provider credentials. The BGG token stays in Key Vault.
- **FR-050a**: Provider configuration MUST stay deployment-managed; Admin exposes readiness/guidance without credentials. The assistant page MUST give generic MCP guidance plus walkthroughs only for acceptance-tested clients, concise examples and an expandable/searchable catalogue generated from authorised registered tool contracts. Development sign-in is test substitution, not a second production option; feature 002 supplies the latter.

- **FR-051** (design: [board 25](../../design-canvas/hosts/core/AdminTheme.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Decided 2026-12-09.) The System admin area MUST have a Theme page (`/admin/theme`) where the club's
  theme is chosen (FR-038), with its API operations (`GET /api/club/themes`, `PUT /api/club/theme`)
  and its MCP tool (`set_club_theme`; `get_club_themes` reads the themes to choose from). The page,
  the operations and the tools are built, the page at `/admin/theme` and the operations and tools
  for system admins only (T192). The contrast check shown on the
  page MUST be removed (decided 2026-12-10); the automated contrast test stays.
- **FR-051b**: Theme selection MUST preview the current page and shared layout only in the current browser until Save applies club-wide; Cancel reverts. Error feedback for email configuration MUST be actionable and field-specific where possible, based on structured adapter categories without raw credentials/exceptions. Phone layouts require the same content/actions and shared theme roles.

- **FR-051a** (design: [board 26](../../design-canvas/notifications/core/AdminEmail.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Decided 2026-12-09.) The System admin area MUST have an Email setup page where the
  club sets its own mail account (SMTP) in the app: the server, port, from address, user name and
  password, and whether email is on. Email MUST be off by default, and nobody gets any email until
  it is set up and switched on. The page MUST offer a test send. Each MUST have its API operation
  (`GET` and `PUT /api/club/email`, `POST /api/club/email/test`) and its MCP tool
  (`get_email_setup`, `set_email_setup`, `send_test_email`). The page, the operations and the tools
  are built, the page at `/admin/email` and the operations and tools for system admins only (T192).
- **FR-052** (design: [board 27](../../design-canvas/membership/core/AdminImport.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Slice 1; decided 2026-12-10, NM-26.) Import (`/admin/import`; tool `import_club_history`) MUST load the club's history from the club import file
  (contracts/club-import.md), for example the SSBG sheet as built by `tools/club-import`. The
  build-time import (`Build.ps1`, the seed) and the Import page MUST use the same import. Built
  (T193): the page checks the file first (what it will add) and then imports; operation
  `POST /api/import` (`?dryRun=`) with `GET /api/import/last`, tools `import_club_data` and
  `get_last_club_import`. Decided Q10: `import_club_history` is canonical; `import_club_data` remains a temporary deprecated alias to the same use case, pending an explicit future removal decision. Access is settled: only a system admin,
  whether or not they are also an organiser, may import (approved 2026-12-11, NM-38).
- **FR-052a**: History import MUST add missing data, preserve existing values and club settings, report conflicts, and never establish sign-in ownership/account roles. It MUST make no anonymity claim and return grouped errors/warnings identifying affected records/sections. Errors block import; warnings explain skipped/preserved data. Canonical `import_club_history` and its temporary old alias invoke the same use case; normal identity/claim rules apply.

- **FR-053** (design: [board 28](../../design-canvas/membership/core/AdminExport.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Slice 1; decided 2026-12-10, NM-26.) Export (`/admin/export`; tool `export_club_data`) MUST give the whole
  club's data as one JSON file in the same shape as the club import file (decided 2026-12-10). It
  is separate from the per-night exports of FR-030, which stay. Built (T194): `GET /api/admin/export`
  (what the file holds) and `GET /api/admin/export/club.json` (the file, named after the club and
  the date); each download is audited. Only a system admin may export, whether or not they are
  also an organiser (approved 2026-12-11, NM-38). The whole-club requirement includes games not
  on BGG and their references; the BGG-only import-file shape needs extending to preserve them.
  That is a delivery gap, not an undecided permission to omit them.
- **FR-053a**: Portable JSON MUST include custom and BGG games and their current/historical references, schedule/strategy/capacity/phase overrides, member profiles, notification addresses and preferences. It MUST exclude sign-in bindings, push subscriptions and secrets. Imported addresses require confirmation. Existing deployments/settings are not overwritten by history import. Preview counts and included/excluded summary MUST derive from the exact document downloaded, named `<club>-YYYY-MM-DD-HHmmssZ.json` in UTC with an explicit format version and older-file compatibility. Backup restoration is a different contract.

- **FR-054** (design: [board 29](../../design-canvas/membership/core/AdminBackups.dc.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Slice 1; decided 2026-12-10, NM-26.) Backup (`/admin/backups`; tools `list_backups`, `take_backup`,
  `restore_backup`) MUST let the person see the backups, take one now and restore one. Backups
  MUST be stored in blob storage, and a scheduled worker MUST take them into the blob container. A
  restore MUST be confirmed by typing the club's name and MUST take a backup automatically first
  (decided 2026-12-10). How often backups are taken and how long they are kept MUST be a setting
  the system admin chooses on the Backups page, with its API operation and MCP tool (decided
  2026-12-10, NM-26). Decided Q04: a new club defaults to weekly Tuesday at 03:00 in its configured time zone, retained for 30 days. Frequency, day, local time and retention remain configurable. Q14: Restore stays clickable and gives inline feedback for a wrong/empty name; the server independently requires an exact match.
- **FR-054b**: Backups/recovery MUST cover all application-owned data/files, including accounts/bindings, subscriptions, durable message/outbox/inbox state and audit, plus a tested recovery procedure for Key Vault, authentication, keys and storage dependencies. Secrets remain in approved stores. Before restoration take a recoverable backup; show maintenance and block normal use/writes through restore/readiness verification. Return a system-admin completion report; do not automatically broadcast to members. Restore failure MUST retain a recoverable pre-restore state and actionable admin status. An organiser can explicitly message members afterwards.

- **FR-054a** (design: [board 30](../../design-canvas/membership/core/AdminSystemAdmins.html), approved 2026-12-10: "all approved"; its [TBD]s are open, plan NM-38): (Decided 2026-12-10, NM-24.) The System admin area MUST have a "System admins" page
  (`/admin/people`) where a system admin picks from the club's members who have an account and adds
  or removes a system admin, with its API operations (`GET /api/admin/system-admins`, `PUT` and
  `DELETE /api/admin/system-admins/{personId}`) and its MCP tools (`list_system_admins`,
  `add_system_admin`, `remove_system_admin`). A caller who is not a system admin MUST be refused
  with 403 `not-system-admin`. There MUST always be at least one system admin: removing the last is
  refused with 409 `system-admins-last`. Built (T227). The role lives in Membership,
  and every change MUST be audited. Decided Q19/Q20: adding and removing require explicit confirmation identifying the affected person. Self-removal is allowed only if another system admin remains, enforced atomically under concurrency; Admin access ends immediately and the caller returns to normal home.

  R02 phone/desktop visuals approved 14 December 2026 show readable account cards, named add/remove confirmations and a disabled last-admin Remove with an explanation. Visual approval does not establish code delivery or acceptance.

**Navigation** (decided 2026-12-10; layout C approved the same day)

- **FR-055** (design: [navigation layout C](../../design-canvas/shared/Navigation.dc.html)): Navigation MUST serve members, organisers and system admins; organisers and system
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
  `docs/design-canvas/shared/Navigation.dc.html`; docs/archive/design.md, Information architecture):
  - a short header: Nights; Organise, for organisers only; Admin, for system admins only; the
    person's name as a Me menu (My account, Sign out); the header stays within the page width and
    its items never wrap or overflow (decided 2026-12-11);
  - a footer on every page with the "Powered by BGG" logo and a link to the GameKnights repository
    (decided 2026-12-11);
  - a side menu inside Organise: Dashboard, Nights and series, Build tables, Members, Policies, Club
    settings, Audit trail; and inside Admin: Theme, Email, Import, Export, Backups, System admins (on a phone an "Admin page" selector, FR-055h);
  - on a phone, at most three bottom tabs (Nights, Organise, Me), with Admin under Me for system
    admins;
  - Organise and Admin items MUST be hidden, not disabled, for people without the role.
- **FR-055e**: Sign-out MUST clear account and remembered club access and revoke the current browser's subscription only, returning to public welcome. Other browsers remain enabled. Switching person on a shared browser MUST end previous-person delivery. Public phone tabs stay hidden until club-link access/sign-in; afterwards only authorised destinations appear. Welcome has no separate banner in Slice 1. Public names use first names, adding surname initials only on collision.

- **FR-055a** (design: [navigation layout C](../../design-canvas/shared/Navigation.dc.html)): (Decided 2026-12-10.) Nothing about the club link MUST be stored on the
  account. A deployment has one club, so for a signed-in member the app MUST resolve the club's
  current link itself, and Nights opens the club's nights (`/n/{link}`, with the current night first,
  FR-055b), whether or not the person has used the link before.
- **FR-055c** (design: [board 1](../../design-canvas/game-nights/core/NightPage.dc.html) with layout C's header): (Decided 2026-12-10.) The night's page MUST
  have layout C's header and the board's body as drawn, with: one phase pill per phase from the
  night's timeline, showing its close date and time or "until an organiser closes it" (once closed,
  the host call's pill reads "Host call closed", decided 2026-12-11); with no
  capacity set, "{n} coming" and no bar; the club link with a Copy button in the footer in place of a
  fixed bit.ly link; the games search (complexity band, host, BGG mechanism) beside the people
  search; published tables on the board 4 page, linked from the night once published; "Join the
  club" and sign-in only in layout C's header and Me menu; no "Game nights" list above the night;
  the help note at the end; one line in the hero for each state (voting closed, with late sign-up
  and no ballot; tables published; cancelled or moved). The layout follows
  [board 1c](../../design-canvas/game-nights/core/NightPageLayout.dc.html) (approved 2026-12-16): "I'm coming"
  (or "You're coming ✓") in the hero; on a phone a Games / Who's coming switch with Games first, remembered per
  browser, compact game rows with 1st/2nd/3rd buttons and the voters' names on expansion, filters in a bottom
  sheet (hidden under 8 games), one-line people rows that expand to picks and Edit, and a one-line picks bar
  that expands on tap; on desktop the games and the Who's coming table side by side. The help is one line with
  a link to How this night works and never asks a phone user to hover.
- **FR-055d** (design: [board 17](../../design-canvas/game-nights/core/NightsList.dc.html)): (Decided 2026-12-10.) The nights list MUST list every scheduled
  night, tagged "Open now" or "Next night"; an unopened night opens the night's page with "Not open
  yet — opens {when}" and no actions. "Join the club" (the name step) MUST show first, only to a browser
  with no name, as one name field ([board 17d](../../design-canvas/game-nights/core/JoinName.dc.html), approved 2026-12-16,
  T314): from 2 letters it suggests up to 5 club names from the server (`suggest_names`), each with when they last
  came, with "I'm new: join as …" always last; picking a name asks to confirm; an exact existing name MUST NOT be
  added again (names stay unique) and the person is asked to pick it or tell themselves apart. The nights view
  MUST NOT send the full list of known names. Each night MUST show its phase, its close time and "you're
  hosting"; the nights view's operation and MCP tool return the same fields. Phone tabs as drawn. Each open
  night MUST also offer "I'm coming" ([board 17c](../../design-canvas/game-nights/core/NightsListComing.dc.html),
  approved 2026-12-16, T313): one tap signs the person up (the name step first for a browser with no name), then
  "You're coming ✓" and "Pick your games →", with Undo; a night not open shows no button, one at its places limit
  "Full"; after Voting closes it signs up a latecomer with no ballot. The card shows no hosting actions. The nights view already returns whether the
  person is coming (`list_upcoming_nights`).
- **FR-055g** (design: [board S2](../../design-canvas/shared/CompactList.dc.html)): (Decided 2026-12-16.) Every
  long list (Audit trail, Collection, Past nights, Nights and series; Members per FR-042) MUST show a search over
  every item, filter chips, a count of shown and total, one summary row per item that expands in place, and
  "Show more" adding 25 on a phone and 50 on desktop; search, filters and paging MUST run on the server, and the
  list's API operation and MCP tool MUST take the same search, filter and page parameters. Audit trail filters:
  All, Nights, Members, Settings.
- **FR-055h** (design: [board S3](../../design-canvas/shared/OrganiserPhone.dc.html)): (Decided 2026-12-16.) On a
  phone: the Dashboard MUST open on the current night's next action (Build tables, Close voting or Publish) with
  "Copy reminder for WhatsApp" beside it, the rest below; the Admin side menu MUST be an "Admin page" selector
  that opens the chosen page; Stats MUST draw only the active tab, its first panel open and the rest collapsed.
  Desktop is unchanged. Layout only (the Build tables frame of board S3 is not approved).
- **FR-055f** (design: [board S1](../../design-canvas/shared/SaveBar.dc.html)): (Decided 2026-12-16.) Every
  form saved by a button (Policies, Club settings, My account, Notifications, Admin Theme, Email and Backups,
  Series) MUST use one shared save bar in place of its own Save buttons: hidden until something
  changes, then "{n} unsaved changes" with Cancel and "Save {thing}" (for example "Save policies"), sticky at the bottom of the form and never covering
  the focused field; each changed setting marked "Changed"; one Save for everything changed on the page,
  using the page's existing operations; "Saved ✓" on success; when a part fails, the parts that saved stop counting as changed and the bar stays with the failed parts, their reason and their values kept;
  Cancel restores the saved values; leaving with unsaved changes asks to save, leave or stay. Actions that
  save at once are unchanged. A changed notifications email still needs confirming (FR-027b).
- **FR-055b** (design: [navigation layout C](../../design-canvas/shared/Navigation.dc.html), [board 1](../../design-canvas/game-nights/core/NightPage.dc.html)): (Decided 2026-12-10, like the sheet.) The default view MUST be the current night:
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
  (decided 2026-12-10, NM-25). Q02 settles default channels: email and browser for every reminder, subject to eligible contact/device and per-kind/channel preferences. Timer/channels are mode settings frozen for each night; manual closes produce no reminders.

- **FR-062**: Guidance MUST begin with attendance (completed when already joined), with subsequent steps/text contributed by the selected extensions and captured night settings. Hide technical source tags from users. Night page `/n/{link}/nights/{nightId}/how` uses existing stable identity/access; club default guide remains `/how-it-works`. Derive close times from actual settings; manual closes say “until an organiser closes it”. Boards still need visual approval.

- **FR-056a**: Name-only participants MUST be able to select their eligible existing name through the club link, then explicitly enable this browser with unsubscribe. Repeat independently on phone/desktop without pairing or an account. Notify every enabled subscription for applicable night kinds, respecting per-kind/channel preferences; a subscription grants no new access or account identity. Device revocation/expired endpoint handling and private contact status MUST be consistent across clients. MCP still requires an account; browser permission/subscription is a documented device-only parity exemption.

**Audit and privacy**

- **FR-031**: Every change through the club link, every proxy action and every organiser override,
  phase change and settings change MUST be recorded with actor, channel and time.
- **FR-031a**: Audit MUST use readable labels with actor/time/subject/origin (screen/API/MCP), expandable relevant before/after facts captured at change time and sensitive-value redaction. Keep-apart entries have generic list labels; only authorised organisers can expand pair names. The same restrictions apply to API/MCP and any audit export. Public seating reasons never disclose pairs.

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
  organiser pastes. Q03/Q37 approve accountless multi-browser opt-in through the current eligible name-only identity, respecting channel preferences (FR-056a).
- BGG data is fetched through a cached, throttled lookup; each deployment has its own BGG access.
- SSBG has two organisers with equal rights; the first comes from the one-time setup link.
- The sheet stays available, read-only after the switch, as a fallback.
