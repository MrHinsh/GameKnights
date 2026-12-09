# Feature Specification: First Slice — Run the Weekly Game Night Without the Sheet

**Feature Branch**: `001-first-slice`

**Created**: 2026-12-07

**Status**: Draft

**Input**: User description: "First slice of the Board Game Night App, as defined in docs/design.md
under 'Product goal and first release' → 'First slice (proposed)': open link (register and vote
without an account), invite link and email-code sign-in; game nights from one or more series and one-off nights; nominate with BGG
lookup; rank games; organiser chooses Borda or STV scoring; organiser screen with vote scores, the
unseated list, manual drag-and-drop seating and publish; a read-only tables link for WhatsApp; email
reminders and a ready-to-paste WhatsApp reminder carrying the open link; CSV and printable export of
registrations and tables."

**Source of requirements**: `docs/design.md` (primary). Where this spec and the design doc differ,
the design doc wins and this spec is corrected.

**Goal**: SSBG runs its whole weekly cycle (nominate, vote, seat, publish) in the app, beside the
sheet, so the sheet can later be retired. Every stage, scoring, seating and allocator choice in
docs/design.md is a policy chosen per game night from settings, never a fixed code path. This
slice builds the seams for every extension point and the options Democracy needs (volunteer hosts,
host picks, ranked choice, Borda and STV, allocator with organiser review, greedy and manual
allocators); Sortition's options, curated offering and the reserve list are feature 002 and show
as unavailable until then.

## Clarifications

### Session 2026-12-07

- Q: Should a host run at most one game on a night, even if two of their nominations score well
  enough? → A: Yes. A host runs at most one game; their preferred game wins a tie between their
  own nominations.
- Q: Under Borda, should a game marked OK score 0.5 points? → A: Only games explicitly ticked OK
  score 0.5; unmarked games score 0. Beyond the ballot, the backup is the person's want-to-play
  list, and the organiser has the final say.
- Q: How are two people with the same name told apart on the open link? → A: A new name that
  matches an existing one must add an initial or nickname; the name list shows these.
- Q: Under STV, how many votes does a game need to run? → A: Each game's own minimum player
  count (the host's minimum, or BGG's if the host set none).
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

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Register and vote from one link, no account (Priority: P1)

A participant taps the game night's open link in WhatsApp, picks their name from the list of
returning name-only members (or types a new one), registers, and ranks their top 3 offered games,
marking others OK or no. They can come back through the same link to change their votes or
withdraw until voting closes.

**Why this priority**: This is the organiser's first condition and principle I. If taking part is
slower than typing a name into the sheet, members will not move and nothing else matters.

**Independent Test**: With a game night open and some games offered, a tester with no account opens
the open link on a phone, registers and ranks three games, and the organiser sees the registration
and votes.

**Acceptance Scenarios**:

1. **Given** an open game night and its open link, **When** a person with no account opens the link,
   enters a name and registers, **Then** they appear on the registration list with no further step.
2. **Given** a name-only member who registered last week, **When** they open this week's link,
   **Then** they can pick their name from a list instead of retyping it.
3. **Given** a registered participant, **When** they rank up to 3 offered games and mark others OK
   or no, **Then** their ballot is saved; games left unmarked are neither OK nor no.
4. **Given** voting is open, **When** anyone with the open link changes the votes or registration of
   a name-only participant, **Then** the change is saved and recorded in the audit trail with the
   channel "open link".
5. **Given** a participant who has an account, **When** someone uses the open link to change that
   participant's registration or votes, **Then** the change is refused.
6. **Given** voting has closed, **When** anyone tries to change a vote through the open link,
   **Then** the change is refused with a message that voting has closed.

---

### User Story 2 - Organiser seats everyone and publishes tables (Priority: P1)

After voting closes, the organiser opens the organiser screen on a laptop, sees each game's vote
score under the club's chosen scoring method (Borda or STV), the games that run, and the list of
participants not yet seated. They drag participants onto tables (with button alternatives),
preview, and publish. Everyone gets a "tables published" message and a read-only tables link the
organiser pastes into WhatsApp.

**Why this priority**: Seating by hand from vote columns and comments is the organiser's main pain
and the vision's core promise (minutes, not an evening). With story 1 it completes the weekly cycle.

**Independent Test**: With a game night holding registrations and votes, an organiser scores the
votes, seats every participant by hand, publishes, and a member opens the tables link without
signing in.

**Acceptance Scenarios**:

1. **Given** voting has closed, **When** the organiser opens the organiser screen, **Then** they see
   each offered game's score under the club's scoring method and which games run.
2. **Given** the club uses Borda with default weights, **When** votes are scored, **Then** 1st, 2nd
   and 3rd choices score 3, 2 and 1, a game ticked OK scores 0.5 and an unmarked game scores 0,
   matching the sheet.
3. **Given** the club uses STV, **When** votes are scored, **Then** games that reach their quota (their own minimum player count) run,
   surpluses transfer, and the weakest game is dropped and its ballots transfer, in rounds.
4. **Given** participants not yet seated, **When** the organiser places them on tables, **Then** each
   is removed from the unseated list, each host sits at their own game, and no table exceeds its
   maximum players.
5. **Given** a table below its minimum or anyone unseated, **When** the organiser publishes,
   **Then** they are warned but may still publish.
6. **Given** draft tables, **When** the organiser has not clicked "Publish", **Then** no member sees
   the tables or gets a message; **When** they click "Publish", **Then** messages go out at once.
7. **Given** published tables, **When** the organiser changes seats, **Then** the changes stay a
   draft until they click "Publish" again, which notifies only people whose seat changed.
8. **Given** published tables, **When** a person opens the read-only tables link without signing
   in, **Then** they see each table's game and players by first name only.

---

### User Story 3 - Host nominates games with BGG lookup (Priority: P1)

During the host call, a member with an account offers to host and nominates up to 3 games, found by
name or BGG link, and marks one as preferred. The game night page lists the offered games with
their BGG details and who has ranked each, and at what position.

**Why this priority**: Without offered games there is nothing to vote on; the cycle cannot run.

**Independent Test**: A signed-in member nominates three games by searching BGG; they appear on the
game night page with image, player count, playing time and weight.

**Acceptance Scenarios**:

1. **Given** the host call is open, **When** a signed-in member searches a game by name or pastes a
   BGG link, **Then** they can nominate it and it shows with image, players (and best count),
   playing time, weight, BGG rating and a link to its BGG page, and its BGG mechanisms and
   description on hover or focus.
2. **Given** a host has 3 nominations, **When** they try to nominate a fourth, **Then** it is
   refused (limit is a club setting, default 3).
3. **Given** a host with several nominations, **When** games are chosen, **Then** the host runs at
   most one game, and their preferred game wins a tie between their own nominations.
4. **Given** a host withdraws a nomination before voting closes, **When** votes are scored,
   **Then** votes on the withdrawn game move to each voter's next choice.
5. **Given** a game whose playing time plus the teach allowance runs past the venue's closing time,
   **When** it is nominated, **Then** the host is warned but may proceed.
6. **Given** a person using only the open link, **When** they try to nominate, **Then** they are
   asked to sign in.

---

### User Story 4 - Sign in and join the club (Priority: P2)

A new member opens the invite link, signs in with a one-time code sent to their email (or Google or
Microsoft), and joins the club. An organiser can merge a name-only member into an account.

**Why this priority**: Hosts and organisers need accounts, but members can take part without one,
so this follows the open-link stories.

**Independent Test**: A tester opens the invite link, receives an email code, signs in and joins;
no password is ever asked for.

**Acceptance Scenarios**:

1. **Given** an invite link, **When** a person signs in with an emailed one-time code, **Then** they
   become a member without creating a password.
2. **Given** a name-only member who later makes an account, **When** an organiser merges the two,
   **Then** past registrations and votes belong to the account.
3. **Given** an organiser, **When** they replace or close the open link, **Then** the old link stops
   working, or only signed-in members can make changes.

---

### User Story 5 - Reminders that carry the link (Priority: P2)

Account holders get emails at each phase ("nominations open", "voting open", "voting closes soon",
"tables published", "your seat changed"). The organiser copies a ready-made WhatsApp reminder that
carries the open link, the only reminder name-only members get.

**Why this priority**: Many members forget to sign up; reminders drive participation, which the
leading measures track.

**Independent Test**: With a game night in voting, an account holder receives "voting closes soon"
by email with a one-click link, and the organiser copies a reminder containing the open link.

**Acceptance Scenarios**:

1. **Given** a phase opens or is about to close, **When** an account holder has email on,
   **Then** they receive the message with a link straight to the relevant screen.
2. **Given** the organiser screen, **When** the organiser copies the WhatsApp reminder, **Then** it
   states what is due and when, and contains the open link.
3. **Given** a member who turned a message type off, **When** that message is due, **Then** they do
   not receive it.

---

### User Story 6 - Game night series and one-off nights on the sheet's cycle (Priority: P2)

The organiser sets up the club's defaults once (default venue, closing time, tables, time zone,
default selection mode) and one or more series, each with its own recurrence, venue and selection
mode (SSBG: Monday with Democracy, Thursday with another mode), and can add one-off nights. Each
series' next night opens on time and its mode's phases run on time; the organiser can close a phase
early, extend it or reopen it before publishing.

**Why this priority**: The cycle must run each week without manual set-up, but a single night can
be created by hand for the first test weeks.

**Independent Test**: With a weekly Monday series and a weekly Thursday series using different
settings, each series' next night is created with its own settings snapshot, and phases open and
close at the configured times, including across the clocks changing.

**Acceptance Scenarios**:

1. **Given** a weekly series, **When** the current night closes, **Then** the next one opens and the
   club page shows one night per series to act on, plus any one-off nights.
2. **Given** phase deadlines, **When** a deadline passes, **Then** the phase closes within a minute,
   and running the check twice changes nothing more.
3. **Given** a game night, **When** the organiser skips, cancels or moves the date, **Then**
   registered members are notified.
4. **Given** registrations reach capacity, **When** another person registers, **Then** they are told
   the night is full (the reserve list arrives in feature 002).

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

- Two people with the same name use the open link: a new name that matches an existing member's
  name is refused until the person adds an initial or nickname, and the name list shows it.
- A host's game is not chosen: the host is seated by their own votes like any participant.
- Two hosts nominate the same game: both run if votes support two tables; otherwise the host whose
  other nomination scored higher runs that one.
- A participant registers but never votes: they appear in the unseated list for the organiser to
  place (rule-based ranking for non-voters arrives with the allocator in feature 002).
- BGG is slow or unavailable: nominating from games already looked up still works, and the host is
  told to retry a new search.
- An organiser changes a registration, vote or seat after a deadline or after publishing: allowed
  and audited (principle III).
- The open link leaks: the organiser replaces it; the old link stops working at once.
- Too few nominations for the expected numbers: the organiser is alerted while the host call is open.
- More hosts than tables (SSBG often has 13 hosts for 10 tables): only as many games run as there
  are tables; hosts whose game doesn't run are seated by their own votes.
- A host never opens the vote screen: their default picks (their own nominations) stand.
- Filters that match no game: the list says so and offers to clear them.
- Fewer than two organisers: the club cannot remove its second-to-last organiser.

## Requirements *(mandatory)*

### Functional Requirements

**Open link and identity**

- **FR-001**: Each game night MUST have one open link that lets anyone register a name, rank games,
  withdraw, and change the entries of name-only members, without an account.
- **FR-001a**: A new name that matches an existing member's name MUST be refused until an initial
  or nickname makes it unique; the name list MUST show names in that form.
- **FR-002**: Registering through the open link MUST take no more steps than typing a name into the
  sheet: open link, enter or pick a name, register.
- **FR-003**: Entries of members who have an account MUST be changeable only by that member signed
  in, or by an organiser.
- **FR-004**: Organisers MUST be able to replace or close the open link.
- **FR-005**: Members MUST be able to sign in with a one-time email code, Google or Microsoft; the
  system MUST NOT store passwords.
- **FR-006**: Organisers MUST be able to share an invite link, add a name-only member, register and
  vote for them by proxy (marked and logged), and merge a name-only member into an account.
- **FR-007**: The system MUST store for a name-only member only their name, and for an account
  holder only name and email.

**Game night and phases**

- **FR-008**: Organisers MUST be able to set up the club's defaults (default venue, closing time,
  capacity, tables, time zone, default selection mode and its settings), any number of game night
  series (each a recurrence with its own venue, times, tables and selection mode, defaulting from
  the club), and one-off game nights.
- **FR-009**: The system MUST open each series' next game night automatically and run the phases its
  selection mode's stages contribute (for Democracy: host call, voting) on configured deadlines in
  the club's time zone.
- **FR-010**: Organisers MUST be able to close a phase early, extend it, or reopen it before tables
  are published, and to skip, cancel or move a date.
- **FR-011**: Registrations beyond capacity MUST be refused with a clear message in this slice.

**Nominations**

- **FR-012**: Signed-in members MUST be able to nominate up to N games (club setting, default 3)
  during the host call, found by name or BGG link, and mark one as preferred.
- **FR-013**: Each offered game MUST show image, player count and best count, playing time, weight
  and BGG rating, and link to its BGG page, from cached BGG data. Its BGG mechanisms and description
  MUST show on hover and on keyboard focus, and on a phone from a tap.
- **FR-014**: The system MUST warn, not block, when a game's playing time plus the teach allowance
  passes the venue's closing time.
- **FR-015**: Hosts MUST be able to withdraw or swap nominations until voting closes; votes on a
  withdrawn game MUST move to each voter's next choice.

**Voting and scoring**

- **FR-016**: Participants MUST be able to rank up to K offered games (club setting, default 3,
  minimum 1) and mark others OK or no; games left unmarked are neither; ranking MUST work by drag
  and by buttons.
- **FR-016a**: A host's picks MUST default to their own nominations, preferred game first, until the
  host changes them; they count as the host's ballot in scoring, and the game night page MUST show
  them as defaults.
- **FR-017**: Participants MUST be able to change votes until voting closes.
- **FR-018**: The game night page MUST show everyone registered and each person's ranked picks (1st, 2nd,
  3rd), first names only, and, for each offered game, its host and who ranked it and at what position,
  updating live. The viewer's own row MUST come first, the list MUST be searchable by name or game,
  and hosts MUST be marked as hosting.
- **FR-018a**: On the game night page and the vote screen, people MUST be able to search the offered
  games by game, host or player; filter them by complexity band, host and BGG mechanism, choosing
  several in each (a game matches any choice within a filter and every filter used); and sort them by
  most wanted, by host or by name. The list MUST say how many games are shown.
- **FR-019**: The organiser MUST be able to choose Borda (default weights 3, 2, 1, 0.5 for a game
  explicitly ticked OK, and 0 for an unmarked game) or STV as the club's scoring method. Under STV
  a game's quota is its own minimum player count (the host's minimum, or BGG's if none is set).
- **FR-020**: Scoring MUST give the same result whatever order ballots arrive in.
- **FR-021**: Selection MUST decide the games that run from the scores, at most one game per host,
  no more games than the game night has tables, and only games that can reach their minimum players. When two of a host's nominations both
  qualify, only the host's preferred one runs; if neither is preferred, the higher-scoring one runs.

**Seating and publishing**

- **FR-022**: The organiser screen MUST show vote scores, the games that run, and the unseated list.
- **FR-023**: The organiser MUST be able to seat participants by drag and drop and by buttons; each
  host MUST be seated at their own game; no table may exceed its maximum.
- **FR-024**: Tables MUST stay a draft, unseen by members, until the organiser explicitly clicks
  "Publish"; the organiser MUST be able to preview what each member will see first. Notifications
  go out on the click. Changes after publishing MUST stay a draft until "Publish" is clicked again,
  which notifies only people whose seat changed. There is no timed undo.
- **FR-025**: Publishing MUST warn about unseated participants and tables below minimum, without
  blocking.
- **FR-026**: Published tables MUST be available through a signed, expiring, read-only link that
  shows first names only and needs no sign-in.
- **FR-027**: Organisers MUST be able to change any registration, vote result, host or seat at any
  time, including after deadlines and publishing.

**Reminders and export**

- **FR-028**: Account holders MUST receive email for nominations open, voting open, voting closes
  soon, tables published and seat changed, each with a direct link; members MUST be able to turn
  message types off.
- **FR-029**: The organiser screen MUST offer a ready-to-paste WhatsApp reminder that carries the
  open link and the next deadline.
- **FR-030**: Organisers MUST be able to export registrations (with votes) and tables as CSV and as a
  printable list.

**Deployment and first-run setup**

- **FR-034**: One command MUST create the Azure environment and deploy the app, prompting only for
  Azure settings (subscription, region, deployment name, environment, optional custom domain); the
  answers MUST be saved so a re-run prompts for nothing.
- **FR-035**: A first deploy MUST print a one-time setup link; whoever opens it signs in, becomes the
  first organiser and enters the club's details in the app; the link MUST then stop working.
- **FR-036**: Club settings (name, default venue, time zone, game night series, BGG token and all others) MUST be
  entered and changed in the app, never at deploy time; the BGG token MUST be stored encrypted.
- **FR-039**: Each series and each game night MUST be able to use any selection mode (a preset or a
  combination of the four stage options) and its own stage settings, defaulting from the club; a
  game night's mode and settings MUST be snapshotted when it opens, and later changes apply from the
  next night. Options not yet built MUST be listed as unavailable.
- **FR-040**: Every extension point in docs/design.md (host selection, game offering, participant
  choice, vote scoring, seating, host suggestions, ranking algorithms, table analyses, table
  allocators) MUST be a policy chosen by name from the game night's settings snapshot; no option may
  be selected by a fixed code path.
- **FR-041**: For each game night the organiser MUST be able to run any available table allocator on
  the night's seating snapshot, compare the proposed plans with the table analyses, pick one, adjust
  it and publish.
- **FR-037**: A host MUST be able to set a nomination's minimum and maximum players, defaulting to BGG's
  range, and add expansions from BGG's expansion list or as free text. The game night page and seating
  MUST show the expansions with the game and use the host's player range.
- **FR-038**: Every page MUST use the shared layout and take its colours, fonts and logo from the club's
  theme (docs/design.md, Layout and club theme). The first slice ships a neutral theme and an SSBG
  theme; an organiser MUST be able to choose between them in the app, and a club that hasn't chosen
  gets the neutral theme. Both MUST meet FR-033's contrast rules.

**Audit and privacy**

- **FR-031**: Every change through the open link, every proxy action and every organiser override,
  phase change and settings change MUST be recorded with actor, channel and time.
- **FR-032**: Votes are open, as on the sign-up sheet: anyone with the open link sees every participant's
  picks. Through the open link anyone can register under any name and change the picks of any person
  without an account. They can never change anything belonging to an account holder.
- **FR-033**: Every screen MUST meet WCAG 2.2 AA, and every drag action MUST have a button
  alternative.

### Key Entities

- **Club**: the one club this deployment serves; its defaults: default venue, closing time, time
  zone, average table size, default selection mode and stage settings.
- **Member**: a person in the club, either name-only (name) or with an account (name, email); role
  member or organiser.
- **Selection mode**: a preset or a combination of the four stage options, with each option's
  settings; set as a club default, per series and per game night.
- **Game night series**: a recurrence game nights are created from; a club can have several, each
  with its own venue, times, tables and selection mode.
- **Game night**: one dated occurrence, from a series or one-off, with its venue, closing time,
  capacity, tables, open link, phases and settings snapshot (selection mode and stage settings).
- **Phase**: a timed part of selection contributed by the night's stage options (for Democracy: host
  call and voting), with open and close times.
- **Registration**: a member's place on a game night.
- **Game**: a BGG game with cached details, its mechanisms and description included.
- **Nomination**: a game a host offers to bring, with whose copy, preferred flag, player limits.
- **Ballot**: a participant's ranked games and OK/no marks for one game night.
- **Table and Seat**: seats for one game that runs, each held by one player.
- **Audit entry**: who did what, when, through which channel.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A first-time participant with no account registers and votes from the open link in
  under 60 seconds on a phone.
- **SC-002**: The organiser publishes tables for about 50 participants in under 20 minutes, against
  their self-timed baseline on the sheet.
- **SC-003**: During the parallel run, at least 80% of participants register and vote in the app for
  two consecutive weeks.
- **SC-004**: Every week of the parallel run completes nominate → vote → seat → publish with no
  sheet fallback needed.
- **SC-005**: Borda results on past sheet weeks match the sheet's Vote Stats tab exactly.
- **SC-006**: 100% of open-link changes, proxy actions and organiser overrides appear in the audit
  trail.
- **SC-007**: Members rate the app at least as easy as the sheet in the monthly three-question poll.

## Assumptions

- Defaults follow the sheet: Tuesday host call, Wednesday voting, Thursday seating, Monday 19:00–23:00
  night; all deadlines are club settings.
- Selection mode is chosen per series and per game night (FR-039). This slice builds the options
  Democracy uses; Sortition's options (raffle hosts, self-claim seats) and curated offering arrive in
  feature 002 behind the same seams.
- When a participant's ranked and OK games don't run, the backup is their want-to-play list
  (arrives with the library in a later feature); in this slice the organiser seats them by hand.
- No reserve list, swaps between players, check-in, guests, push notifications, library, requests,
  ranking algorithms or hover-card ratings in this slice. The hover in this slice shows only BGG's
  mechanisms and description; members' ratings, notes and predicted scores come with the full hover
  card in a later release.
- Email is the only automatic channel; WhatsApp is reached only by text the organiser pastes.
- BGG data is fetched through a cached, throttled lookup; each deployment has its own BGG access.
- SSBG has two organisers with equal rights; the first comes from the one-time setup link.
- The sheet stays available, read-only after the switch, as a fallback.
