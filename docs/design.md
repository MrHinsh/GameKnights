# Board Game Night App — Design

Dec 7, 2026 · @Martin Hinshelwood

## Purpose and scope

A web app that runs a board game club's game nights from end to end: people join a club, the club schedules one-off or recurring game nights, and a selection mode collects hosts, games and votes, then seats everyone at tables.

It is built for one club, South Side Board Games (SSBG) in Glasgow, about 50 people a week. It is open source: any club can deploy its own copy from the code, and each deployment serves exactly one club.

In scope:

- Web and phone: one responsive app that installs on phones, with native iOS and Android apps later
- A customisable club page with the club's image, details, links and upcoming game nights
- People and the club, with roles (member, organiser), and profiles showing each member's BGG and Board Game Arena (BGA) usernames to other members
- Game nights, one-off and recurring, with an optional capacity limit, reserves and cancellations
- Selection modes built from four configurable stages, with two presets: Democracy and Sortition
- Games from members' BoardGameGeek (BGG) collections or collections built in the app, with BGG details shown; linking BGG is optional
- A club library: every game in members' collections, with who owns it
- Game requests: participants ask for a game from the library (or BGG) to be brought to a game night
- For sale: members list games they want to sell, with a link to their BGG marketplace listings where they have a BGG username; buyers and sellers deal directly
- Host suggestions when offering games: requests, most popular, shelf of shame and more
- A hover card per game: BGG summary plus each participant's rating and notes
- Offered games ranked for each participant by an algorithm they pick
- Table building and table analyses, with organiser override
- Play history: who played which game with whom, at which game night
- Notifications at each phase

Out of scope for the first release: payments, venue booking, play logging back to BGG.

## Principles

Ratified Dec 7, 2026. Every design decision must follow these five. Changing one needs the organisers' agreement and a new ratification date. "The sheet" means the shared Google Sheet the club uses today: each week members type their name to register, add games they will bring, and vote, and an organiser arranges the tables by hand.

1. **No harder than the sheet.** Anyone can register and vote for a game night from one shared link, with just a name and no account. An account is optional and only protects your own entries. If a change would make taking part slower than typing a name into the sheet, it is wrong.
2. **Rules, not AI.** Registration, voting, scoring, host selection and seating follow fixed rules that an organiser can explain to a member. AI, such as the taste model, is optional, off by default, and only orders lists a member browses. It never decides who plays, which games run, who hosts or where anyone sits.
3. **Organisers have the final say.** An organiser can change any registration, vote result, host or seat at any time, including after deadlines and after tables are published. The app proposes and the organiser decides. Every change is recorded in the audit trail.
4. **Keep data small, keep it fixable.** Store no more personal data than the sheet holds today: names, plus an email for those who choose an account. Store no passwords. Every game night can run without the app, from a CSV or printable export. The code is open source, so the club's own coders can fix it.
5. **Named after the club's work.** The code is split into modules named for what the club does, such as GameNights, Selection and Seating. Outside services (BGG, sign-in, email) sit behind clearly drawn boundaries, and each fact has exactly one owning module.

## Product goal and first release

The current Slice 1 baseline and unresolved decision index are reconciled in
[reconciliation.md](../specs/001-first-slice/reconciliation.md). Later explicit approvals supersede
earlier wording on the same subject; recommendations and as-built notes are not approvals.

The first release has one goal: SSBG runs its whole Monday cycle (nominate, vote, build tables, publish) in the app and retires the sheet. Everything else waits until that is true. The scope below is proposed and needs the organisers' agreement.

**Problem.** The organiser seats about 50 people by hand every Thursday from free-text comments and vote columns. Other pains (judging unfamiliar games, missing the vote window, no view of demand) are hypotheses not yet checked with members.

**Vision.** Every participant gets a seat at a game they chose, and the organiser spends minutes on it, not an evening.

**Measures**

| Measure | Kind | How to measure |
| --- | --- | --- |
| Share of participants who register and vote in the app | Leading | App counts against the sheet during the parallel run |
| Organiser's time to publish tables | Leading | Self-timed on the sheet first, then in the app |
| Share seated at one of their top 3 | Lagging | App data each week |
| Weeks with no sheet fallback; swaps after publishing | Lagging | App data |
| Member satisfaction | Lagging | A three-question poll in WhatsApp each month |

**First slice (proposed).** The club link (one link for the club, to register, vote and join without an account; decided 2026-12-09, in place of an open link for each night, a separate invite link and a read-only tables link) and email-code sign-in; one or more series and one-off nights; nominate with BGG lookup; rank games; the organiser builds tables By hand, with Borda or with STV (decided 2026-12-09; STV moved into the first slice later that day); the Build tables screen with each game's points and Voters by game under every strategy, By hand included, the unseated list, drag-and-drop seating and publish; the published tables on the club link, first names only, to share in WhatsApp; email reminders, and a ready-to-paste WhatsApp reminder that carries the club link; CSV and printable export of registrations and tables. Added 2026-12-09: hosting and nominating without an account, through the club link; features that need an account shown locked and marked "Login required"; a game tutorial link per table; the newcomer flag; plain-language help on every screen; and nominations and voting closing when the organiser decides, or on a schedule; registration remains open for late signup. Also added 2026-12-09: placement rules (Keep-apart pairs, Newcomers off heavy games and Newcomers at teaching tables, each with its organiser admin page; see Placement rules), and a teaching choice on each nomination ("Watch a video", "Willing to teach" or "Must watch a video"). Also added 2026-12-09: when voting, a voter can say "Needs a teach" or "Knows the game" for each game they list, shown to hosts as a count and to organisers on Voters by game and the Build tables screen, with the placement rule Players who need a teach at teaching tables; the offer of play data to help a signed-in member answer waits for play history and BGG plays in later releases. The second slice adds Sortition (raffle and Players claim seats), curated offering, the reserve list and the Fairness placement rule. Both slices together are the first release, which is releases 1 and 2 under Difficulty, releases and risks.

**Not yet (proposed).** Every extension point ships with at least two strategies in the first release (decided; see Extension points; the second game reference source is still to choose), so the first release includes Democracy and Sortition, four table building strategies (By hand, Borda, STV and Players claim seats), the first three ranking algorithms, two host suggestion sources (Requests, Most popular), two table analyses (Demand vs seats, Forecast tables) and five placement rules (Keep-apart pairs, Newcomers off heavy games, Newcomers at teaching tables, Players who need a teach at teaching tables and Fairness). Everything in the Later ideas column waits, and so do: generated settings screens (the first release allows a fixed list of stage combinations), presets beyond Democracy and Sortition, play history beyond basic stats, and anything that needs it (Shelf of shame, Not played yet, the Mixing analysis and the Mixing placement rule), the Sit-with placement rule, club page theming and native apps. The screen for keep-apart pairs no longer waits (changed 2026-12-09): it is the Keep-apart pairs rule's organiser admin page, in the first slice.

**Riskiest assumptions and cheap tests**

1. **Members will leave the sheet:** a clickable prototype, then the first slice with volunteers for a week.
2. **Seating is the real pain:** shadow the organiser for one Thursday.
3. **A table building strategy beats seating by hand:** run Borda and STV on past sheet weeks and compare choice satisfaction with the tables actually played.
4. **Email reaches people in time:** compare clicks from email with clicks from WhatsApp links.
5. **Members will link BGG:** a WhatsApp poll before building the library.

**Adoption.** Recruit the organisers and three to five champion hosts; run the app beside the sheet for two to four weeks with app links posted in WhatsApp; agree the exit up front (for example, 80% voting in the app for two weeks), then make the sheet read-only. Organisers can register members who have no account. Other clubs can then deploy their own copy from the open-source code.

### Organiser requirements

The club's primary organiser set these conditions for considering the app at all. Each one is a requirement, and the design meets it as follows.

- **No harder than the sheet:** having to register puts people off, and another Glasgow club lost members after moving to an app where you could not just put your name down. The club link lets anyone register and vote with a name and no account, in one tap from WhatsApp.
- **Must not complicate anything:** the measure is the current Google Sheet. A member opens one link, types their name, and picks games from a drop-down; an organiser arranges tables by hand. Each step in the app must take no more steps, screens or decisions than the same step in the sheet, for members and for organisers. Anything more, such as accounts, profiles, BGG links and ranking options, is optional and never in the way of registering or voting. A feature that adds a step to the weekly cycle needs the organisers' agreement first.
- **Reminders that carry the link:** many people forget to sign up even after several messages, and would not remember to open an app. Every reminder carries the club link, so one click registers. Account holders get email or push reminders. For name-only members, who have no email, the organiser copies a ready-made WhatsApp reminder ("registration closes tonight", with the link) from the organiser screen. Both are in the first slice.
- **Organisers are not burdened with data:** the app stores no more than the sheet does today: names, plus an email for those who make an account. It stores no passwords, because sign-in is through Google, Microsoft or an email code. The club is the data controller, as it already is for the sheet; retention, export and deletion are organiser screens, not manual work (see Data protection).
- **It must not break, and must be easy to fix:**
  - Every night can run without the app: registrations and tables export as CSV and as a printable list (release 1).
  - The sheet stays available, read-only, as a fallback until the organisers retire it.
  - The code is open source, so the club's own coders can fix it.
- **No AI in key parts:** registration, voting, scoring, host selection and seating are fixed rules that an organiser can explain. The taste model is optional, off by default, and only orders lists a member browses. It never decides who registers, which games run, who hosts or where anyone sits.
- **Thoughtful tables:** the organiser places newer, less experienced players carefully, keeping them off heavy games with impatient players. Two placement rules look after newcomers under every table building strategy (decided 2026-12-09; see Placement rules): Newcomers off heavy games and Newcomers at teaching tables. The organiser chooses which placement rules apply, the Build tables screen flags any newcomer and warns on a seat that breaks a rule, and the organiser can override any rule on any seat and always has the final say before publishing.
- **Organisers can change anything, at any time:** an organiser can register, withdraw or move anyone after the registration window closes and after tables are published (see Roles and permissions). An organiser cannot open or change another member's settings: settings are the member's own, on `/me` (decided 2026-12-10, reversing 2026-12-09; plan NM-35; removed in T243). Organisers sign in; set-up and tables need an account.
- **Help throughout (decided 2026-12-09):** assume participants have no technical skills. Every screen has plain-language help in the app: what the screen is for, what to do next and what each choice means.
- **People see what others want:** the game night page lists the offered games with their hover cards, their host and who has ranked each so far and at what position, first names only, so people can choose by who else is playing or who hosts. It also lists everyone registered with their picks, the viewer first. Votes are open, as on the sign-up sheet. Members newer to the hobby can then see what the club is excited about.
- **The organisers decide:** nothing changes for the club until the organisers choose to switch. The app runs beside the sheet first (see Adoption).

## Personas

Three personas drive the design: the Participant, who wants a good game with good company; the Host, who wants a full table for a game they know and can run; and the Organiser, who wants every participant seated with little effort. One person can be all three.

|  | Participant | Host | Organiser |
| --- | --- | --- | --- |
| Goal | Play a game they'll enjoy, with people they like | Run a full table of a game they own and know; players learn it from a video unless the host offers to teach | Seat everyone fairly and keep the club running |
| Key tasks | Register, rank games, request a game, check their table, cancel or swap | Nominate up to 3 games, see requests and votes, share a tutorial and say how the game is learned (the teaching choice), see their table | Set up game nights and selection modes, open and close phases, build and publish tables, manage reserves |
| Needs from the app | Hover card with ratings and notes; a ranking that fits their taste; reminders | Club library and request counts before nominating; table roster with BGG and BGA usernames | A draft from the night's table building strategy, with drag-and-drop override; each game's points and Voters by game; unseated list; play history to mix people |
| Pain in the sheet today | Hard to judge unfamiliar games; easy to miss the voting phase | No view of demand before nominating | Seating by hand every week; reading free-text comments to find fits |
| Main device | Phone | Phone | Laptop for seating; phone for quick changes |
| Success looks like | Seated at a top-3 game most weeks | Table full, with players who chose the game | Tables published in minutes, few swaps needed |

The sheet pains come from the Welcome and Admin tabs described below; they have not been checked with members.

## Member journeys

The three main journeys follow one weekly night at a club using the Democracy preset (SSBG's current process), from joining to the day after. Rows are moments in order; edit the cells as stories are tested with members. Shorter journeys for other situations follow the three tables.

### Participant journey

A member hears about the club, joins on their phone, picks three games they'll enjoy, gets a seat at one, and plays on Monday.

| Moment | Participant does | Where | Feels | App helps by |
| --- | --- | --- | --- | --- |
| 1. Join | Opens the club link an organiser shared; types their name or picks it from the list, with no sign-in; registers for any night | Phone, web app | Curious, unsure of the club | No account to create and nothing to install; the browser remembers their name; signing in is optional and only protects their own entries; the bare site address only says to get the link from an organiser |
| 2. Set up profile | Optionally adds BGG and BGA usernames and links a BGG collection, or skips this | Profile | Willing, if quick | Rankings work from day one: from imported ratings, or from BGG community ratings for members without BGG |
| 3. Hear about the night | Gets the "voting open" notice | Email (push once the app is installed) | Interested | Deep link straight to the vote |
| 4. Explore | Browses offered games and the club library; requests a game | Game night page, library | Unsure about unfamiliar games | Hover card (hover on a laptop, info button and bottom sheet on a phone) with ratings, their private notes and predicted score; ranked list |
| 5. Vote | Ranks top 3; marks other games OK or no; optionally says "Needs a teach" or "Knows the game" for each game listed | Vote screen | Hopeful | Drag to rank; reminder before the window closes; later, for signed-in members, how often and how long ago they played each game, to help them answer |
| 6. Get a table | Sees their table, game and players | "Tables published" notice | Pleased, or disappointed | Shows why they got that seat; swap requests |
| 7. Prepare | Watches the tutorial, unless the host is willing to teach; checks who's playing | Table page | Ready | Tutorial link and the host's teaching choice ("Watch a video", "Willing to teach" or "Must watch a video"); players' BGG and BGA profiles |
| 8. Change plans | Cancels or swaps if needed | Table page | Guilty about cancelling | One-tap cancel; seat goes to the reserve list automatically |
| 9. Play | Arrives and plays | Venue | Having fun | Table list on the phone; checked in by the organiser or host |
| 10. After | Corrects the play if needed; rates the game | Notice next day | Reflective | Play recorded automatically from seating and check-in; rating feeds their ranking |

### Host journey

A member with a game they love sees what people want, nominates it, and runs a full table of players who chose it. A host needs no account (decided 2026-12-09): a name-only member nominates through the club link, searching BGG by name or link, or an organiser nominates for them. Moments that need an account (linking a BGG collection, the "tables published" email) are shown locked and marked "Login required".

| Moment | Host does | Where | Feels | App helps by |
| --- | --- | --- | --- | --- |
| 1. Get ready | Optionally, with an account, links their BGG collection so it joins the club library | Profile | Proud of their shelf | Library shows their games and who owns what |
| 2. Sense demand | Checks requests and "me too" counts | Host call page | Wants their game to run | Request and support counts beside each owned game |
| 3. Nominate | Picks up to 3 games and marks a favourite | Host call page | Committed | Nominate from their collection in a few taps, or by BGG search with no account, through the club link; take up a request |
| 4. Watch votes | Follows interest as votes come in | Game night page | Anxious if votes are low | Live counts, the points for their own games (decided 2026-12-09) and how many of their likely players said "Needs a teach" (decided 2026-12-09); suggests a swap to a better-supported game |
| 5. Get a table | Sees their game confirmed and the roster | "Tables published" notice | Relieved | Roster with players' experience and BGG and BGA usernames |
| 6. Prepare players | Adds a tutorial link, sets the teaching choice and adds notes for players | Table page | Organised | Tutorial link field on the table page (first slice, decided 2026-12-09; kept with the host's nomination, so it can be added from nominating on and shows with the game before tables are published); the teaching choice beside it (decided 2026-12-09): "Watch a video" by default, or "Willing to teach", or "Must watch a video"; chat stays in WhatsApp |
| 7. Handle changes | Sees cancellations and reserve fills | Notices | Mildly stressed | Automatic reserve fill; alert if the table drops below minimum |
| 8. Play | Runs the game, teaching it first only if they chose "Willing to teach" | Venue | In charge, enjoying it | Player list and check-in on the phone |
| 9. After | Corrects who played and what, if needed | Notice next day | Satisfied | Play record already made from seating and check-in; prompt to host again |

### Organiser journey

The organiser sets the club up once, then each week watches the phases run and publishes tables in minutes instead of seating everyone by hand.

| Moment | Organiser does | Where | Feels | App helps by |
| --- | --- | --- | --- | --- |
| 1. Set up the club | Sets up the deployed club and its defaults (default venue, closing time, default selection mode and timing); adds each recurring game night series, each with its own day, venue and selection mode (SSBG: Monday with Democracy, Thursday with another mode), and any one-off game nights; adds the co-organiser | Laptop, settings | Cautious about change | Defaults that match the sheet's Tuesday to Monday cycle: each phase closes when the organiser decides, as today; a scheduled close is a setting |
| 2. Bring members in | Shares the club link; adds members who have no account | Laptop | Worried members won't move | The club's one link to paste into WhatsApp; members without accounts can be registered and voted for by proxy |
| 3. Watch nominations | Checks enough games are offered | Dashboard | Watchful | Alert if nominations are too few for expected numbers |
| 4. Watch votes | Sees registrations and votes | Dashboard | Watchful | Live counts; nudge to non-voters |
| 5. Build tables | Runs a table building strategy and adjusts the draft | Laptop, Build tables screen | Under time pressure | A draft of games and seats; each game's points and Voters by game; unseated list; drag-and-drop; the placement rules the organiser chose, applied under every strategy, with a warning or hint on the seat and a list of anything a strategy could not satisfy; play history to mix people |
| 6. Publish | Publishes tables | Build tables screen | Relieved | Tables stay a draft until they click Publish; the click notifies everyone |
| 7. Manage changes | Handles cancellations, reserves and swaps | Phone | Interrupted | Automatic reserve fill; only exceptions reach them |
| 8. Game night | Checks people in; fixes last-minute gaps | Phone, venue | Busy | Live seating view; open-seat list |
| 9. Review | Looks at attendance, popular games and fairness | Laptop, stats | Curious | Play history, club night history (every past night with its tables, each table's game, host and players) and the yearly summary, for the club and for each member, which the organiser publishes as they publish "SSBG Wrapped" by hand today; together they replace the sheet's stats tabs |

### Other journeys

| Journey | Who | What happens | App helps by |
| --- | --- | --- | --- |
| First visit | Someone who saw the club on Facebook | Opens the club page, reads how it works, signs in by email code, registers, votes without linking BGG | Club page and "how it works" text; community ratings stand in for their own |
| Reserve to seat | A member past the capacity limit, at a club that sets one | Joins the reserve list; a seat opens; accepts from the email in one tap | Offer shows a clock time; optional auto-accept |
| Walk-in | A rare guest on the night | The organiser or host adds them by name to an open seat | Open-seat list after the day-of cut-off; no account needed |
| Moving from the sheet | Both SSBG organisers | Run the app alongside the sheet for two to four weeks, then switch off the sheet | Defaults match the sheet's cycle and Borda points; R2 of the usability study |
| Covering a week | The co-organiser | The organiser marks themselves away; the co-organiser publishes | Equal rights; auto-publish if no one acts |
| A Sortition week | Any club choosing it | Hosts are raffled, each brings one game, players claim seats | Same screens with stages switched by the preset |
| Host withdraws | A host who can't make it | Withdraws; another owner takes over, or players move to their next choice | Organiser re-publishes; only affected players are notified |
| No account | A member without a smartphone | The organiser registers them and votes for them | Proxy votes are marked and logged; an organiser merges the records if they make an account later |
| Leaving | A member who stops coming | Leaves the club or deletes the account | Seat released to reserves; others' play history keeps "former member" |

## Current system

South Side Board Games (SSBG) runs Democracy today in a Google Sheet, on a fixed weekly cycle towards a Monday 19:00–23:00 meetup. This section comes from the sheet's Welcome tab and its tab and column names; the other tabs' cell values were not read. The organiser confirmed the Vote Stats values on 2026-12-09: 3, 2 and 1 points for 1st, 2nd and 3rd choice, and 0.5 for each comment that mentions a game. They are SSBG's settings; another club may set its own.

| Day | Moment | Who |
| --- | --- | --- |
| Tuesday | Nominate up to 3 games to host (hosting optional) | Anyone |
| Wednesday | Rank top 3 games; comment with other games you'd play | Participants, hosts included |
| Thursday | Arrange players into balanced tables across the most popular games | Organiser |
| Friday–Sunday | Learn rules; hosts share YouTube tutorials on WhatsApp | Players |
| Monday | Play; late registrations take open seats or the reserve list | Everyone |

Features the app must keep, seen in the sheet's tabs:

- BGG lookup by name or link, with an image and a cache (Raw Data, Cache, Nominated Games Info)
- Vote scoring with a configurable value per rank (Vote Stats)
- Organiser helpers: participants not yet on a table, comments matched to nominated games, table size based on a 4-player average (Admin)
- Reserve list and an open-seat row convention for cancellations
- Yearly stats on games played and attendance (SSBG Stats, Stat Data), and the yearly "SSBG Wrapped" the organiser makes by hand and publishes; the app's yearly summary takes both on (see Yearly summary)
- Members' BGG lists and "games I'd like to play" (Members' BGG Lists)
- A tutorial list for the week's games (YouTube Tutorials)

## Domain model and boundaries

The app is split into ten modules named after what the club does, each with its own rules, data and use cases. Each is one project, `GameKnights.<Capability>`, with Domain, Application (use cases), Contracts and Data folders, and offers its slots in `GameKnights.<Capability>.Slots`. Strategies, including the adapters for outside services (BGG, sign-in, email, push, live updates, image storage), are projects of their own, `GameKnights.<Capability>.<Slot>.<Name>` (see Project layout). Only GameKnights.Host (the one deployable) references strategies and wires them by name; endpoints that compose several capabilities live in Host/Screens.

&#91;embedded content: hexagonal architecture · 10 domain modules; the API, the two workers and the outbox dispatcher drive them; 7 driven adapters\]

Selection modes (highlighted) is the main extension point: a mode is a preset of four stage strategies (host selection, game offering, participant choice, table building), so a new strategy or preset needs no other module to change.

| Module | Owns | Key rules |
| --- | --- | --- |
| People | Person, Profile (BGG and BGA usernames), sign-in identities, notifications email (decided 2026-12-11) | A person is known by their Auth0 identity (provider and subject), never by email; the notifications email is separate and the member's to change (FR-027b); automatic verified-email identity joining is superseded by FR-027b; name-only members (no account) are merged into an account by an organiser, or once by the member themself the first time they open a night signed in (decided 2026-12-10); who can see each profile field |
| Membership | Club details and settings, Club page, Membership, Role, the newcomer mark, Audit trail | Who may host, vote or organise; at least two organisers; suspension; writes the audit trail from other modules' auditable events |
| GameNights | Game night, Game night series, Registration, Reserve list, Guest, Check-in | Capacity, recurrence, calendar exceptions, cancellations, attendance. Queries neither Selection nor Seating; publishes events they handle, and handles SeatReleased to offer the place to the next reserve |
| Selection | Presets, the club's default selection mode, each series' and game night's selection mode, stage settings, Phases, Nominations, Ballots, Raffle tickets, Host suggestions | Owns and advances every phase; nomination and vote limits; collects ballots and scores nothing; raffle draw; decides when seat claiming opens |
| Seating | Table, Seat, Seating plan, the games that run, Seating snapshot, table building strategies, placement rules (which are on, their order, and each rule's own data, such as the keep-apart pairs), table analyses | The only module that writes seats; runs stage 4, table building, where the games that run and the seats are decided together from the ballots; applies the placement rules the organiser chose on top of whichever table building strategy runs; seats reserves and guests when GameNights publishes ReserveAccepted (after publication) or GuestAdded; player counts; host seated at own game; organiser override |
| Games | Game (GameId, with the BGG id as a reference), game cache | Cache freshness; playing-time fit, a pure rule given the game night's closing time |
| Library | Collections (owned games, imported from BGG or built in the app), Want to play (stored in Library, not Tastes: decided by Martin 2026-12-11, "Take recommendations"; built 2026-12-10 from each member's BGG collection, T240), Club library, Club copy, Loan, Game request, Sale listing (decided 2026-12-09) | Collection visibility; a sale listing holds no more than game, price or "offers", condition, a note and the seller, and expires; request routing to owners; loans; marks a request met when GamesOffered includes it |
| Tastes | Rating, Note, Ranking choice | The only store of ratings, including those imported from BGG (want-to-play is Library's, decided 2026-12-11); note privacy; per-person ranking |
| Play history | Play, co-play counts, club night history (the club-wide read of past nights), the yearly summary | Game-night plays built only from the TablesFinalised and GameNightClosed payloads; plays members log themselves; corrections |
| Notifications | Message, Channel preference | Top of the dependency order: handles events and is called by no module |

Play history owns the Play record (game night, table, game, players, date) and co-play counts per pair of members. Game-night plays are built only from event payloads: TablesFinalised carries the final tables (Seating publishes it when it hears GameNightClosed, after every swap, move, reserve and guest) and GameNightClosed carries the check-ins; Play history builds the plays once it holds both, so only people who were there are recorded and Play history never queries Seating or GameNights. The host can then correct who played and what, including second games and merged tables (a table can have several plays); members can correct their own entries and log plays from outside game nights. It answers "who have I played with, and what", feeds table building's choice to mix players, and feeds the Not played yet and Friends' ratings algorithms. It stays in the SQL database: at SSBG it is a few thousand rows a year, and co-play queries need joins.

**Club night history (decided 2026-12-09).** Play history as described above answers for one member. The club also needs a club-wide view of past nights: each past game night with its tables, and each table's game, its host and its players. It is a read, not new data, and it comes in two steps:

- **Release 1, after the first slice (proposed, to confirm):** a composed screen in GameKnights.Api/Screens lists the past game nights from GameNights (date, venue, cancelled or closed) and, for each, the final tables from Seating (game, host and players). Seating already keeps every night's published tables, so this read is cheap and needs no new store; it sits beside release 1's basic stats, which are composed the same way. It shows the tables as published and finalised, that is, who was seated.
- **Release 3, with Play history:** Play history owns the read. It answers "a past night's plays" and "past nights" from the Play records it builds from TablesFinalised and GameNightClosed, so the view then shows who actually played (check-ins only), the host's corrections, second games and merged tables. The screen switches to Play history's query and stops reading Seating for past nights; nothing is copied or migrated, because Play history builds from the events.

The view lists nights newest first, a page at a time, and can be searched by game or by person. Club members and organisers see it, as they saw the published tables at the time; visitors do not. People are shown as on the published tables on the club link, by first name, and a deleted member shows as "former member". Nights before the app are not in it, except what the one-off import of the sheet's history brings in (release 1).

**Yearly summary (decided 2026-12-09).** Once a year the club looks back. Today SSBG's organiser makes "SSBG Wrapped" by hand (the 2026 one is "SSBG Wrapped 2026") and wants to keep publishing it. The app produces the same kind of summary from what it already holds: one for the club, and one for each member about their own year. This is the "yearly stats" already planned for release 4, and the successor to the sheet's SSBG Stats and Stat Data tabs; it is one feature, not a second one.

- **Built from:** club night history and play history, and nothing else, so it is a read with no data of its own. Play history owns it, beside club night history.
- **Which stats:** not decided, and none are listed here on purpose. When "SSBG Wrapped 2026" is released, compare it with what the app holds and decide which stats the app produces (see Open questions).
- **The organiser publishes it.** The app prepares the club's summary for a year; an organiser looks it over and publishes it when they choose, as they do by hand today. Nothing goes out on its own (assumed, to confirm).
- **Shareable (assumed, to confirm):** the club's summary can be shared into WhatsApp, as a link that opens without signing in or as a picture, showing first names only, like the tables on the club link. A member's own summary is theirs: only they see it unless they share it.
- **Its name (assumed, to confirm):** the organiser gives the club's summary its title, such as "SSBG Wrapped 2026"; the app's own word for it is "yearly summary".
- **Rules, not AI** (principle 2): every figure is a count or a list an organiser can explain.
- **When:** release 4, as before. It needs a year of nights in the app, or the sheet's history imported, before it has much to say.

**Ownership rules.**

- **Dependency direction:** queries go one way, in this order: People ← Membership ← Games ← Library ← Play history ← Tastes ← GameNights ← Selection ← Seating ← Notifications. A module may query only modules to its left, and no module calls Notifications. No module calls another module's use case: a change that spans modules is a chain of domain events, each handler committing on its own, or a screen in GameKnights.Api/Screens that calls each use case in turn (the screen holds no rules, and each step is idempotent, so a failed screen retries from its first incomplete step). A module may handle domain events from any module: the architecture test allows a reference to another module's Contracts for domain event types in any direction, and for queries only towards the left. A module references only other modules' Contracts projects, and Contracts reference only the SharedKernel (PersonId, GameId, GameNightId), so project references never form a cycle.
- **Composed screens:** a screen that combines modules is composed in the API, not by one module calling another. Examples: the library sorted by a member's ranking, and the selection mode editor, which reads Seating's strategy descriptions and passes them to Selection's Choose a selection mode use case, where the compatibility rule lives; and a member's data export, which collects each module's answer to the same "a member's data" query. These endpoints live in GameKnights.Api/Screens.
- **Phases:** Selection owns and advances the host call, raffle, host pick, voting and claiming phases, including due ones on the minute worker, and, for phases whose close is scheduled, sets their deadlines when it hears GameNightOpened; a phase that closes when the organiser decides has no deadline and is never closed by the worker. GameNights owns each occurrence and its registration window, and creates the next occurrence on its daily job (as built in slice 1 on 2026-12-09: there is no daily job yet, and the minute worker opens each active series' next night once the series has no open night from today on; the night's GameNightOpened carries the phase times worked out from the series' or the club's phase schedule, none by default). Seating handles PhaseClosed for claiming to place anyone unclaimed (on the unseated list by default), and keeps its own publish deadline for auto-publish. GameNights publishes GameNightOpened, RegistrationChanged, ReserveAccepted, GuestAdded, AttendanceRecorded, GameNightCancelled, GameNightMoved and GameNightClosed. It queries neither Selection nor Seating; it handles SeatReleased to offer the place to the next reserve.
- **Seats:** Seating is the only module that writes seats, through its own use cases (propose and publish tables; claim, release, swap, move and override a seat), by handling PhaseClosed for claiming (placing the unclaimed), and by handling ReserveAccepted (SeatReserve) and GuestAdded (SeatGuest). It opens claiming when Selection publishes ClaimingOpened.
  - **Reserves:** a withdrawal publishes RegistrationChanged. GameNights knows whether tables are published from TablesPublished and TablesUnpublished. Before publication it offers the freed place to the next reserve at once, and Seating takes no action on ReserveAccepted: the reserve is now a participant and is seated with everyone else; after publishing, Seating releases the withdrawn member's seat and publishes SeatReleased, and GameNights then offers it. After publication, when a reserve accepts, Seating seats them (ReserveSeated) or, if the seat has gone, publishes ReserveNotSeated and GameNights puts them back at the top of the reserve list. GameNights' minute worker expires unanswered offers.
- **Transactions:** each use case changes one module's data and commits in that module's DbContext only, together with its outbox. Domain events are dispatched from the outbox and handled idempotently (each handler records what it has processed in an inbox table, which the dispatcher's per-module adapter writes in the handler's own transaction). The dispatcher delivers each module's outbox in commit order. Name-only members never wait on that chain: Register, Add a guest, Offer to host, Nominate a game and Rank offered games accept any PersonId that People knows, and check Membership only for account holders.
- **One club per deployment:** each deployment serves exactly one club, with its own database, so no use case, query or domain event carries a club id and nothing filters rows by club. Another club runs its own deployment from the same code, configured rather than changed.
- **One store per fact:** each placement rule keeps its own data in Seating: keep-apart pairs belong to the Keep-apart pairs rule and, later, sit-with requests to the Sit-with rule (changed 2026-12-09; they were Membership data). Who is a newcomer is not a rule's data: it is Membership's newcomer mark, kept in one place and read by every rule that needs it. A nomination's tutorial link and teaching choice are Selection's. CollectionImported carries owned games, ratings and want-to-play; Library keeps the owned games and the want-to-play lists (as built, 2026-12-10, T236 and T240), and Tastes keeps the ratings. Nominate a game can carry a game request id, and Library marks the request met when it hears GamesOffered. Seating alone decides the games that run, together with the seats, when tables are built: Selection only collects ballots and scores nothing, and no module names the games that run before table building. An organiser sets how many games run, and adds, drops or swaps a game, on the Build tables screen. Each module owns its own settings and snapshots them when it hears GameNightOpened. Selection stores the selection mode, including the table building strategies the night offers and which is its default; Seating owns the table building strategies themselves and reads them from Selection's settings snapshot. The organiser can preview and use any built method the collected ballots allow, offered by the night or not (T254, approved 2026-12-11). Values several modules use (average table size, time zone) are Membership's club settings, read by query.
- **Audit:** modules publish auditable events (role, settings and phase changes, raffle draws, organiser overrides, seat swaps by organisers, changes through the club link, and data requests). Each auditable event carries the actor and the channel (signed in, club link or proxy); Membership's handler writes them to the audit trail.
- **Seating snapshot:** Seating defines SeatingSnapshot (registrations, ballots with each voter's teach answers, offered games with player counts and each one's teaching choice, hosts, tables, the placement rules that are on for the night, in the organiser's order, each with its settings and its own data (such as the keep-apart pairs), co-play counts, precomputed rule-based rankings (never the taste model), newcomer flags, game weights, Library's request counts and, once the library is built, the other owners of each offered game) and builds it through published queries and from its own placement rule data; the table building strategies, the placement rules and the table analyses see nothing else.

Each module's contract with the others is its use cases, published events and queries, never its tables. The actor is in brackets:

| Module | Use cases (actor) | Handles (domain events) | Publishes (domain events) | Answers (queries) |
| --- | --- | --- | --- | --- |
| People | Sign in, Edit my profile, Delete my account (member, or an organiser for a flagged account); Add a name-only member (anyone with the club link, or an organiser or host adding a guest); Merge a name-only member into an account (organiser); Claim my name-only record, once, and an organiser's undo of it (member; decided 2026-12-10); Identify accounts by provider and subject (FR-027b; no automatic email join); Flag inactive accounts (daily job) | None | NameOnlyMemberAdded, PersonDeleted, PeopleMerged | A person's profile, as a given viewer may see it; name-only members' names; a member's contact details (Notifications only) |
| Membership | Set up the club (first organiser, through the one-time setup link); Join the club, Leave the club (member); Change a role, Suspend a member, Remove a member, Mark me away, Mark a member as new, Edit the club page, Change club settings, Reset the club link, Handle an export or deletion request (organiser) | NameOnlyMemberAdded; every auditable domain event (writes the audit trail); PersonDeleted, PeopleMerged | MemberJoined, MemberLeft, MemberRemoved, RoleChanged, NewcomerMarkChanged, ClubSettingsChanged, ClubLinkReset | Membership and role; the club link and whether a given link is the current one (the API resolves the link to the person acting and the channel before calling any use case; Membership's since 2026-12-09); newcomer marks (an organiser's mark, or automatic for a member's first game nights); club settings; audit trail (organisers). Keep-apart and sit-with pairs, their use cases and PairsChanged left Membership on 2026-12-09 for Seating's placement rules |
| GameNights | Schedule a series, Edit a game night, Cancel or move a game night, Register or withdraw a member (proxy), Close the game night (organiser); Check in, Add a guest (organiser or host); Register, Withdraw, Accept a reserve place (member, or anyone with the club link for a name-only member); Create the next occurrence (daily job); Expire reserve offers (minute worker) | HostsChosen and HostWithdrew (tonight's hosts), TablesPublished, TablesUnpublished, SeatReleased, ReserveNotSeated, GuestNotSeated, MemberLeft, MemberRemoved, PersonDeleted, PeopleMerged | GameNightOpened, RegistrationChanged, ReserveAccepted, GuestAdded, AttendanceRecorded, GameNightCancelled, GameNightMoved, GameNightClosed, GameNightEdited, GameNightReminderDue (OpenLinkChanged left on 2026-12-09: a night has no link of its own, and Membership publishes ClubLinkReset) | Registrations, reserve order, capacity and number of tables, check-ins, closing time (the open link's status left on 2026-12-09: the club link is Membership's, and the API resolves the link, and the night chosen on it, before calling any use case) |
| Selection | Choose a selection mode, Close, extend or reopen a phase, Vote for a member (proxy), Nudge non-voters (organiser); Nominate a game, which is what makes a member a host in Democracy ("Offer to host" and "Withdraw as host" are Sortition's, feature 002; decided 2026-12-09), Nominate a game (optionally for a game request), Set a nomination's tutorial link and teaching choice, Withdraw a nomination (member, or anyone with the club link for a name-only member, or an organiser by proxy); Rank offered games (participant, or anyone with the club link for a name-only participant); Advance due phases (minute worker) | GameNightOpened (sets phase deadlines), RegistrationChanged, AttendanceRecorded (raffle tickets), TablesPublished and TablesUnpublished (lock and unlock phase changes), GameNightCancelled, GameNightMoved, PersonDeleted, PeopleMerged | PhaseOpened, PhaseClosed, HostsChosen, HostWithdrew, RaffleDrawn, GamesOffered, NominationWithdrawn, ClaimingOpened, NonVotersNudged, VotesChanged (actor and channel), SelectionModeChanged, PhaseExtended, PhaseClosingSoon | Current phase, hosts, offered games, strategy descriptions; ballots (Seating only); a game night's settings snapshot (selection mode, stage settings, and the table building strategies offered with their default) |
| Seating | Build tables (run a table building strategy for a draft), Adopt a draft, Add, drop or swap a game that runs, Publish tables, Unpublish tables, Swap seats, Override a seat (any placement rule included), Choose the placement rules (turn each on or off and order them, as the standing list and for one night), Change a placement rule's settings, and each rule's own admin use cases, such as Set keep-apart pairs (organiser); Claim a seat, Release a seat (participant, signed in or through the club link); Swap seats with another player, Move to an open seat (player, signed in or through the club link, after publication, when the table building strategy allows); Auto-publish at the publish deadline (minute worker; later) | ClaimingOpened, PhaseClosed (claiming: places the unclaimed), HostWithdrew, NominationWithdrawn, RegistrationChanged (releases a withdrawn member's seat), ReserveAccepted (after publication), GuestAdded, GameNightOpened and GameNightMoved (settings snapshot and publish deadline), GameNightCancelled, GameNightClosed (finalises the tables), PersonDeleted, PeopleMerged | TablesBuilt (strategy, the placement rules applied, the seed of any draw, and actor, for the audit trail), TablesPublished, TablesUnpublished, SeatChanged (naming any placement rule the organiser overrode), SeatReleased, ReserveSeated, ReserveNotSeated, GuestNotSeated, TableBelowMinimum, TablesFinalised, PlacementRulesChanged (which rules are on, their order, a rule's settings or its data; auditable) | Seating plan, the games that run, open seats, a member's seat, strategy descriptions; each offered game's points (organisers, and a host for their own games); the placement rules, which are on and in what order, and each seat's rule results (organisers; players see only what a rule lets them see) |
| Games | Find a game (member); Refresh a game (minute worker, holding a lease) | None | GameUpdated | Game details, search, playing-time fit for a given closing time |
| Library | Import my collection (member, and the daily job's nightly sync); Mark want to play (member; decided 2026-12-11); Request a game, Back a request (member); Borrow or return a club copy (member); Add or lend a club copy (organiser); Reserve a club copy (organiser, or a host for the night they nominate it); Flag overdue loans (daily job); List a game for sale, Mark a listing sold, Renew or remove a listing (member, or anyone with the club link for a name-only member; an organiser removes any); Expire sale listings (daily job) (For sale, decided 2026-12-09) | GamesOffered (marks requests met), PersonDeleted, PeopleMerged | CollectionImported, WantToPlayChanged (not built), GameRequested, RequestMet, LoanChanged, SaleListingChanged (auditable; name proposed) | Owners of a game, a member's want-to-play list and want-to-play counts per game, club library, requests and request counts; games for sale, in the app and, for members with a BGG username, on BGG |
| Tastes | Rate a game, Write a note, Choose my ranking (member) | CollectionImported (ratings), PersonDeleted, PeopleMerged | RatingChanged | A member's ranked games; ratings and notes as a given viewer may see them |
| Play history | Log a play, Correct a play (host or member) | TablesFinalised, GameNightClosed, PersonDeleted, PeopleMerged | PlayRecorded, PlayCorrected | Who played with whom, a member's plays; the yearly summary for the club and for a member (release 4); club night history: past nights and, for one, its tables with each table's game, host and players (release 3; until then a composed screen reads Seating's final tables) |
| Notifications | Set my channels (member) | The domain events that trigger a message (see Notifications); PersonDeleted, PeopleMerged | None | None |

### Glossary

One word for each thing, used everywhere in the app and this doc:

| Term | Meaning | Not |
| --- | --- | --- |
| Club | The one club a deployment serves, such as SSBG | Group, tenant |
| Deployment | One running copy of the app, from the open-source code, serving one club | Instance, platform |
| Member | A person in the club, with an account or name-only | Attendee, user |
| Name-only member | A member without an account, known by name only, who takes part through the club link | Anonymous user |
| Visitor | Someone viewing the club page who is not a member | Guest |
| Club link | The club's one shared link, the same until an organiser resets it, that lets anyone see every upcoming game night, register, host and nominate, vote, see the tables and change entries for name-only members; it is also how people join | Open link, invite link, public link |
| Role | Member or organiser. Participant and host are facts about one game night, not roles |  |
| Participant | A member registered for a given game night | Attendee |
| Guest | A walk-in seated on the night without registering; People keeps them as a name-only member | Visitor |
| Player | A participant or guest seated at a table |  |
| Host | A member running a game on a given game night |  |
| Organiser | A member who runs the club; the club has at least two | Operator, admin |
| Game night | One dated occurrence, from a series or one-off | Event (which means a domain event in the code) |
| Game night series | A recurring pattern game nights come from; a club can have several, each with its own day, times, venue and selection mode | Schedule |
| Registration | A member's place on a game night's list; to register. Where the club has turned the Maybe answer on (a setting, off by default, decided 2026-12-09) it carries an answer: Going, Maybe or Can't make it | Sign-up, RSVP, booking |
| Standing open table | A table with no host and no game that any registered participant can join, for drop-ins and casual play; a club or night setting, in any selection mode. Shown as "Open table" | Open seat (an empty seat at a hosted game) |
| Reserve | A member waiting for a place once a game night that has a capacity limit is full | Waitlist |
| Selection mode | The four stage choices a game night runs: a preset, or the club's own combination; the club sets a default, and each series and each game night can choose another | Mode 1, Mode 2 |
| Preset | A ready-made selection mode, shipped as a strategy in the Selection.Modes slot: Democracy or Sortition | Template |
| Stage | One of the four choices a selection mode sets: host selection, game offering, participant choice, table building | Step |
| Phase | A timed part of selection: host call, raffle, host pick, voting or claiming. Table building and changes after publishing are not phases | Stage, release |
| Sign-up | Adding your name to a game night, which in Democracy is done by picking your games; owned by GameNights. There is no registration window or phase (decided 2026-12-09) | Registration window, Sign-up phase |
| Offered game | A game on offer for a game night, nominated by a host or curated by an organiser |  |
| Nomination | A game a host offers to bring |  |
| Ballot | A participant's votes for one game night: for games now, for hosts later. Voting only collects ballots; they are assessed at table building | Vote score |
| Games that run | The offered games put on tables, decided by Seating at table building, together with the seats | Hosted games |
| Table building | Stage 4: deciding the games that run and seating everyone in one pass, as a draft the organiser adjusts and publishes. Seating is the module that does it | Allocating, table sorting, scoring |
| Placement rule | A rule about where a person may or should sit, applied on top of whichever table building strategy runs. Hard (must not be broken) or soft (a preference). The organiser chooses which apply and can override any of them on any seat | Constraint |
| Teaching choice | How players learn a nominated game, set by its host: "Watch a video" (the default), "Willing to teach" or "Must watch a video". A suggestion, never enforced |  |
| Teach answer | A voter's own answer, for one game they listed on their ballot: "Needs a teach" or "Knows the game", or unanswered (the default). Always the voter's choice; the app may offer play data to help but never sets it |  |
| Volunteer as Table Host | A member's opt-in to the host raffle. The Raffle host selection strategy, which Sortition uses, adds this switch to every member's profile when the club uses it; a club that does not use it never sees the switch | Volunteer as Table Lead |
| Newcomer | A member the app flags as new: automatically for the first game nights of their person record, or marked by an organiser. Membership keeps the mark; it is a hint for placement rules and never blocks the person |  |
| Yearly summary | A year looked back on, for the club and for each member, built from club night history and play history; the organiser publishes the club's, under a title of their own such as "SSBG Wrapped 2026" | Annual report |
| Club night history | The club-wide view of past game nights: each night's tables, and each table's game, host and players. Play history answers the same for one member | Archive |
| Host suggestion | A game the app suggests a host could nominate, with a reason | Recommendation |
| Table | Seats for one game on a game night | Group |
| Seat | A place at a table, held by one player | Spot, slot |
| Loan | A club copy a member has borrowed, with a due-back date | Check-out |
| Sale listing | A game a member wants to sell, in the For sale section: the game, a price or "offers", its condition, a note and the seller's first name. The app takes no payment | Advert, offer |
| Release | One delivery of the app; releases 1 and 2 are the first release | Phase |
| Extension point | A place where the app takes one of several named strategies: a rule choice inside a module, or a driven port to an outside service. Its folder in the code is a slot | Policy |
| Strategy | One named way of doing an extension point's job, with its own settings, chosen by name and never by code | Policy, option, plugin, allocator |
| Driving port | A use case, query or event handler a module offers, declared in its Contracts |  |
| Driven port | An interface a module declares in Application for a dependency outside its rules, such as the database, sign-in or BGG | Gateway |
| Domain event | A fact one module publishes for others; "event" on its own always means this | Message |
| Audit trail | Who did what and when, kept by Membership | Audit log |

### Use cases

The use cases and queries in the contract table are the driving ports, named in the club's words. The driving adapters are exactly four: the API (screens and the club link), the minute worker (phase deadlines, reserve offers, reminders, and BGG refreshes holding a lease), the daily job (occurrences, overdue loans, inactive accounts and the nightly collection sync; not built yet: in slice 1 the minute worker also opens each series' next night) and the App's outbox dispatcher (every domain event handler). They call nothing else in a module, and Web calls only the API. Another module's queries are not driven ports: a module uses the owner's Contracts query interface directly, and App wires it; tests/Fakes holds fakes for those query interfaces too. Driving-port interfaces, event handlers included, live in the module's Contracts project and are implemented in Application. Driven ports are declared in the module's Application (Domain for IRandomSource); Adapters and Infrastructure reference only those declarations, never another module, and the architecture test checks it. Domain and Application reference no EF Core, ASP.NET Core or SignalR.

## Extension points

The system grows through extension points, and every extension point has named strategies. Some are **rule choices** inside a module: a club or member picks between named strategies, each a class registered by name with its own settings, and no other module changes. The others are **driven ports**: interfaces whose strategies reach outside the process; each has a real adapter and an in-memory fake for tests. A value such as "None" is a setting of a strategy, not a separate implementation.

Every strategy of every extension point is built and shipped together in its own folder, `src/<Capability>/<Slot>/<Name>/` (see Project layout), and has these parts:

- **Code:** the strategy class in `GameKnights.<Capability>.<Slot>.<Name>`, registered by name.
- **Description:** its name; a plain-language sentence for "How it works"; the phases it contributes, each with its opening and closing triggers; what it needs from and provides to other stages (for the compatibility check); and its scope (see below).
- **Settings:** a typed settings record with defaults (for example, Host picks: games per host, time to pick, preferred game, player range, expansions), edited under the strategy it belongs to, and, for night-scoped strategies, snapshotted when the night opens.
- **UX:** the pages and area components that strategy needs, in its `.Razor` project, and its MCP tools, resources and prompts, in its `.Mcp` project (for example, Host picks brings the host's Nominate games page; Ranked choice brings Edit picks; STV brings its rounds to the "Build tables" area on Seating; each game's points are on the shared Build tables screen under every strategy, decided 2026-12-09, so Borda no longer brings a points table of its own; each placement rule brings its organiser admin page, such as the Keep-apart pairs list). Both call the API through GameKnights.Api.Client only. A strategy that is not chosen for a game night shows none of its screens for that night.
- **Help:** plain-language help for each of its pages and areas, for people with no technical skills (decided 2026-12-09).
- **Operations:** the data and actions its front ends use are its capability's API operations; a strategy adds operations of its own only through its capability's slot, by exception, and GameKnights.Api maps them.
- **Messages:** the message kinds it adds (for example, Players claim seats: "claiming opens"; Raffle: "you've been drawn to host"), each with its email and push wording, its WhatsApp reminder text and the page it links to, declared against Notifications' Slots contract. Notifications sends them through each member's channels and preferences; the organiser's WhatsApp text and the member's message settings list the messages of the night's strategies.
- **Data (when it keeps state):** its own tables and migrations, in its own DbContext against the deployment's database, named after the strategy (for example, Raffle's tickets). It never reads another strategy's or capability's tables.

**Scope.** Each slot declares who chooses its strategy, and its settings panel appears there: **night** (a series or one-off night: selection mode, stages, and the table building strategies and analyses offered); **club** (club settings: host suggestion sources, what participants may see, email sending); **member** (profile: ranking algorithm, notification channels); **deployment** (configuration: game reference, sign-in). Only night-scoped settings are snapshotted per night. A strategy of any scope may add a member setting of its own, shown on every member's profile only while the club uses that strategy: Raffle's "Volunteer as Table Host" is the first (decided 2026-12-09). Placement rules are the **organiser's** choice (decided 2026-12-09), not the club's members' and not a preset's: in the organiser's admin section an organiser turns each rule on or off and orders them, as the standing list every night starts from, and can override that list for one night. A night's list is snapshotted with its settings; each rule's own data (such as the keep-apart pairs) is read when tables are built.

**Strategy screens.** Shared screens never name a strategy; strategies bring their own:

- **Shared screens every night has:** the game night page, the published tables and each table's page, the published tables on the club link (first names only), the organiser's Build tables screen (each game's points and Voters by game, the number of games that run, add or drop a game, each seat's placement rule warnings and hints and the list of what a strategy could not satisfy, override, move, swap, unseat, walk-ins and guests, publish and re-publish), the live seating view on the night, check-in, the phase timeline and controls, and exports and printing. They belong to their capabilities (GameNights, Selection, Seating) and read the night's final state, whatever strategies produced it.
- **Pages:** a strategy can add whole pages with their own routes when it needs a journey of its own (for example, Players claim seats adds the claim-a-seat page; Ranked choice adds Edit picks).
- **Areas:** each shared screen offers named areas (for example, "Players choose" and "Build tables"). Each area's contract passes in: the game night; the viewer; the person being acted for (themself, a name-only member through the club link, or a member by proxy); the channel (signed in, club link or proxy); the viewer's facts for this night (organiser, host, participant, reserve or visitor); and, where the area belongs to one, the table or game. An area takes one strategy (a stage) or several (analyses, host suggestions), in the order the area states, and DynamicComponent renders each.
- **Club link:** every attendee page and action of every strategy works through the club link (see Game nights, attendance and reserves). The Host resolves the link and the night chosen on it to that night, the person acting and the channel, and passes them to strategy endpoints and areas; a strategy never reads the link itself.
- **Settings panel:** each strategy supplies the panel shown where its slot's scope puts it. Night panels show timings as weekday and time on a series and as dates on a one-off night.
- **Look and access:** strategies build from GameKnights.Web's shared components and the club's theme roles, so every strategy meets the same accessibility rules and branding.
- A strategy not chosen for a night shows none of its pages or components for that night.

A selection mode is itself a strategy, in the Selection.Modes slot. Democracy and Sortition are its first two: each chooses the stage strategies it runs and their default settings, and may add rules, screens, settings and messages of its own. A Custom mode is the club's own saved choice of stage strategies and adds nothing else.

| Extension point | Interface | Kind (owner) | Who chooses | First release (at least two strategies) | Later ideas |
| --- | --- | --- | --- | --- | --- |
| Host selection | `HostSelectionStrategy` | Rule choice (Selection) | Organiser, via preset | Open host call (`open-host-call`; named Volunteer until 2026-12-10); Raffle | Elected (members vote for hosts; host ballots are counted when the host vote closes); Rota; None |
| Game offering | `GameOfferingStrategy` | Rule choice (Selection) | Organiser, via preset | Host picks; Curated (organiser sets the list) | From requests |
| Participant choice | `ParticipantChoiceStrategy` | Rule choice (Selection) | Organiser, via preset | Ranked choice (stack-ranked ballots for games); None | Approval; Points bidding; host ballots, with Elected |
| Table building | `TableBuildingStrategy` | Rule choice (Seating) | Organiser, via preset: the night offers several with one as its default, and the organiser can run any the ballots allow and compare the drafts | By hand; Borda; STV; Players claim seats | Take turns; Optimiser (OR-Tools, through `ISeatingSolver`) |
| Placement rules | `PlacementRule` (its kind, hard or soft, and one check: would seating this person at this table break or favour the rule? It answers allow, block or prefer, with a plain-language reason) | Rule choice (Seating) | Organiser, in the organiser's admin section: turns each rule on or off and orders them; can override the list for a night, and any rule on any seat | Keep-apart pairs; Newcomers off heavy games; Newcomers at teaching tables; Players who need a teach at teaching tables; Fairness | Sit-with (members request, organisers see); Mixing (needs play history) |
| Host suggestions | `HostSuggestionSource` | Rule choice (Selection) | Club turns sources on; host hides any | Requests; Most popular | Shelf of shame (needs play history); Fits tonight; Not seen lately; Right size; Newcomer-friendly; New on the shelf |
| Ranking algorithms | `RankingStrategy` | Rule choice (Tastes) | Each participant | BGG community; My ratings; Similar to my favourites | Friends' ratings; Taste model; Not played yet |
| Table analyses | `TableAnalysis` (returns data; may add its own component to an analyses area) | Rule choice (Seating) | Organiser; club sets what participants see | Demand vs seats; Forecast tables | Choice satisfaction; At risk; Mixing; Fairness; What-if |
| Notification channels | `INotificationChannel` | Driven port (Notifications) | Each member | Email; web push | Native app push |
| Game reference | `IGameReference` | Driven port (Games) | Deployment configuration | BGG XML API; second source to decide | Board Game Arena (no public API confirmed) |
| Collection import | `IMemberCollectionImport` | Driven port (Library) | Each member | BGG collection (owned, want to play, ratings); second source to decide with the game reference |  |
| Sale listing sources (decided 2026-12-09, names included) | `SaleListingSource`; the BGG strategy reaches BGG through the driven port `IMemberMarketListings` | Rule choice (Library), with one outside source | Club turns sources on; a member can turn off their own BGG listings | In-app listings; BGG GeekMarket (what it can show is to confirm; it links out where BGG gives no data) |  |

Selection modes (Democracy, Sortition and the possible presets under Selection modes) are strategies in the Selection.Modes slot, built from the four stage strategies; a Custom mode is a saved combination with nothing of its own.

Every strategy is chosen by settings, never by code: each is registered by name, and the game night's settings snapshot names the strategy and its settings for each extension point (for table building, the strategies the night offers and which is the default; for placement rules, the rules that are on and their order). No stage, preset or strategy is a fixed code path; a strategy not yet built is listed as unavailable, not removed from the model.

Other driven ports. Every outside dependency sits behind a driven port that one module declares, with a fake in tests/Fakes. Application decides what each viewer may see; the live-update adapters only deliver it. Signed links and the random source run in process; OR-Tools and the taste model come later:

| Driven port | Owner | Real adapter | Purpose |
| --- | --- | --- | --- |
| IIdentifyMembers | People | Auth0 over OpenID Connect (GameKnights.People.SignIn.Auth0) | Provider/subject identity; optional verified email for the notifications default |
| ILiveVotes | Selection | The SharedKernel's live-updates port (ILiveUpdates) over SignalR (GameKnights.SharedKernel.LiveUpdates.SignalR) | Deliver live vote counts; Selection's Application has already built each viewer's payload |
| ILiveSeats | Seating | SignalR (GameKnights.Seating.LiveSeats.SignalR) | Deliver seat changes; Seating's Application has already built each viewer's payload |
| IClubImageStore | Membership | Azure Blob Storage (GameKnights.Membership.ClubImages.BlobStorage) | Club page banner and logo |
| IClubLinks, IMessageLinks | Membership, Notifications | ASP.NET Core Data Protection, one shared strategy (GameKnights.GameNights.Links.DataProtection) | The club link's token, naming its version, and the links in emails (each the club link opened on a night) |
| IRandomSource | Selection, for the raffle; Seating declares its own for STV's tie-break draw | Seeded random generator, logged (each module's Adapters, in process) | Raffle draws and STV tie-break draws that can be replayed and audited |
| IOutbox | Each module | Outbox table in the module's DbContext; the App's dispatcher delivers to handlers, which record each delivery in their inbox | Domain events saved in the same transaction and delivered at least once |
| ILease | Games | Lease row in SQL (Games' Adapters) | Only one worker calls BGG at a time |
| ISeatingSolver | Seating | Google OR-Tools (later) | The Optimiser table building strategy |
| ITasteModel | Tastes | The repo's taste model (later) | Predicted enjoyment |
| Repositories | Each module, one per aggregate (the audit trail included) | EF Core, one DbContext per module, in the module's Adapters | Persistence |

The clock is .NET's `TimeProvider`, injected everywhere.

### Two options at every extension point (decided by Martin 2026-12-11)

Martin, 2026-12-11: "I want to ensure that every extension point has two options". Every extension
point MUST offer at least two working strategies, so that no point is a fixed code path in disguise.
Feature 002 must close every gap that slice 1 leaves. Which slice closes the release 2 seams (host
suggestions, ranking algorithms, table analyses, sale listing sources, collection import) is open
for Martin.

| Extension point | Built in slice 1 | Planned | Two working? |
| --- | --- | --- | --- |
| Selection mode (`Selection.Modes`) | Democracy | Sortition (boards 35 to 36b draw a Sortition night); Custom | No: below two |
| Host selection | Open host call | Raffle (feature 002) | No: below two |
| Game offering | Host picks | Curated (feature 002) | No: below two |
| Participant choice | Ranked choice | None (no ballot, as on Players claim seats nights) | No: below two |
| Table building | By hand; Borda; STV | Players claim seats | Yes |
| Placement rules | Keep-apart pairs; Newcomers off heavy games; Newcomers at teaching tables; Players who need a teach at teaching tables | Fairness (feature 002) | Yes |
| Host suggestions (`HostSuggestionSource`) | none | Requests; Most popular | No: none built; slice open for Martin |
| Ranking algorithms (`RankingStrategy`) | none | BGG community; My ratings; Similar to my favourites | No: none built; slice open for Martin |
| Table analyses (`TableAnalysis`) | none | Demand vs seats; Forecast tables | No: none built; slice open for Martin |
| Notification channels (`INotificationChannel`) | Email | Web push (slice 1, T226) | Not yet: two once T226 is built |
| Game reference (`IGameReference`) | BGG XML API (the recorded BGG stub is for tests only) | a second source, to decide | No: below two |
| Collection import (`IMemberCollectionImport`) | none | BGG collection; a second source, to decide | No: none built; slice open for Martin |
| Sale listing sources (`SaleListingSource`) | none | In-app listings; BGG GeekMarket | No: none built; slice open for Martin |
| Sign-in (`IIdentifyMembers`) | Auth0; Development sign-in (test and local only) | none named | One for real clubs; whether the development sign-in counts is open for Martin |

## Running a deployment

Each deployment serves one club. Another club deploys its own copy from the open-source code and configures it; no code changes.

| Concern | Approach |
| --- | --- |
| Deployment | One club per deployment, with its own database: no club id on rows. Members' accounts, profiles (BGG and BGA usernames), collections, ratings, notes, plays, game nights, votes, seats, club copies, loans and settings all belong to that club's deployment. A person in two clubs has an account in each. |
| Club settings | Club defaults that each series and game night starts from and can override: default venue and closing time, default selection mode, Selection's settings (modes offered, phase timing, nomination and vote limits), each strategy's own settings (such as Borda's points per rank), notification defaults |
| Roles | Member and organiser (hosts are chosen per game night); the first organiser is whoever opens the one-time setup link that Deploy prints, signs in and completes club setup in the app |
| Data protection | UK GDPR: a privacy notice for each deployment, consent per notification channel, member data export and deletion |
| Operations | Application Insights monitoring and alerts, automated database backups, a status page, a support route for club organisers |
| Club setup | Done in the app, not at deploy time: club name, default venue, time zone, teach allowance, game night series and every other club setting are entered by organisers on the setup and settings screens; none has a club's own values built in. The BGG token is the one exception: it is asked for at deploy and kept in Key Vault (decided 2026-12-09) |
| BGG | Each deployment registers its own BGG application token, entered by an organiser in the app and stored encrypted; the game cache keeps BGG calls low (see BGG licence) |
| Revenue | Free and open source, with no fees or ads. Each club pays for its own hosting, and each deployment uses its own BGG API access under BGG's terms |

### System admin area

The System admin pages have no design board yet; none is built until Martin approves its design. The Admin menu is in [navigation layout C](design-canvas/navigation/project/OptionC.dc.html).

Decided by Martin on 2026-12-09. The app has a System admin area, separate from the organiser screens. It holds five things:

| In the area | What it is for |
| --- | --- |
| Theme | Choosing the club's theme (see Layout and club theme). It moves here from the organiser area |
| Email setup | The club's own mail account and whether email is on. It moves here from the organiser area |
| Import | Loads the club's history, for example the SSBG sheet, from the file `tools/club-import` builds (`specs/001-first-slice/contracts/club-import.md`) |
| Export | The whole club's data. This is not the per-night CSVs and print view organisers already have (FR-030); those stay where they are |
| System admins | Name or remove system admins, picked from the club's members who have an account (decided 2026-12-10) |
| Backup | See the backups, take one now, restore one, and choose how often backups run and how long they are kept |

- **Theme and Email setup move.** As built on 2026-12-09 they are separate pages in the organiser area, `/organiser/theme` and `/organiser/email` (Email is in the organiser menu, and the dashboard links to the theme page). The code must move both into the System admin area, to `/admin/theme` and `/admin/email` (task T192; addresses decided 2026-12-10).
- **Theme page (decided).** The club's theme is chosen on the Theme page, through its API operations (`GET /api/club/themes`, `PUT /api/club/theme`) and its MCP tool (`set_club_theme`). All are built; only the page's place changes.
- **Email setup (decided).** The club sets its own mail account (SMTP) in the app. Email is off by default, and the page has a test send. It has its API operations (`GET` and `PUT /api/club/email`, `POST /api/club/email/test`) and its MCP tools (`get_email_setup`, `set_email_setup`, `send_test_email`). All are built; only the page's place changes.
- **One import.** The import run at build time (from `Build.ps1`, or as the seed) and the Import page use the same import: one use case, reading the one club import file.
- **Backup.** The deployment already has storage for backups: the `backups` blob container and the app setting `Database__BackupContainer` (`infra/main.bicep`). On 2026-12-09 no code was found that takes a backup or copies one there; decided 2026-12-10 that a scheduled worker is built to take them into the blob container.
- **Parity.** Each moment in the area has its screen, its API operation and its MCP tool, as everywhere else, unless the journey list exempts it with a reason. No exemption is decided.
- **Not built.** The area itself, Import, Export and Backup do not exist yet; Theme and Email setup exist as organiser pages. The contracts list its operations and tools as planned (tasks T099 and T191 to T196).

Decided 2026-12-10 (specs/001-first-slice/plan.md section 9, NM-1 to NM-6):

- **Who.** The owner only: whoever ran first run, plus people they name. This is a new role, system admin.
- **When.** The area and the moves of Theme and Email setup are slice 1; Import, Export and Backup were first put in a later slice, then moved into slice 1 (NM-26, below).
- **Where and names.** `/admin/theme`, `/admin/email`, `/admin/import`, `/admin/export`, `/admin/backups`; an "Admin" link in the header seen only by system admins. Tools `import_club_history`, `export_club_data`, `list_backups`, `take_backup`, `restore_backup`, with API operations named to match. As built (2026-12-10) Import's tool is `import_club_data` on `POST /api/import`, and Export's operation is `GET /api/admin/export/club.json`; the name is open (plan NM-38).
- **Export and restore.** Export is one JSON file, the same shape as the club import file. A restore is confirmed by typing the club's name and takes a backup automatically first. Backups are stored in blob storage; the implemented scheduled worker takes them into the blob container and applies retention. Product defaults remain undecided (NM-26); current daily/30-day behaviour is not a new approval.
- **Contrast.** The contrast check organisers see on the Theme page is removed; the automated contrast test stays.

Still to confirm (not decided):

- Whether sign-in setup appears in the area. The BGG token does not: it stays in Key Vault (`Bgg--Token`), decided 2026-12-09.
- Whether SSBG's backup schedule (weekly on Tuesday, kept 30 days) is also the product default.

Decided 2026-12-10 (plan.md section 9, NM-24 and NM-26):

- **System admins.** A "System admins" page at `/admin/people`: pick from the club's members who have an account, add or remove. API `PUT /api/admin/system-admins/{personId}` and `DELETE` on the same address; MCP tools `add_system_admin` and `remove_system_admin`. A caller who is not a system admin is refused with 403 `not-system-admin`. There is always at least one system admin. The role lives in Membership, and every change is audited.
- **Slice.** Import, Export and Backup (the pages, restore, and the scheduled backup worker writing to blob storage) are all slice 1, so that end-to-end test scenarios can be run.
- **Backup schedule.** How often backups run and how long they are kept is a setting the system admin chooses on the Backups page, with its API operation and MCP tool named like the other backup ones. SSBG's values are weekly on Tuesday, kept for 30 days; SSBG's values are not product defaults unless Martin says so.
- **Designs first.** The System admins, Import, Export and Backups pages are new; none is built until Martin has approved its design.

## Selection modes

A selection mode is a named preset of four stages. Each stage is an extension point with interchangeable strategies, and each strategy has its own settings, so a club can pick a preset, change its settings, or compose its own. The club sets a default mode; each series and each game night can choose any other mode, so one club can run a Democracy night on Monday and a different mode on Thursday. Selection runs the stages in order and owns their phases; GameNights only supplies registrations and check-ins, and Seating writes the seats. Voting only collects ballots: each game's points are just a view of them (shown to organisers on the Build tables screen and to hosts for their own games), and no game is chosen until stage 4, table building, where the games that run and the seats are decided together, so players end up at tables their own votes earned.

| Stage | Extension point | Strategies |
| --- | --- | --- |
| 1. Host selection | `HostSelectionStrategy` | Open host call (was Volunteer) · Raffle · Elected · Rota · None |
| 2. Game offering | `GameOfferingStrategy` | Host picks (up to N games, optional time limit) · Curated by organiser · From requests |
| 3. Participant choice | `ParticipantChoiceStrategy` | Ranked choice (up to N, or unlimited) · Approval (tick every game you'd play) · Points bidding · None |
| 4. Table building | `TableBuildingStrategy` (owned by Seating) | By hand · Borda · STV · Players claim seats · Take turns · Optimiser |

Hosts may be voted for or not; games are picked by voting or by hosts; then tables are built.

How the stages fit together:

- **Phases:** the selection mode declares its phases (decided 2026-12-09, confirmed 2026-12-10: Democracy declares Host call, then Voting; strategies do not own or contribute phases, they run inside the mode's phases; one engine for all nights). As first written: each stage strategy declares the phases it contributes (host call, raffle, host pick, voting, claiming), each with an opening trigger (a time or the previous phase closing) and a closing trigger (deadline, quota met, or organiser action). Selection owns every phase's timing and state, including phases a Seating strategy declares, such as claiming. The organiser dashboard draws the night's timeline from the declared phases, with close early, extend and reopen on each, so no screen is written for one mode's steps. Each series and night chooses how each phase, and registration, closes (decided 2026-12-09): when the organiser decides, which is the default and SSBG's way, or on an automatic schedule. No close time is fixed in code or shipped as a default; a phase that follows another opens when that one closes.
- **Compatibility:** each strategy declares what it needs and what it provides. For example, Players claim seats needs hosts and games from earlier stages. The ballot type and table building are separate choices: a ballot type only rules out the strategies that need a different ballot. By hand works with any ballot or none; Borda and STV need stack-ranked ballots; Players claim seats needs no ballot. STV is not held back by the rank limit: when STV is chosen or run on a night whose maximum ranks is 3 or fewer, the organiser is warned that it will likely leave many people unseated, and is pointed to raising the limit. A club's combination is checked when saved, so an unworkable mix can't be published.
- **Settings:** each strategy declares a typed settings record with defaults. Later, the settings screen is generated from it, so a new strategy brings its own settings without new UI work; the first release has hand-built screens for its fixed stage combinations. Nothing a club might reasonably vary is hard-coded (see Settings below). Each game night keeps a snapshot of its settings when it opens, so a change applies from the next game night. The settings screen leads with the preset and a plain-language summary; advanced settings are collapsed and validated as they are typed.
- **Per game night:** a game night's mode and settings come from its series (or, for a one-off night, are set on the night), which start from the club's defaults; the organiser can change them for that night until it opens, when they are snapshotted. Once a night is open its mode is fixed; within it the organiser can still close, extend or reopen phases, change a setting the strategy marks as changeable while open, override any registration, choice or seat, and preview and use any built table building strategy the collected ballots allow, offered by the night or not (T254, approved 2026-12-11). A night offers several table building strategies with one as its default, not a single fixed one: the organiser can run more than one and compare the drafts, and can switch to STV once voting has closed (STV is unavailable when the collected ballots contain OK marks (approved 2026-12-11, T254)). The night also starts from the organiser's standing list of placement rules, and the organiser can change that night's list (which rules are on, and their order) before building tables. To switch mode, the organiser cancels the night and creates a one-off night in its place.
- **Outcome:** whatever the combination, the result is the same: the games that run and a seating plan.

### Democracy

Open host call → host picks (up to 3) → ranked choice (up to 3, matching the sheet) → table building, with By hand as the default and Borda and STV also offered, as a draft the organiser adjusts and publishes (decided 2026-12-09, replacing the same day's earlier decision that Borda was the default). This is the club's current process; both limits and the table building strategies are settings.

1. **Register:** members register for the game night; registration, not voting, holds a place; check-in on the night records attendance. A game night has no capacity limit unless the club sets one, so by default no registration is refused; where a limit is set, registrations beyond it join the reserve list (see Game nights, attendance and reserves).
2. **Host call:** any member nominates up to N games to host (default 3) and marks one as preferred. Each nomination records whose copy is coming. Proposed rules:
   - A host runs at most one game; the preferred game wins a tie between their nominations.
   - Two hosts may nominate the same game, which at SSBG normally happens only at the organiser's request (see Other owners under Table building); if it draws enough votes for two tables, both run, otherwise the host with the better-supported other nomination runs that one.
   - A host can set their own minimum and maximum players, defaulting to BGG's range without being limited by it, and note expansions.
   - Each nomination has a teaching choice (decided 2026-12-09; see Teaching under Games, library, hover card and ranking): "Watch a video" by default, which the host can change to "Willing to teach" or "Must watch a video". It is a suggestion to players and is never enforced.
   - Nominations can be withdrawn or swapped until voting closes; votes on a withdrawn game move to the voter's next choice.
3. **Vote:** participants rank their top K (default 3) and mark any other game OK or no. Only on a night that starts as STV are the OK and no marks hidden: voters list just the games they want, in order, and are never made to rank them all. Voting only collects ballots; no game is chosen while it is open or when it closes. Votes can be changed until voting closes. For each game they list, a voter can also say "Needs a teach" or "Knows the game" (decided 2026-12-09; optional, unanswered by default; see Ranked choice). Hosts vote too: a host's picks default to their own nominations, preferred game first, and count as their ballot until they change them. Hosts mostly vote for their own games, but it is not mandatory: they can then choose others (decided 2026-12-09). A host can see the points for their own games (decided 2026-12-09), and how many of their likely players said "Needs a teach"; if none of a host's games runs, they are seated by their own votes. A host can mark "happy to play instead", which lets table building drop their game to balance tables. Participants who don't vote are placed last by Borda's seating step, by their ranking algorithm; under STV and By hand they go on the unseated list for the organiser.
4. **Build tables (not a phase):** once voting has closed, the organiser opens the Build tables screen, which always shows each game's points and its voters, whatever the strategy. They build tables with the night's default strategy (By hand in Democracy) or another it offers, on the seating snapshot (what hosts offered and what people chose). The strategy decides the games that run and seats everyone in one pass, and its result is a draft. Whichever strategy runs, the placement rules the organiser chose apply on top of it (see Placement rules): the draft shows each seat's warnings and hints and lists anything the strategy could not satisfy, and the organiser can override any rule on any seat. The organiser decides how many games run (decided 2026-12-09): a strategy proposes a number in its draft, and the organiser sets or changes it on the Build tables screen and builds again, up to the night's table limit where the club has set one; games need not run with full tables. The organiser can run more than one strategy, compare the drafts with the table analyses, pick one, adjust it, preview what each member will see, and publish. Tables stay a draft, unseen by members, until the organiser clicks Publish, and the click sends the notices; there is no timed undo. Later changes stay a draft until Publish is clicked again, which notifies only the people whose seat changed. If no organiser publishes by the deadline, the club can choose to auto-publish the draft.
5. **After publishing (not a phase):** changes follow these proposed rules:
   - **Swap:** two players agree a swap in the app, or a player moves to an open seat; both happen without approval until the day-of cut-off.
   - **Cancel:** the seat goes to the first person on the reserve list, who has a set time to accept.
   - **Host withdraws:** another owner of the game can take over; otherwise the table's players get their next choice and the organiser re-publishes.
   - **Table below minimum:** the organiser is alerted with options: fill from reserves, merge with another table, or swap the table's game for one that fits.
   - **On the night:** after the cut-off, open seats are shown to walk-ins and late registrations.

### Sortition

Raffle hosts → host picks (exactly 1 game, time-limited) → no ballot → Players claim seats, with anyone left at the cut-off placed by the strategy its settings name.

1. **Register:** as in Democracy; only registered participants enter the draw.
2. **Raffle:** hosts are drawn by weighted lottery. Each attendance since a member last hosted adds a ticket; being drawn resets their tickets to 1. The number of hosts drawn is participants divided by the club's average table size (default 4), rounded up (participants here are those who are Going; a Maybe is not counted, proposed 2026-12-09, to confirm). Only members who have switched on "Volunteer as Table Host" are in the draw (decided 2026-12-09): it is the opt-in to the host raffle, and it belongs to the Raffle host selection strategy, not to every club. Raffle adds the switch to every member's profile when the club uses it (a series or night whose mode draws hosts by raffle), as a strategy adding its own member setting; a club that does not use Raffle shows no such switch. A name-only member has no profile: they opt in on the club link, beside registering, or an organiser sets it for them. The switch is off until the member turns it on, and Raffle keeps it in its own data. Members who have opted in can still opt out of hosting for a week.
3. **Host pick:** each drawn host picks exactly one game they can bring, because they host one table, within a time limit set by the club (default 24 hours), and is notified when drawn. Declining or timing out keeps their tickets and passes the place to the next name in the draw. The two strategies never reference each other: the game offering strategy publishes HostPickDeclined or HostPickTimedOut, defined in Selection's Slots contract, and the host selection strategy handles it.
4. **Claiming:** a notice goes out when claiming opens. Participants claim seats up to each game's player count and can change their claim until the cut-off. A claim that would break a hard placement rule is refused with a reason, and a soft rule shows as a hint (see Placement rules); an organiser can still seat the person there. Anyone unclaimed at the cut-off is placed by the table building strategy chosen in the settings of Players claim seats, from those that need no ballot. The default is By hand: they go on the organiser's unseated list (decided 2026-12-09), so being offline at opening never leaves a member forgotten.

The raffle is pure domain logic with an injected random source, so draws are repeatable in tests and auditable afterwards.

**Raffle tickets are visible (decided 2026-12-09).** The raffle must be seen to be fair, so the promise in the risks table, "publish the ticket counts", is a requirement of the Raffle host selection strategy:

- **Your own tickets:** each member sees their own ticket count, on the game night page of a night that draws hosts by raffle, at any time.
- **How hosts are drawn:** that page explains the draw in plain language, from the Raffle strategy's own "How it works" sentence and its settings (how many hosts are drawn, a ticket for each attendance since last hosting, back to 1 after being drawn). No shared screen writes the explanation itself.
- **Everyone's tickets, once the draw is done:** when the draw has been made, the night page shows every entrant's ticket count as it stood at the draw, with who was drawn. Before the draw a member sees only their own.
- Proposed, to confirm: names are shown as elsewhere on the night page, by first name; a name-only member sees their own count through the club link, by the name their browser remembers; and the counts shown after the draw are the ones kept with the RaffleDrawn record in the audit trail, so the page and the audit trail cannot disagree.

### Ranked choice

Ranked choice lets members rank as many offered games as the club allows; the limit of 3 comes from the sheet's three vote columns and is a setting, not a rule.

- **Limit:** "up to N" (default 3, matching the sheet) or unlimited, with at least 1. Fuller rankings give table building more to work with, so fewer people are seated at games they didn't choose.
- **Unranked games:** every offered game is in one of three states: ranked, OK (would play) or no (won't play). Games left unmarked are neither OK nor no and score nothing; when none of a member's chosen games runs, their want-to-play list is the backup and the organiser has the final say. This replaces the sheet's free-text "also happy to play" comments. The app collects no free-text comment (decided 2026-12-09): special arrangements go by private message to the organiser, outside the app. A night that starts as STV hides the OK and no marks: its ballot is the stack-ranked list of wanted games only.
- **"Needs a teach" or "Knows the game" (decided 2026-12-09):** for each game a voter lists (ranks, or marks OK), they can say "Needs a teach" or "Knows the game". It is optional and unanswered by default, and it works with or without an account, on every night, STV nights included. The voter always chooses: the app never sets the answer for them, and an organiser acting for a member sets it only as that member's proxy.
  - **Help for signed-in members (later releases):** beside the choice the app can offer what it knows, how many times they have played the game and how long ago, for example "played twice, last 5 years ago", possibly with a suggestion such as "you may want a teach". It comes from play history and, where the member has linked BGG, their BGG plays, so it arrives with those (release 3 for play history; reading BGG plays is not yet planned in any release). It is an offer only. Name-only members get no offer, as the app holds no plays for them.
  - **What it is used for:** a host sees how many of their likely players (the people who listed the game, and after publishing the people seated at it) need a teach, as a count; Voters by game and the Build tables screen show each voter's answer to organisers; the soft placement rule Players who need a teach at teaching tables prefers seating them where the host chose "Willing to teach"; and it can feed the gentle time hint, since a teach is then likely (see Fitting the night). It changes no points, chooses no game and blocks nothing.
  - **Who sees it:** the voter, organisers, and the game's host as a count. It is not shown beside people's picks on the game night page or with the published tables on the club link.
- **Counting:** voting only collects ballots. They are assessed later, at table building, by whichever strategy the organiser runs: By hand, Borda or STV (see Table building). No game is chosen at voting time; each game's points are a view of the ballots, not a result (see Points and Voters by game). The same ballots can be run through more than one strategy.

### Host suggestions

When offering games, a host sees suggestions from several sources, each a strategy of `HostSuggestionSource` in Selection. Selection's use case gathers the host's games, requests, tastes and plays through published queries into a suggestion snapshot, so each source stays a pure rule. A source ranks the host's own games, plus requested games they could borrow, with a one-line reason. The club chooses which sources are on; the host can hide any.

| Source | Suggests | Data |
| --- | --- | --- |
| Requests | Games members asked for, with "me too" counts | Game requests |
| Most popular | The host's games the club rates or votes for most | Club ratings, past votes |
| Shelf of shame | Owned games never played | BGG or in-app plays, club play history |
| Fits tonight | Best predicted enjoyment for those registered so far | Participants' ranking algorithms |
| Not seen lately | Well-liked games not played at the club recently | Play history |
| Right size | Best at the expected table size and fits before closing | Best player count, playing time |
| Newcomer-friendly | Light, quick-to-teach games when new members are registered | Weight, attendance |
| New on the shelf | Recently added to the host's collection | Collection dates |

### Settings

Every value a club might reasonably vary is a setting with a default; none is fixed in code.

| Scope | Setting | Default |
| --- | --- | --- |
| Democracy: phases (a setting of the mode; there is no registration phase, decided 2026-12-09) | How nominations (host call) and voting close | When the organiser decides (manual; SSBG's way). A series or night may instead set a scheduled close, a weekday and time on a series or a date and time on a one-off night; no close time is a built-in default |
| Host selection: Open host call (was Volunteer) | Games each host may run | 1 |
| Host selection: Raffle | Hosts drawn | Participants ÷ average table size, rounded up |
| Host selection: Raffle | Tickets per attendance; ticket value after hosting | 1; 1 |
| Host selection: Raffle | Weekly opt-out allowed; declining keeps tickets | Yes; yes |
| Host selection: Raffle (each member) | "Volunteer as Table Host": the member's opt-in to the host raffle, on their profile; on the club link, or set by an organiser, for a name-only member | Off. Shown only when the club uses Raffle |
| Game offering: Host picks | Games per host; time limit to pick | Up to 3 in Democracy; exactly 1 in Sortition, where each drawn host hosts one table. No time limit; 24 hours in Sortition |
| Game offering: Host picks | Duplicate nominations allowed | Yes |
| Participant choice: Ranked | Maximum ranks; minimum ranks | 3; none to sign up: a person may sign up with no picks (decided 2026-12-09; it was 1) |
| Participant choice: Ranked | OK and no marks | Shown; hidden only on a night that starts as STV |
| Table building | Strategies offered; the default | Democracy: By hand, Borda and STV, with By hand the default (decided 2026-12-09; Borda was the default earlier that day). Sortition: Players claim seats |
| Table building: points (shown on the Build tables screen under every strategy, and used by Borda) | Points per rank; points for a game marked OK | 3, 2, 1 for 1st to 3rd and 0 for 4th and lower; 0.5 for OK, 0 unmarked. These are SSBG's confirmed Vote Stats values; another club may set its own. The club's values are the defaults; the organiser can customise them for a night, and the night's values are snapshotted with its settings (decided 2026-12-09) |
| Table building: STV | Seat limit per game (the quota); final tie-break; low-rank warning | The game's maximum players; a seeded draw, logged; warn when the night's maximum ranks is 3 or fewer |
| Table building: Players claim seats | Strategy for anyone unclaimed at the cut-off | By hand: they go on the organiser's unseated list |
| Placement rules | Which rules are on, and their order | Set by the organiser in the organiser's admin section, as the standing list; the organiser can override it for a night. Decided 2026-12-09: Keep-apart pairs, Newcomers off heavy games and Newcomers at teaching tables are on, in that order, on a new deployment |
| Placement rules: Keep-apart pairs | The pairs to keep apart | None; an organiser adds and removes pairs on the rule's admin page, and only organisers see them |
| Placement rules: Newcomers off heavy games | Weight limit | BGG weight 3.0 |
| Placement rules: Fairness | Weeks to look back | 4 |
| Game offering: Host picks | Teaching choice of a new nomination | "Watch a video"; the host can change it to "Willing to teach" or "Must watch a video" |
| Table building | Auto-publish and its deadline (later) | Off |
| Club | Average table size; capacity limit | 4; none (unlimited). A club may set a limit, for the club, a series or one night |
| Club, series or night | Standing open table (decided 2026-12-09): a table with no host and no game that any registered participant can join | Off (proposed, to confirm). Usable in any selection mode |
| Club | Maybe answer (decided 2026-12-09): lets people answer Maybe as well as Going or Can't make it | Off: people register (Going) or withdraw, as before |
| Host selection: Raffle | Ticket counts shown (decided 2026-12-09) | Always: a member's own at any time, everyone's once the draw is done. Not a switch |
| Table building | Number of games that run | Proposed by the strategy in its draft; set or changed by the organiser on the Build tables screen, up to the table limit where one is set |
| Club | Table limit | None: as many tables as the club likes. A club may set one (for example 10), per series or night. It caps the number of games that run, never the players per game |
| Club | Reserve accept time; day-of cut-off | 12 hours; set by club |
| Club | Teach allowance (used only for a gentle hint; nothing about teaching or time is enforced); forecast visible during voting | Set by club; club choice |
| Club | Newcomer nights: how many of a person's first game nights flag them as a newcomer automatically | 3. An organiser can mark or unmark anyone |
| People | Account retention | 2 years |

Each setting has one owning module. Host selection, game offering, participant choice, phase lengths (claiming included) and vote limits are Selection's; the table building strategies, their settings and auto-publish are Seating's, and so are the placement rules, each rule's settings and each rule's own data; the newcomer mark and the number of newcomer nights are Membership's; account retention is People's; the other Club rows are Membership's club settings, which other modules read by query.

### Possible presets

These use the same four stages and need no other module to change.

- **Electoral College:** members vote for hosts; elected hosts pick the games. Host ballots are counted when the host vote closes, before table building, because the elected hosts must then offer games: the one accepted exception to assessing ballots only at table building. Elected hosts are not in the first release.
- **Curated:** the organiser or a theme-night curator picks every game; participants rank them.
- **Rota:** hosts take turns from a fixed rota.
- **Auction:** participants get points each week and bid them on games; unspent points carry over.
- **Take turns:** participants pick seats in turn, those who missed out recently first.
- **Matchmaking:** no hosts; tables are formed from members' tastes, then an owner is asked to bring each game.
- **Open tables:** hosts list games and players join any table, with no vote, by Players claim seats.

## Games, library, hover card and ranking

Games are stored once in the Games module, with an internal GameId and the BGG id as a reference, filled from BGG through an adapter and refreshed on a schedule, never on page load.

**BGG integration**

- Members link a BGG username; Library imports their collection (owned, want to play, ratings) through the `IMemberCollectionImport` port, and Games looks up game details through `IGameReference`.
- A host nominates from their owned games, or searches BGG for anything else.
- Requests queue through one throttled worker that respects BGG rate limits and retries on HTTP 202 ("try again shortly"). Collection sync goes through the same queue and lease as every other BGG call (see Sync and BGG's rate limits, below).
- Cached per game: name, image, player count, best player count, playing time, weight, mechanics, description, BGG rating, game types (BGG's subdomains, from the `stats=1` family ranks: Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, Children's; added 2026-12-11, T248).
- **Offered games:** the game night page and the vote screen can be searched by game, host or player, filtered by weight band, game type, host and mechanics (several choices in each), and sorted by most wanted, host or name. Each game links to its BGG page, shows its game type chips ("Unclassified" for a BGG game with none; a game not on BGG takes the types its host gives it) and shows its mechanics and description on hover or focus, and on a tap on a phone. Each also shows its host's teaching choice, with the tutorial link when there is one.
- The venue's closing time filters out games whose playing time won't fit.

**Club library and game requests**

- **Library:** the union of members' owned games, imported from BGG (refreshed with each import) or built in the app. Each game lists its owners; members choose whether their collection is shown.
- **Browsing:** filter by player count, playing time (fits the venue), weight, game type and mechanics, and sort by the viewer's ranking algorithm. Also search by name and filter by owner (added 2026-12-09); each game shows its owner or owners, or a count that opens the list when there are many.
- **Built for a large library (decided 2026-12-09):** the library is built by syncing members' BGG collections, and SSBG's holds about 2,730 games, so nothing in it may assume a short list.
  - **Paging:** the library is always read a page at a time (proposed default 50 games), with the total count. No screen, MCP tool or query loads the whole library, and the Blazor Server circuit holds only the page on show.
  - **Search and filters run in the database,** not in the page: name search, player count, playing time, weight, game type, mechanics and owner are indexed columns or indexed link rows in Library's own read model, one row per game with its filter fields and owner count, kept up to date by CollectionImported and GameUpdated. Typing in the search box waits a moment before it queries.
  - **Sorting by the viewer's ranking algorithm** orders the filtered set, not the whole library in memory: rule-based rankings are worked out per game when a member's ratings or the game's details change, and read with the page.
  - **Owners:** owners are link rows (game, member), so "who owns this" and "games this member owns" are both index reads; a member who hides their collection is left out of both, and a game whose every owner is hidden is not listed.
  - **Images** load lazily, from BGG's addresses, a page at a time.
  - **A measure to hold to (proposed):** a library page of 50 from 3,000 games, with any filters, answers in under a second on the deployed App Service B1 with SQLite; a performance test seeds 3,000 games to check it.
- **Sync and BGG's rate limits (decided 2026-12-09):**
  - **One queue, one lease.** A collection import is a queued job, never a call made while a member waits: the member sees "import queued", then progress, and is told when it is done. Every BGG call, imports included, goes through the one leased worker at the deployment's pace (at most one request every 5 seconds today), so the library cannot push BGG harder than a single nomination search does.
  - **BGG says "try again shortly".** A collection request that answers HTTP 202 is put back on the queue and retried with a growing wait; 429 and errors back off longer. A job that keeps failing is parked and shown to the member and to organisers, and the last good import stays in the library.
  - **Details in batches, and only what is missing.** A collection import brings game ids; details are fetched only for games not already cached or stale, several games per BGG request where its API allows, behind nominations and searches in the queue, so a host searching on Tuesday never waits for a sync. A game whose details have not arrived is listed with its name and "details on the way".
  - **Size of the job (estimate).** A first sync of about 2,730 games, at one request every 5 seconds and 20 games a request, is about 140 requests, roughly a quarter of an hour, once. After that the nightly sync asks for each linked member's collection once (tens of requests at SSBG) and fetches only new games.
  - **Refresh is spread out.** Cached details go stale after 7 days. Stale library games are refreshed a share each night, oldest first, so a 2,730-game library never falls due at once; games offered for an open night are refreshed first.
  - **Nightly sync is staggered** across members, and a member can ask for their own import at any time, limited to one queued job per member.
  - **A member unlinks BGG or hides their collection:** their owner rows go at once; games with no owner left drop out of the library, and the cached game details stay in Games for other uses.
- **Requests:** a participant requests a game for a game night, from the library or anywhere on BGG. Other members can add their support ("me too").
- **Want to play:** each member has a standing want-to-play list in the app, kept by Library (decided 2026-12-10 as built, T240; it was Tastes's). Games marked "want to play" in their linked BGG collection are added to it automatically and kept in sync with each collection import: a game removed on BGG is removed here too. Games added in the app stay until the member removes them. The club's want-to-play counts feed the request signals and the Requests host suggestion. Members can turn the BGG sync off.
- **Routing:** the owners are notified. An owner can take up a request by nominating the game with the request attached, in modes that have nominations; otherwise it stays open as a wish.
- **Signals:** request and support counts show in the host call, so hosts see what people want before they nominate.

**For sale (decided 2026-12-09)**

Members sell games to each other today by posting in WhatsApp. The app gets a For sale section: a list of games club members want to sell. The details below were proposed, and Martin accepted them all as decided on 2026-12-09; only what BGG's marketplace allows is still to check (task T187).

- **Who can list:** everyone, name-only members included, through the club link; no account is needed (principle 1).
- **What a listing holds (keep data small, principle 4):** the game (a BGG game, found as when nominating), a price or "offers", its condition, a short note, and the seller, shown by first name. Nothing else: no address, phone number, email or photo. The condition is one of BGG's five (New, Like new, Very good, Good, Acceptable), so an imported BGG listing reads the same way.
- **Contact happens outside the app.** The buyer finds the seller as members find each other now, in the club's WhatsApp group, at a game night or through an organiser. The app sends no message between them: conversation stays in WhatsApp (see Notifications and scheduling).
- **No payments.** Payments are out of scope for the app: buyer and seller deal with each other directly, and the app takes no money, holds none and records no sale price.
- **Who sees it:** anyone who has the club link or is signed in as a member, as with the game nights. A visitor on the public club page, without the link, does not. Sellers are shown by first name only.
- **Removing a listing:** the seller marks it sold or removes it; an organiser can remove any listing. A name-only member's listing can be changed through the club link, like their other entries, and an account holder's only by them or an organiser. Each change through the club link is in the audit trail.
- **Listings expire:** after 60 days a listing drops off the list unless the seller renews it, so the list never fills with games sold long ago. The period is a club setting. A sold listing goes at once.
- **BGG's marketplace, for members who signed in and added their BGG username:** BGG has its own marketplace, GeekMarket (https://boardgamegeek.com/market). The app shows what such a member has for sale or trade on BGG beside the club's own listings, and links to it. What BGG exposes decides how much of that can be shown; none of this has been tried against BGG, so each point is to confirm:
  - **"For trade" in the collection:** BGG's XML API returns the games a user has marked for trade in their collection, where the collection is public. This is the same collection read the library sync already makes, so it is the part most likely to work. The app shows those games as "For trade on BGG", with no price, linking to the game on BGG.
  - **Listings for one game:** the XML API can return a game's marketplace listings (price, condition, notes and a link). To confirm: whether it still returns current GeekMarket listings, and whether a listing names its seller. If it does not name the seller, a member's own listings cannot be picked out of it.
  - **A user's own GeekMarket listings:** no public, documented API for these is known. Until one is confirmed, the app does not import them.
  - **Fallback, always available:** a link out. For a member with a BGG username the For sale section links to their GeekMarket listings on BGG, and each game links to its marketplace page on BGG. The exact addresses are to confirm.
  - **Throttled like every BGG call:** anything read from BGG for this goes through the one leased, throttled BGG queue (see Sync and BGG's rate limits), with the collection sync, never when a page loads, and behind nominations and searches.
  - **BGG's terms:** to confirm that showing BGG marketplace data is within the XML API terms each deployment accepts; if it is not, the app only links out.
  - A member can turn the BGG part off, as they can hide their collection. A name-only member has no BGG username, so they have in-app listings only.
- **Where it lives:** Library owns sale listings, beside collections and game requests; the game's details come from Games. Where listings come from is an extension point, Sale listing sources (see Extension points), with two strategies: In-app listings, and BGG GeekMarket, which reaches BGG through a driven port. A club can turn the BGG source off.
- **When:** release 2, with the library. It is not in the first slice.

**Copies, game details and members without BGG**

- **Copies:** each nomination names the copy and who brings it: the host's own, another member's (with their agreement), or a club copy. SSBG owns a small selection of games that members can borrow (a loan).
  - **Club copies and loans:** organisers add club copies to the library under the club's name (no BGG account needed). A member borrows a copy with a due-back date and returns it; the library shows each copy as available, on loan (to whom, due when) or reserved for a game night. A host can reserve a club copy for the night they nominate it, and overdue loans are flagged to organisers.
- **Player counts and expansions:** BGG's counts are the default; the host can narrow them and note expansions on the nomination.
- **Fitting the night:** playing time is checked against the time left before closing, plus the teach allowance (club setting) when the host is "Willing to teach" (changed 2026-12-09: the allowance was added for every game). The result is a gentle hint, for example that a long game plus a teach may not finish. It never blocks, and the host need do nothing about it. Voters' teach answers can feed the hint (decided 2026-12-09): where likely players said "Needs a teach", a teach is likely, so the hint says how many need one; the allowance itself is still added only when the host is "Willing to teach".
- **Teaching (decided 2026-12-09):** at SSBG today, players watch a video to learn a game unless the host says otherwise. So each nomination has a teaching choice, set by the host or by an organiser for them:
  - **"Watch a video"** (the default): players learn the game from a video before the night; the tutorial link, when the host gave one, is that video.
  - **"Willing to teach"**: the host will teach the game at the table.
  - **"Must watch a video"**: a tag saying the host will not teach, so players should arrive knowing the game.

  It is a suggestion only and is never enforced: no one is stopped from voting for, claiming or being seated at a game, and nothing checks that a video was watched. The tutorial link stays optional under every choice. The teaching choice shows wherever the game does: on the game itself, the vote screen, the game night page, the Build tables screen and the published tables on the club link. The Newcomers at teaching tables placement rule prefers tables whose host chose "Willing to teach", and so does Players who need a teach at teaching tables, for voters who said "Needs a teach" for that game. The host sees how many of their likely players need a teach, which helps them choose.
- **No BGG account:** linking BGG is optional, and many members won't. Members who don't link can build a collection in the app (searching BGG's catalogue to add games) and log plays in the app (stored by Play history), so they can host, appear in the library and get host suggestions. No screen assumes a BGG account, and every game in the app is a BGG game, so nothing is entered by hand. Members can rate games in the app; those ratings are stored in Tastes and used by every ranking algorithm, alongside BGG ratings where both exist.

**Hover card**

One compact card per game, in three rows:

1. BGG summary: image, players (best), time, weight, BGG rating
2. Who's at this table: each participant's own BGG rating and private notes, where they have shared them
3. The viewer's predicted score from their chosen ranking algorithm, with a one-line reason

**Ranking algorithms**

Each participant picks the algorithm that orders the offered games for them. Each one is a strategy of `RankingStrategy` in Tastes: it takes a participant and a list of games, and returns a ranked list with a score and reason per game.

| Algorithm | Ranks by | Needs |
| --- | --- | --- |
| BGG community | BGG average rating, adjusted by weight preference | Nothing |
| My ratings | The participant's own BGG rating; unrated games after | Linked BGG account |
| Similar to my favourites | Overlap of mechanics, designers and weight with their top-rated games | Ratings |
| Friends' ratings | Ratings from other club members, weighted by taste similarity | Club ratings |
| Taste model | A model trained on the participant's own ratings | 30 or more ratings |
| Not played yet | New-to-me first, then rating | Play history |

The taste model can reuse the prediction model in this repository (`systems/prediction`), optional and off by default, wrapped behind ITasteModel.

## Table building

The Build tables screen: 
[board 16](design-canvas/BuildTables.dc.html)
; board 9 (
[Seating.dc.html](design-canvas/Seating.dc.html)
) is the earlier Seating page it replaced.

Table building is stage 4 of every selection mode, and Seating owns it. It decides the games that run and seats everyone in one pass, so each player ends up at a table their own votes earned. Voting only collects ballots; no game is chosen before table building. Each way of building tables is a strategy of `TableBuildingStrategy`: it works only on a `SeatingSnapshot` and produces a draft. Organisers always have the final say: they adjust any draft and publish it.

| Strategy | Ballots it needs | How it builds tables | When |
| --- | --- | --- | --- |
| By hand | Any, or none | The organiser picks the games that run and seats everyone | First slice |
| Borda | Stack-ranked | Points per rank pick the games that run; players are then seated in rounds by their own choices | First slice |
| STV | Stack-ranked | A single transferable vote count in which a game's seat limit is its quota, and the voters left backing a game are its players | First slice (decided 2026-12-09; first planned for the second) |
| Players claim seats | None | Each host brings one game and participants claim the seats themselves (Sortition) | Second slice |
| Take turns | None | Participants pick seats in turn, those who missed out recently first | Later |
| Optimiser | Stack-ranked | Seating stated as an assignment problem (maximise total preference, subject to seat limits and minimum counts) and solved with Google OR-Tools, which has a .NET package, behind `ISeatingSolver` | Later |

**Ballot and strategy are separate choices.** A ballot type only rules out the strategies that need a different ballot, so stack-ranked voting with By hand is valid.

**Several strategies, one default.** A night offers several table building strategies with one as its default, not a single fixed one. The organiser can preview and use any built method the collected ballots allow, offered by the night or not (T254, approved 2026-12-11), run more than one, compare the drafts with the table analyses and adopt one. A night can switch to STV once voting has closed; STV is unavailable when the collected ballots contain OK marks (approved 2026-12-11, T254).

**STV and few ranks.** STV is not restricted by the rank limit. When STV is chosen for a night, or run on one, whose maximum ranks is 3 or fewer, the organiser is warned that STV will likely leave many people unseated, with a suggestion to raise the limit. The organiser can go ahead and place the unseated by hand.

**Points and Voters by game** (organiser feedback; points added 2026-12-09): organisers look at everything while seating, the points and who voted. So the Build tables screen always shows, under every strategy and By hand included, each offered game's points, worked out from the ballots with the club's points per rank (as the sheet's Vote Stats tab does), and the organiser can open any game and see everyone who voted for it, with each person's rank for it, those who marked it OK, each voter's teach answer ("Needs a teach", "Knows the game" or unanswered; added 2026-12-09), with a count of those who need a teach, and whether they are already seated, and seat them from there. This replicates how organisers sort tables from the sheet today. The points are a view: they choose no game and seat nobody. A host sees the points for their own games on the game night page.

**Other owners** (decided 2026-12-09): two hosts bringing the same game normally happens only at the organiser's request. Beside a game with more voters than it can seat, the Build tables screen lists the other members who own it, from the club library, so the organiser can ask one of them to host another table. The library is release 2, so this list arrives with it; until then nothing is listed.

**No free-text comments** (decided 2026-12-09): the app has no comment field. Special arrangements are made by private message to the organiser, outside the app. OK marks stay.

**Placement rules replace "rules every strategy keeps" (decided 2026-12-09).** Rules about where a person may or should sit (keep-apart pairs, newcomers, fairness and, later, sit-with and mixing) are no longer written into each strategy. They are the Placement rules extension point, which Seating owns and applies on top of whichever strategy runs, so no strategy has its own copy; see Placement rules below. What stays here are the rules about tables and games, which every draft keeps.

**Table rules every draft keeps.** A host is seated at their own game and runs at most one game; when two of a host's nominations could run, their preferred one does. The organiser decides how many games run (decided 2026-12-09): a strategy proposes a number in its draft, the organiser sets or changes it on the Build tables screen, and within the night's table limit where the club has set one. A club may set a table limit (for example 10 tables), per series or night; with none, it runs as many tables as it likes. A table limit caps the number of games that run, never the players at a table: one table can host a game for 6 or more, so it is not a seat limit (corrected 2026-12-09, replacing "the venue's tables are a guide, not a limit"). The number of hosts does not fix the number of games. Games need not run with full tables. No table exceeds its maximum. Two hosts may bring the same game as two tables. A table below its minimum, or anyone left unseated, is a warning to the organiser, not a block.

Inputs, all from the SeatingSnapshot: participants and their ballots (ranked games, and games marked OK where the night has them), rule-based rankings (each member's chosen ranking algorithm, never the taste model) for members who didn't vote, newcomer flags, game weights, the offered games with min, max and best player counts, hosts (always seated at their own game), the number of games to run when the organiser has set one, the night's table limit where the club has set one (it caps the number of games, never the players per game), each offered game's teaching choice, the placement rules that are on for the night, in the organiser's order, each with its settings and its own data, and optionally play history, so an organiser can choose to mix people who rarely play together (the Mixing rule, later). Keep-apart pairs, the newcomer rules, sit-with requests and recent fairness are no longer rules written here or in any strategy: each is a placement rule (decided 2026-12-09). That also settles how STV's count applies them, which was an open question; see Placement rules.

### By hand

The organiser picks the games that run from the offered games, each as a table with its host, and seats everyone from the unseated list and from Voters by game. It works with any ballot or none. It replaces the earlier idea of a "Manual" vote scoring, which is dropped. Placement rules show on each seat as the organiser works: a warning where a hard rule is broken, which the organiser may override, and a hint for a soft rule (see Placement rules).

### Borda

Stack-ranked ballots only. Borda is a table building strategy, not just a view of the votes. Its default points match the sheet's Vote Stats tab, confirmed for SSBG on 2026-12-09: 1st choice 3 points, 2nd 2, 3rd 1, 4th and lower 0, 0.5 for a game explicitly marked OK (the sheet scores a comment mention 0.5) and 0 for an unmarked game. The points per rank are settings, and another club may set its own: the club sets the defaults, and the organiser can customise them for a night, as night-level settings snapshotted with the night (decided 2026-12-09). Points are totalled per game, which favours broadly liked games; they are the same points the Build tables screen shows under every strategy. Borda then builds the draft:

1. The games that run are the highest-scoring ones, up to the number of games the organiser has set, dropping any that can't reach their minimum player count. When the organiser has set no number, Borda proposes one in its draft (by default, participants divided by the club's average table size, rounded up), and the organiser can change it and build again.
2. Seat each host at their own game.
3. Seat participants in rounds: everyone's first choice where seats remain, then second, then third, then games marked OK, then the game closest to their taste by their ranking algorithm. A seat a hard placement rule blocks is skipped, and the person tries their next choice; where more people want a seat than remain, the soft placement rules order who gets it (see Placement rules).
4. Balance tables towards each game's best player count; tables need not be full; flag anyone left unseated.

### STV

Stack-ranked ballots only. On a night that starts as STV, voters list only the games they want, in order: there is no forced full ranking and there are no OK or no marks. It is real single transferable vote, worked from the top:

1. Count first choices: each ballot backs its highest choice still open.
2. A game that reaches its seat limit is set. The quota is the game's maximum players (the host's maximum, or BGG's if none is set). Its surplus transfers to those voters' next choices.
3. Only when no game reaches its limit is the weakest game dropped, and its voters transfer to their next choices.
4. Stop when the games left are no more than the number of games to run and each has its minimum. That number is the organiser's when they have set one; otherwise STV proposes it in its draft, and the organiser can change it and build again.

A surplus moves as whole people, never as fractions. The host stays. Those who ranked the game higher stay: voters who reached it by a transfer move on first. Those with no other open choice stay. After those, the soft placement rules break ties for who stays at a full game, in the organiser's rule order (decided 2026-12-09). Remaining ties are settled by a seeded draw, which is logged so it can be replayed and audited. A person a hard placement rule blocks from a game cannot stay at it: their vote transfers to their next choice, as a surplus vote does (see Placement rules). A voter with no listed game left goes on the unseated list for the organiser. The voters left backing a game are its players, so the result of the count is the draft, and STV shows its rounds on the Build tables screen. Each host's offer is counted as its own table, so two hosts bringing the same game are two tables. STV is proportional, so a few members who all want a niche game can still get a table. The approved 2026-12-11 T254 decision supersedes the earlier ignore-OK rule: STV may preview and run only when the collected ballots contain no OK marks. Incompatible STV stays visible with a reason; preview/adoption refuse it without changing ballots.

### Players claim seats

No ballot. Each host brings one game, and participants claim seats up to each game's player count until the cut-off (see Sortition). A claim that would break a hard placement rule is refused with a reason; a soft rule shows as a hint beside the seat (see Placement rules).

### Placement rules

Decided 2026-12-09. A placement rule is a rule about where a person may or should sit. Placement rules are an extension point that Seating owns, and Seating applies them on top of whichever table building strategy runs (By hand, Borda, STV or Players claim seats), so no strategy carries its own copy of any rule. This replaces the person rules that every strategy used to keep, and it settles how STV applies keep-apart pairs, the newcomer rules, sit-with requests and fairness.

**What a rule is.** Each rule is a strategy of `PlacementRule`, in its own folder `src/Seating/PlacementRules/<Name>/`, with its own settings, its plain-language help and its own organiser admin page. Each rule declares:

- **Its kind:** hard (it must not be broken) or soft (a preference).
- **One check:** would seating this person at this table break or favour the rule? The answer is allow, block or prefer, with a plain-language reason. A hard rule answers allow or block; a soft rule answers allow or prefer. The check is a pure rule on the `SeatingSnapshot`: the person, the table (its game, host and the people already there) and the rule's own settings and data.
- **Its own data,** where it keeps any (for example the Keep-apart pairs rule's list of pairs), in its own tables in Seating. Shared facts are not a rule's data: who is a newcomer is Membership's newcomer mark, which both newcomer rules read from the snapshot.

**Who chooses.** The organiser, not the club's members and not a preset. In the organiser's admin section an organiser turns each rule on or off and puts the rules that are on in order; that is the standing list every night starts from. The organiser can override the list for one night. The order matters for soft rules: an earlier rule outweighs a later one.

**The organiser can always override.** An organiser can seat anyone anywhere, whatever any rule says, hard rules included, on any seat, in any strategy's draft and after publishing (principle 3). The seat keeps its warning so the override stays visible, and it is recorded in the audit trail with the rule's name. A rule never stops an organiser; it stops only what the app does on its own or what a player does for themself.

**How each strategy uses the rules.**

| Strategy | Hard rule | Soft rule |
| --- | --- | --- |
| By hand | A warning on the seat; the organiser may override | A hint on the seat |
| Borda | The seat is skipped and the person tries their next choice | Orders who gets a contested seat |
| STV | The person cannot stay at that game; their vote transfers to their next choice | Breaks ties for who stays at a full game, in the organiser's rule order, before the seeded draw |
| Players claim seats | The claim is refused, with the reason | A hint beside the seat |

A host stays at their own game: a rule never moves a host from it, so where a rule involves the host it is the other person who is blocked or preferred.

**What could not be satisfied.** Anything a strategy could not satisfy is listed on the draft for the organiser: each person a hard rule left unseated, with the rule and its reason, and each soft preference that was not met. A table analysis may report rule breaks too, for example to compare two drafts. Publishing with a hard rule broken is a warning, not a block.

**Reasons and privacy.** The organiser sees every reason in full. A player sees only what the rule's data allows: keep-apart pairs are seen by organisers only, so a player whose claim that rule refuses is told only that the seat is not available to them and to ask an organiser, never who the pair is.

**The first rules.**

| Rule | Kind | What it does | Organiser admin page | When |
| --- | --- | --- | --- | --- |
| Keep-apart pairs | Hard | Two people on the list are not seated at the same table | The list of pairs: add and remove a pair; organisers only | First slice |
| Newcomers off heavy games | Hard | A newcomer is not seated at a game at or above the weight limit (BGG weight, default 3.0; "no 3.0+", corrected 2026-12-09) unless they ranked it | The weight limit | First slice |
| Newcomers at teaching tables | Soft | Prefers seating a newcomer at a table whose host chose "Willing to teach", unless the newcomer said "Knows the game" for that game | No settings of its own: on or off, and its place in the order | First slice |
| Players who need a teach at teaching tables | Soft | Prefers seating a person who said "Needs a teach" for a game at a table of that game whose host chose "Willing to teach" | No settings of its own: on or off, and its place in the order | First slice |
| Fairness | Soft | People who missed their top choices in recent weeks get priority for a contested seat | Weeks to look back | Second slice |
| Sit-with (later) | Soft | Prefers seating a member with the people they asked to sit with; members make the requests and organisers see them | The requests | Later |
| Mixing (later) | Soft | Prefers tables of people who have rarely played together | Its settings | Later; needs play history |

Keep-apart pairs and the newcomer flag were already in the first slice, so their rules are built there; Newcomers at teaching tables joins them because the teaching choice is in the first slice too. Fairness follows in the second slice: it has nothing to go on until a few weeks of published tables exist, and the first release still ships at least two rules without it. This split was decided on 2026-12-09.

**Newcomers and teach answers.** The two are different facts and the rules keep them apart (decided 2026-12-09). Being a newcomer is about the person and comes from Membership's mark; needing a teach is about one person and one game and comes from that voter's own ballot. A newcomer is likely to need a teach, so Newcomers at teaching tables is the app's guess for a newcomer who has said nothing; once a person answers for a game, their answer is what counts for that game: "Knows the game" switches the newcomer preference off for it, and "Needs a teach" is handled by Players who need a teach at teaching tables, for newcomers and regulars alike. Where both rules prefer the same seat it is one preference, not two. Players who need a teach at teaching tables keeps no data of its own: the teach answers are the ballot's, Selection's data, read from the seating snapshot.

**Who is a newcomer.** This is not a rule. It is shared data, kept in one place, Membership's newcomer mark, and read by both newcomer rules and by the Build tables screen's newcomer flag. The app flags newcomers automatically: a person counts as new for the first N game nights of their person record (a club setting, default 3), and an organiser can mark or unmark anyone at any time. The count is by attendance: the nights the person checked in at, and, until check-in is built, the nights they registered for (decided 2026-12-09). The flag is a hint for placement rules; it never blocks the person from registering, voting, hosting or playing.

Known limitation: without an account, a person is recognised by their device's cookie and their name. A returning member on a new device who types their name afresh gets a new person record and so looks new, a false positive. It does not happen when they pick their existing name from the club link's name list, which matches their existing person record, and it never happens to a signed-in member, who is always matched to their own person record; so it affects only people taking part without an account. Mitigations: the club link's name picker encourages picking an existing name before typing a new one; an organiser can unmark the newcomer, or merge the duplicate person into the original with the existing merge (Merge a name-only member), which keeps the earlier nights; and the flag only ever feeds placement rules, which an organiser can override.

### Analyses and forecasts

Ballots are assessed only by the table building strategies: STV shows its rounds on the Build tables screen, and each game's points and Voters by game are there under every strategy, so there is no separate extension point for views of the votes. How the night is shaping up is a `TableAnalysis` strategy in Seating: it reads only the SeatingSnapshot and returns data only; the UI decides whether to show it as a chart, table or seating view. The organiser picks which analyses guide table building, and uses them to compare the drafts of different strategies; any participant can see the ones the club makes visible. An analysis may report placement rule breaks in a draft (decided 2026-12-09), since the snapshot carries the rules that are on; it only reports them, and never changes a seat.

| Analysis | Shows | Main reader |
| --- | --- | --- |
| Demand vs seats | Votes and requests per game against its min and max player counts | Organiser, hosts |
| Forecast tables | The night's default table building strategy run on the ballots so far, updated live as votes arrive; nothing to show when the default is By hand, which is Democracy's default since 2026-12-09 | Everyone |
| Choice satisfaction | Share of people forecast to get their first, second or third choice | Organiser |
| At risk | People unlikely to get any of their top 3, so they can add "also happy to play" games | Organiser, that participant |
| Mixing | How often forecast tablemates have played together, from play history | Organiser |
| Fairness over time | Who has repeatedly missed their top 3, sat in reserve or not hosted, across recent weeks. It reports only; the Fairness placement rule is what gives those people priority | Organiser |
| What-if (later) | The effect of changing a strategy's settings (such as Borda's points) or analysis settings on past game nights, before applying them | Organiser |

A live forecast can change how people vote, for example piling onto a table that looks safe. So participants see the forecast only after voting closes by default; a club can turn it on during voting.

The organiser's Build tables screen keeps what the Admin tab gives today: unseated participants, each game's points, who voted for each game and who marked it OK (in place of comments that mention a nominated game), drag-and-drop between tables, and a publish button. It adds each game's teaching choice, the newcomer flag, each seat's placement rule warnings and hints, and the list of what a strategy could not satisfy.

## Information architecture

The site's areas, pages and routes, who can reach each, each persona's main paths, and the
navigation. Taken from the information architecture review of 2026-12-10 and Martin's decisions of
the same day (see the entries dated 2026-12-10 at the end of this document). Where the review only
proposed something, it is marked **open** here and listed as a `[ ]` entry below; nothing open is
built until Martin answers it. The page numbers (P01 to P31) are those of
specs/001-first-slice/plan.md section 5. Each page's visual design is its board in [design-canvas](design-canvas/README.md) (listed in the Site map below and in plan.md section 5), with the menus of [navigation layout C](design-canvas/navigation/project/OptionC.dc.html); the "Later decisions that override the boards" in that README win where a board disagrees. A page with no board is not built until Martin approves one.

### Navigation: layout C (approved 2026-12-10)

Design board: [design-canvas/navigation/project/OptionC.dc.html](design-canvas/navigation/project/OptionC.dc.html).
Layouts A and B (`Main.dc.html`, `OptionB.dc.html`) are history only.

- **Header** (short, for everyone): the club's name and mark (to `/`); **Nights**; **Organise**,
  shown only to organisers; **Admin**, shown only to system admins; the person's name, a **Me**
  menu holding My account and Sign out (Sign in for people not signed in). The header stays within
  the page width and its items never wrap or overflow (decided 2026-12-11).
- **Footer** on every page: the "Powered by BGG" logo and a link to the GameKnights repository
  (decided 2026-12-11).
- **Nights** opens the club's nights list, `/n/{link}`, next night first. Nothing is stored on the
  account: a deployment has one club, so for a signed-in member the app resolves the club's current
  link itself (decided 2026-12-10, FR-055a).
- **The current night first** (decided 2026-12-10, like the sheet): when someone arrives by the club
  link, at Home when their club link is known, or through Nights, and exactly one night is active,
  that night's page is shown directly; with two or more active nights, the nights list is shown.
  Decided: a night is "active" from when its Host call opens until the night has happened (its date and time have passed); when no night is active, the nights list is shown with the next scheduled night at the top and a line saying when it opens (both decided 2026-12-10).
- **Side menu inside Organise** (in `/organiser/*`): Dashboard, Nights and series, Build tables,
  Members, Policies, Club settings, Audit trail.
- **Side menu inside Admin** (in `/admin/*`): Theme, Email, Import, Export, Backups, System admins.
- **On a phone**: a bottom tab bar of at most three tabs: Nights, Organise (organisers only), Me.
  Admin is a row under Me, shown only to system admins.
- **Hidden, not disabled**: Organise and Admin items are not shown at all to people without the
  role.
- **"Use with your AI assistant"** (the MCP page) is in no menu and on no tile: it is reached only
  from inside the person's own account page.
- The current page is marked in the menu (bar, bold and breadcrumb, as on the board).

### Site map

| Area | Page | Route | Who can reach it | Reached from | Design board |
|---|---|---|---|---|---|
| Public | Home (P01) | `/` | anyone | the club's name in the header | [board 6](design-canvas/Home.dc.html) (signed in); the public welcome: [board 23](design-canvas/Welcome.dc.html), phone [board 23b](design-canvas/WelcomePhone.dc.html), approved 2026-12-10; its text and links are edited by organisers in Club settings (FR-001e; decided 2026-12-10, NM-37 closed) |
| Club (the club link is the key) | Nights list (P02) | `/n/{link}` | anyone with the club link | the link in WhatsApp; `/join/{link}`; header **Nights** for any signed-in member (the app resolves the club's link, FR-055a) | [board 17](design-canvas/NightsList.dc.html), approved 2026-12-10 |
| | One night: sign up and vote, tables (P03) | `/n/{link}/nights/{id}` | anyone with the club link | P02; links in emails | [board 1](design-canvas/Main.dc.html) with layout C's header (decided 2026-12-10, FR-055c), [board 4](design-canvas/Tables.dc.html) (published tables, their own page linked from the night once published) |
| | Picks (P04) | `…/nights/{id}/picks/{person}` | anyone with the club link, for a name-only person; the member themself | P03 | [board 2](design-canvas/EditPicks.dc.html), [board 3](design-canvas/Phone.dc.html) (phone) |
| | Host games (P05; decided 2026-12-10 to be done on the night's page, T231) | `…/nights/{id}/host` as built; goes to the night's page (P03) by T231 | anyone with the club link, for a name-only person | P03 "Host games", which opens the game search and the host's own nominations in place, with the other hosts' games and who picked them in view | [board 1](design-canvas/Main.dc.html) with [board 7](design-canvas/Nominate.dc.html) in place (FR-012c) |
| Me (account) | My account (P30's parent) | `/me` (decided 2026-12-10) | a person with an account | **Me** menu: My account | [board 22](design-canvas/MeProfile.dc.html), approved 2026-12-10 (v2, approved 2026-12-10); [board 22 v3](design-canvas/MeProfile.v3.dc.html), sign-in read-only and the notifications email, approved 2026-12-11; confirmation/privacy remain NM-39 |
| | Past nights (P33) and a past night | `/past-nights`, `/past-nights/{date}` (decided 2026-12-11) | members and organisers | header link on desktop; Me menu on a phone | [board 20 v2](design-canvas/PastNights.v2.dc.html), [board 33](design-canvas/PastNight.dc.html), phone [33b](design-canvas/PastNightPhone.dc.html), approved 2026-12-11 |
| | Stats | `/stats` (decided 2026-12-11) | members | header link on desktop; under Me on a phone | [board 34](design-canvas/Stats.dc.html), phone [34b](design-canvas/StatsPhone.dc.html), approved 2026-12-11 |
| | Use with your AI assistant (P08, to become P30) | `/me/ai-assistant` | a person with an account | inside `/me` only | [board 31](design-canvas/McpPage.dc.html), approved 2026-12-10 |
| | Notifications (P07) | `/me/notifications` (decided 2026-12-10; `/me/emails` and `/me/channels` redirect there) | a person with an account | inside `/me` | [board 19](design-canvas/Notifications.dc.html) (replaces board 5) |
| | Host call (account) (P06) | `/host-call` as built; goes to the current night's page (P03) by T231 (current night first, T230) | a person with an account | as built a home tile; hosting is "Host games" on the night's page (decided 2026-12-10); the separate page is removed by T231 | [board 1](design-canvas/Main.dc.html) with [board 7](design-canvas/Nominate.dc.html) in place |
| Organise (organisers) | Dashboard (P09) | `/organiser` | organisers | side menu | [board 8](design-canvas/Dashboard.dc.html) |
| | Nights and series: night control (P10), one-off night (P11), series (P12), print (P19) | `/organiser/nights`, `/organiser/nights/new`, `/organiser/series`, `/organiser/nights/{id}/print` | organisers | side menu "Nights and series"; P11, P12 and P19 from P10 | [board 14](design-canvas/NightControl.dc.html), [board 15](design-canvas/NightControlPhone.dc.html) (P10); [board 13](design-canvas/OneOffNight.dc.html) (P11); [board 12](design-canvas/Series.dc.html) (P12); P19: no board; needs Martin's approval before building |
| | Build tables (P13) | `/organiser/build-tables` | organisers | side menu | [board 16](design-canvas/BuildTables.dc.html) |
| | Members (P16) | `/organiser/members` | organisers | side menu | [board 10](design-canvas/Members.dc.html) (P16); member settings (P17, `…/{id}/settings`) withdrawn 2026-12-10 (plan NM-35) and removed (T243): an organiser cannot open another member's settings |
| | Policies (P14) | `/organiser/placement-rules` as built (renamed Policies, T222); series and night policies from the series and the night | organisers | side menu | [board 18](design-canvas/Policies.dc.html), approved 2026-12-10 |
| | Club settings (P15) | `/organiser/club` | organisers | side menu; first run when the club has no name | [board 11](design-canvas/ClubDefaults.dc.html) |
| | Audit trail (P18) | `/organiser/audit` | organisers | side menu | [board 24](design-canvas/AuditTrail.dc.html), approved 2026-12-10 |
| Admin (system admins) | Theme (P20), Email (P21), Import (P27), Export (P28), Backups (P29), System admins (P31) | `/admin/theme`, `/admin/email`, `/admin/import`, `/admin/export`, `/admin/backups`, `/admin/people` | system admins | side menu | boards [25](design-canvas/AdminTheme.dc.html), [26](design-canvas/AdminEmail.dc.html), [27](design-canvas/AdminImport.dc.html), [28](design-canvas/AdminExport.dc.html), [29](design-canvas/AdminBackups.dc.html) and [30](design-canvas/AdminSystemAdmins.dc.html), approved 2026-12-10; their [TBD]s are open (plan NM-38) |
| System | Notice, Not found, Error, Sign in first (P22 to P24, P26) | `/notice/{code}`, `/not-found`, `/error` | anyone | redirects and failures | no board; needs Martin's approval before building |

Addresses with no page: `/sign-in`, `/join/{link}`, `/setup/{token}`, `/auth/sign-out`, and the
legacy redirect `/organiser/seating` (to P13).

**Found by the review (a defect, not a decision)**: every organiser page is gated only by
`[Authorize]`, so any signed-in person can open `/organiser/*` by its address; the menu hides the
links but the pages do not check the organiser role. Task T229.

### Main paths by persona

Desktop and phone paths are the same pages; on a phone the header becomes the bottom tabs.

- **Visitor (no link, not signed in)**: lands on `/`, reads how to join (the club link comes from
  the club's WhatsApp), or Sign in → back to `/`.
- **Name-only member, first arrival by club link**: the WhatsApp link (`/n/{link}` or
  `/join/{link}`) → with exactly one active night, that night's page at once (0 taps); with two or
  more, the nights list → a night (1 tap) → add their name and pick games (one act) → saved.
  Returning: `/` sends them back to `/n/{link}` (the remembered cookie), or the link again.
  Nominate: night (P03) → "Host games", in place on the night's page (decided 2026-12-10, T231). Email links open the night (P03).
- **Member with an account**: signed in, Home or header **Nights** (phone: Nights tab) opens the one active
  night directly (0 taps from Home, 1 tap by Nights), or the nights list when two or more are
  active → a night → sign up and vote. **Me** → My account (`/me`) → Use with your AI assistant (`/me/ai-assistant`) or Notifications (`/me/notifications`). Email links open the night.
- **Host**: as a member; nominating signs them up (FR-012).
- **Organiser**: **Organise** (phone: Organise tab, which lists the side menu) → Dashboard → Nights
  and series / Build tables / Members / Policies / Club settings / Audit trail. Taking part: header
  **Nights**, as a member.
- **First-run organiser**: `/setup/{token}` → sign in → Club settings (`/organiser/club`) when the
  club has no name → then the dashboard to create the first night or series.
- **System admin**: header **Admin** (phone: Me → Admin) → the Admin side menu.
- **Email links**: open the night's page (P03) directly; the person signs in only if the page needs
  it.

## Club page

The club has a public-facing home page that organisers customise, replacing the sheet's Welcome tab; it is the link shared in WhatsApp, Facebook and the BGG guild. Design: [board 6](design-canvas/Home.dc.html) for the signed-in home; the public welcome is [board 23](design-canvas/Welcome.dc.html) (phone, board 23b), approved 2026-12-10 ("23 - approved (each of the links needs configured. maybe we can save markdown and links?"). Its text, as markdown, and its links are edited by organisers in Club settings (FR-001e; decided 2026-12-10, "accept recommendations", closing NM-37); the board's links stand in for them.

- **Look:** a banner image and the club theme (logo, colours and fonts; see Layout and club theme), uploaded and set by organisers.
- **About:** a short description, what kinds of games are played, the venue with address and map link, meeting day and times, and cost (for SSBG: free).
- **How it works:** a short explanation of each game night, put together from the plain-language sentence of each strategy the night uses, and editable by organisers.
- **Links:** WhatsApp group (by request), Facebook group, BGG guild, contact email.
- **Game nights:** the current night of each series and any one-off game nights. A series' next night appears only once its current one closes, so members always see one night per series to act on. In between, the page shows "Next night: registration opens" with the date and time.
- **Library:** a browsable view of the club library, for members, a page at a time with search and filters (see Club library and game requests).
- **Past nights:** club night history, for members: each past game night with its tables, and each table's game, host and players (decided 2026-12-09; see Club night history).
- **Visibility:** visitors see the about, links and upcoming game nights; members also see registrations, the library, tables and past nights.

### Layout and club theme

The app's look has two parts, kept apart so any club can use the same screens with its own branding:

- **Layout (the same for every club):** the screens, what each shows and in what order, the game cards, filters, pick buttons, tables and seating, and every accessibility rule. It belongs to the code and changes only through the code.
- **Theme (one per club):** what makes the screens look like that club. Screens never name a colour or font directly; they use these roles, which the club's theme fills in:

| Role | What it styles | SSBG |
| --- | --- | --- |
| Club name and logo (`--logo`, `--logo-display`, `--mark-ink`) | Header, home page, the centred pages, emails, the tables on the club link | South Side Board Games; the SSBG logo (`logo.png` in its theme folder) |
| Page background | Behind cards and lists | Black #0B0B0B |
| Text | On the page and on cards | White |
| Header and dark panels | Header bar, footer, phone action bar | Black #0B0B0B |
| Main accent | Primary buttons, 1st pick, your own row and table, "Coming along?" | Yellow #FDB515 |
| Second accent | 2nd pick, counts and highlights | Blue #2B8FE0 |
| Link colour | Links | Yellow #FDB515 |
| Heading and body fonts | Headings; everything else | Outfit; Inter |
| Heading weight (`--head-weight`) | How heavy headings, step numbers and buttons are | 800 (the neutral theme: 700) |
| Header mark size (`--mark-size`) | The square beside the club's name in the header | Larger, as it holds the logo (the neutral theme: the smaller square with initials) |

Outfit and Inter are served by the app itself, from `wwwroot/fonts/` (SIL Open Font License), so no page asks another site for a font.

**The SSBG theme is dark (2026-12-09), as in the design canvas:** a black page, white text, and the yellow and blue accents with black text on them, which keeps them at AA contrast. This replaces the light SSBG theme first written here (page Paper #F5F3EE, links #1767B5).

**The logo.** A theme that has a logo sets `--logo` to it, `--logo-display` to show it, and `--mark-ink` to transparent. The logo then takes the place of the club's initials in the header mark, and shows on the home page and on the centred pages (the public welcome, notices, Page not found, the error page and "Sign in first"). A theme with no logo (the neutral one) keeps the initials in the header and shows no logo elsewhere.

**Theme folder.** Each theme has a folder, `src/Hosts/GameKnights.Web/wwwroot/themes/<theme>/`, served at `/_content/Web/themes/<theme>/`. It holds `theme.json` (the theme's main colour, page background and the logo's file name, or none; the same values as the theme's block in `app.css`) and the logo itself where the theme has one (`logo.png`, SSBG only). Setup reads `theme.json` to give the Auth0 sign-in page the club's look (see `docs/environment-setup.md`).

**Status colours (decided 2026-12-09, replacing "3rd pick, warnings and errors keep fixed colours").** OK, 3rd pick, warnings and errors keep the same hues in every club, green, amber and red, so their meaning is the same everywhere. A dark theme may use lighter tints of those hues, with dark backgrounds behind them, so they read on black; a theme may not change the hue. The SSBG theme does this. The theme is a club setting, set by organisers in the app (decided 2026-12-09: on the Theme page of the System admin area, see System admin area; who may use that area is to confirm), and every combination it allows must still meet WCAG 2.2 AA contrast: the settings screen checks it before saving. Clubs that set no theme get a plain neutral one. Editing a theme is not in the first slice: the screens use the roles from the start, and the first slice ships two fixed themes, neutral and SSBG, chosen by a club setting.

## Game nights, attendance and reserves

Each game night carries its own venue, closing time, optional table limit and optional capacity limit, copied from the series (or the club's defaults, for a one-off night or a series that sets none) and editable per date, so a venue change or a short night affects only that game night. The rules below are proposals until the organisers confirm them.

**Club link (decided 2026-12-09, replacing "each game night has one open link").** Members can take part without an account or signing in, as with the sheet today. There is one link that is used unless reset that grants access to everything not requiring a login: the club has a single link, which organisers share in the WhatsApp group, and it stays the same until an organiser resets it. Membership owns it, with the club's settings, as a version: resetting the link gives it a new version, and the old link and every cookie bound to it stop working. It is also the invite link: opening it joins a person by name, and "Sign in instead" joins them with an account. An attendee can do everything they need for any night through it, whatever strategies the night uses: register a name, offer to host and nominate games, make their choices (for example rank the offered games), claim or release a seat, swap or move seats, accept a reserve place, withdraw, see their table, and change the entries of anyone who has no account. Every strategy's attendee pages and actions work through the club link, and the Host resolves the link to the night chosen on it, the person acting and the channel before calling them. Registrations by people who have an account can be changed only by that person, signed in, or by an organiser. Hosts do not need an account (decided 2026-12-09, replacing "hosting and nominating need an account"): a name-only member can offer to host and nominate games through the club link, and an organiser can nominate for them. Seeing members' profiles, linking BGG and getting email still need an account. **Login required:** any feature that needs an account is still shown to everyone, but locked and marked "Login required", so people can see what an account adds; nothing in the weekly cycle of registering, hosting, nominating and voting is locked. A name-only host is still a name and nothing else (principle 4). People without an account are name-only members: People keeps their name and nothing else, and Membership records them as a member when it hears NameOnlyMemberAdded, so a returning name-only member picks their name from a list each week. When one later makes an account, an organiser merges the two. Every change through the club link is recorded in the audit trail. **The link is the full attendee system (decided 2026-12-09):** the club link shows every upcoming game night, and each night's tables once they are published, of every series and one-offs, and the person can register for any of them, offer to host and nominate games for any, and vote on any whose voting is open. They type or pick their name once and their browser remembers it. **The link is the key:** arriving through the link sets a first-party cookie (HttpOnly, Secure, SameSite=Lax, protected with Data Protection, about a year and renewed on each visit) recording that this browser came through the club's link, bound to that link's current version, and, once they give their name, their name-only member id (never an account). On a later visit to the bare home page that cookie lets them straight into the full attendee system; resetting the link stops the cookie granting access. "Not you? Forget me on this device" clears it. A browser with neither the cookie nor a link, not signed in, sees the club and a plain message to get the link from an organiser, plus "Sign in" for people with accounts, and no game nights or actions. That public home page (built 2026-12-09) is a centred page: the club's logo, the club's name, "Sign up for game night and pick the games you'd like to play. No account needed.", and three steps, Find the link (the organisers share the club's link in the WhatsApp group; it stays the same unless they reset it), Add your name (open it, add your name and pick the games you'd like to play) and Find your table (when the tables are ready, open the same link to see where you're sitting), then "Hosting or organising? Sign in". Organisers see the link on the Members page, copy it, and reset it if it leaks; there is no closing it.

- **Calendar exceptions:** the organiser can skip, cancel or move a single date in a series. Registered members are notified, and the next date's phases run as normal.
- **Capacity (decided 2026-12-09):** unlimited by default, so no registration is ever refused when no limit is set. A club may set a limit, a headcount per game night, as other groups may need one; registrations beyond a set limit join the reserve list. The earlier default of tables × average table size is dropped.
- **Going, Maybe, Can't make it (decided 2026-12-09):** an optional club setting, off by default. With it off, nothing changes: a person registers or withdraws, and no Maybe is offered or counted. With it on, a registration is an answer, one of Going, Maybe or Can't make it, and the person can change it. The game night page shows the counts, against the capacity limit where the club has set one, for example "2/36 attending, 0 maybe"; with no limit it shows the counts alone. Going is what registering has meant until now, and stays one tap. The details were proposed, and Martin accepted them as decided on 2026-12-09:
  - A Maybe does not hold a place: only Going counts against a capacity limit.
  - A Maybe does not count towards the number of hosts drawn (participants divided by the average table size counts Going only), and is not in the draw.
  - A Maybe earns no raffle ticket. Tickets come from attendance, so only someone who came earns one.
  - A Maybe can switch to Going at any time while places remain; where the night is full they join the reserve list like anyone else.
  - A Maybe is not seated until they say Going: they are on no table, on no unseated list, and no strategy places them.
  - Can't make it is what withdrawing records for someone who had answered; it frees their place, as a withdrawal does today.
  - If the club turns the setting off, people who answered Maybe stay Maybe until they change it, and no new Maybe is taken.
  - It is built after the first slice, which ships Going only.
  - A Maybe does not vote or nominate (decided 2026-12-09): people sign up to a night, so only those signed up (Going) vote and nominate. A Maybe does both once they say Going.
- **Reserve list:** ordered by registration time. When a seat opens, the first reserve is offered it and has a set time to accept (default 12 hours, shorter on the day), shown as a clock time such as "accept by 18:00 Sunday"; otherwise it passes to the next. The offer email and push have a one-tap accept that works without signing in, and members can opt in to accept automatically.
- **Day-of cut-off:** a time on the day of the game night (club setting) after which open seats are shown to walk-ins and late registrations instead of being offered in order.
- **Guests:** walk-ins and guests are rare and ad hoc, so guests are not added in advance. On the night, the organiser or a host adds them by name to an open seat; they need no account and never take a registered member's seat.
- **Standing open table (decided 2026-12-09):** a table with no host and no game that any registered participant can join, for drop-ins and casual play. It is a setting, for the club or for one series or night, and it works under any selection mode; it matters most under Sortition, where players claim seats. It sits alongside the day-of cut-off's open seats and the walk-in rule above: those are empty seats at a hosted game, and this is a table of its own that is there from the start. Proposed, to confirm:
  - **Whose it is:** Seating's, as every table is. The setting is night-scoped and snapshotted when the night opens; it is off unless the club turns it on.
  - **Joining:** a participant who is Going joins or leaves it themself, signed in or through the club link, from when claiming opens under Players claim seats, and from when tables are published under the other strategies. An organiser can seat anyone there at any time, and guests can be added to it on the night.
  - **What it is not:** it is not one of the games that run, so it does not count against a table limit; it has no minimum or maximum players unless the organiser sets a maximum; placement rules do not apply to it, as it is no one's choice of game; and no table building strategy puts anyone there on its own.
  - **Where it shows:** with the night's tables, on the Build tables screen, the published tables and the club link, as "Open table".
  - **Play history:** it has no game, so no play is recorded from it; the people there can log what they played.
- **Check-in:** the organiser or host marks who arrived. Check-in, not registration, is attendance: it is stored per game night and feeds play records, raffle tickets, stats and no-show counts.
- **No-shows:** the organiser sees repeat no-shows; any consequence is a club decision, not an automatic rule.
- **Too few hosts:** the organiser is alerted while the host call is open. Options: extend the host call, invite owners of requested games to host, or set or lower a capacity limit.
- **Phase control:** the organiser can close a phase early, extend it, or reopen it before tables are published, from the phase timeline on the dashboard, for every phase any strategy declares.
- **One-off game nights:** a game night outside any series, with its own venue, date and selection mode (or none, for trips and conventions).

## Members, roles and privacy

Any member can host; organisers run the club; privacy defaults keep personal data to the smallest audience that still makes the app work.

**Roles and governance**

- **Roles:** member and organiser (the first organiser comes from the one-time setup link printed by Deploy; from then on the club keeps at least two). Participant and host are not roles: they are facts about one game night, and any member can host, with or without an account.
- **Login required:** a feature that needs an account is still shown to people without one, locked and marked "Login required" (decided 2026-12-09). Registering, hosting, nominating and voting never need an account; organising does.
- **MCP for account holders (decided 2026-12-09):** everything a participant can do on the screens, they can do through the MCP server once they have an account: see nights, register, nominate, vote, see their table; organisers also get their tools. The MCP server signs people in with their account; there is no MCP access through the club link.
- **MCP setup on the screens (corrected 2026-12-10):** it was never decided that "Use with your AI assistant" goes in a member's menu, and it is in no menu. It is shown only on the person's own admin page, which has an MCP page with step-by-step setup instructions (server address, how to connect, what it can do). Without an account it is shown locked and marked "Login required", with a "Create an account" button.
- **Organiser changes at any time:** an organiser can register, withdraw or move anyone (seating them with Override a seat), after the registration window closes and after tables are published. Each change is audited, and only the people affected are notified.
- **Settings are the member's own (decided 2026-12-10, reversing 2026-12-09; plan NM-35; removed in T243):** an organiser cannot open or change another member's settings. A member's settings are on `/me`; which emails they get is set on the Notifications page (board 19), linked from `/me`. Organisers acting for name-only members (proxy sign-up, merge) are unchanged. (It read, from 2026-12-09: an organiser can change any member's settings for them, signed-in members included, audited with the organiser as actor.)
- **Co-organisers and handover:** the club has at least two organisers with equal rights (SSBG has a co-organiser), so a week never depends on one person. An organiser can mark themselves away, and the club's auto-publish setting covers weeks when no one acts.
- **Joining:** by the club link (the invite link is the club link, decided 2026-12-09), with optional organiser approval later. It needs no sign-in (decided 2026-12-09): it shows the club, the person types their name or picks it from the list of name-only members, and joins as a name-only member, landing on the list of game nights; "Sign in instead" is offered, and a signed-in visitor joins with their account. Signing in is optional and only protects their own entries. The organiser can add a member who has no account and register them and vote for them (for people without a smartphone); proxy votes are marked and logged. If that person later makes an account, an organiser merges the two records. Decided 2026-12-10: a signed-in member whose account is not yet linked to a name-only member is asked once, the first time they open a night, "Are you one of these people?" (the club's name-only members, never an account) or "None of these, I'm new"; a pick merges that record into their account by the organiser merge's rules (the account's entries win; audited), organisers get a notice and can undo it, and the step never shows again. A signed-in member never sees the "Join the club" name step (FR-006a).
- **Member management:** organisers can suspend or remove a member, mark or unmark a member as a newcomer, and record pairs to keep apart, which only organisers see. The pairs are the Keep-apart pairs placement rule's list, kept on its admin page; every table building strategy respects them through that rule when the organiser has it on (decided 2026-12-09).
- **Sit-with requests (later):** members can name people they'd like to sit with, and organisers see the requests; the Sit-with placement rule treats them as a soft preference.
- **Audit trail:** organiser overrides, phase changes, settings and role changes, raffle draws and data requests are logged with who and when.

**Privacy defaults (proposed)**

| Data | Seen by default by | Member can change |
| --- | --- | --- |
| Name, BGG and BGA usernames | Club members | Hide usernames |
| Ratings | Club members (hover card) | Hide from others |
| Notes on games | Only the member | Share with tablemates or the club |
| Votes | Open (decided 2026-12-09): everyone with the club link sees everyone's picks, first names only. A voter's teach answers are seen only by the voter and organisers | No |
| Collection | Club members (library) | Hide collection |
| Play history | The member and organisers; tablemates see shared plays | Hide from tablemates |
| Club night history (past nights' tables: game, host, players) | Club members, as the published tables were; first names | To decide: whether "Hide from tablemates" also hides a member's name in past nights |
| Yearly summary | The club's: club members, and anyone with its link once an organiser publishes it, first names only (assumed). A member's own: only that member | A member can share their own |
| Keep-apart pairs | Organisers only | No |
| Sale listings (decided 2026-12-09) | Anyone with the club link, and signed-in members; the seller by first name. Not visitors | The seller removes it or marks it sold; a member can turn off their BGG listings |
| Raffle tickets (decided 2026-12-09) | Before the draw: the member, their own count. Once the draw is done: everyone who sees the night page, every entrant's count, first names | No |
| Registration answer: Going, Maybe, Can't make it (decided 2026-12-09) | As the registration list is seen today, with the counts | No |

Seat explanations ("why I got this seat") use only the member's own votes and counts, never other people's votes.

**Sign-in and accessibility**

- **Sign-in:** Google, Microsoft, or a one-time code sent by email, so no specific account is needed. The site has one sign-in address, `/sign-in`, which the header and the home page link to; it uses whichever sign-in the deployment is configured with and returns the person to where they were going, the home page by default (built 2026-12-09).
- **Sign-in identity and notifications email (decided by Martin 2026-12-11):** sign-in is handled by Auth0 and a person is identified by their Auth0 identity (provider and subject), never by email; AI assistant (MCP) tokens carry no email. My account shows the sign-in read-only, for example "Signed in with Google as {name or email}", and it is never changed on the site. Emails go to a separate **notifications email**, which the member sees and changes on My account; it defaults to the email from sign-in ("Notification email should default to the sign-in email"). A member with no notifications email gets no emails, and the page says so. Open, as proposals: (a) a changed notifications email is confirmed by a link before use when the site can send email (SMTP configured), and stored unconfirmed when it can't; (b) organisers do not see members' notifications emails (FR-027b, T251; [board 22 v3](design-canvas/MeProfile.v3.dc.html), approved 2026-12-11; NM-39(a)/(b) remain open).
- **When something can't go ahead (built 2026-12-09):** the person gets a page in the club's layout and theme, never a bare error: a notice that says what happened (the link is no longer valid, the club is already set up, the club has no name yet, sign-in didn't work, or a plain fallback), "Page not found" for an address with nothing there, "Something went wrong" for a failure on the server, and "Sign in first" for a page that needs an account. Each offers the way on: back to the club's home page, or Sign in.
- **Accessibility:** target WCAG 2.2 AA; every drag action, such as ranking games, also has buttons.
- **Help (decided 2026-12-09):** participants are assumed to have no technical skills. Every screen, shared or a strategy's own, has plain-language help in the app that needs no account. A strategy supplies the help for its own pages and areas.

**Data protection**

- **Enforcement:** each use case checks what the caller may see before returning data, including live updates: Application builds each viewer's payload, and the live-update adapter only delivers it. Links in emails are the club link opened on a night, so they work until the link is reset; the club link is signed and names its version.
- **Requests:** organisers handle export and deletion requests from an organiser screen, recorded in the audit trail.
- **Deletion:** raises a PersonDeleted event that every module holding personal data handles (Games holds none), removing the member's profile, ratings, notes and votes. Their entries in other people's play history become "former member", so others' history stays complete.
- **Retention:** accounts with no sign-in for 2 years are flagged to organisers for deletion (proposed period).
- **Minimal data:** the app stores no more than the sheet does today: names, plus, for those who make an account, their sign-in identity and a notifications email. Name-only members are a name and nothing else, and no passwords are stored.
- **Leaving:** leaving a club keeps the account; deleting the account removes the member's data. A seat held for an upcoming game night is released to reserves.

## Notifications and scheduling

Phases advance on timers, and every phase change raises a domain event that the Notifications module turns into messages; the domain never calls an email or chat service directly.

- **Recurrence:** a club can have several game night series, each holding an iCalendar RRULE (for example, weekly on Monday at 19:00) and its own venue and selection mode. Each series sets when its next night opens: by default when the previous night closes (open on close), or a set number of days ahead. GameNights opens it (on the previous night's close, or from the daily job) and publishes GameNightOpened; Selection then opens the first phase and sets a deadline only for phases whose close is scheduled. As built in slice 1 (2026-12-09): a series repeats every 1 to 8 weeks on a weekday (kept as a weekly RRULE), with skipped dates and its own venue, attendee limit and phase schedule, each falling back to the club's; it has no selection mode of its own yet and no setting for when its next night opens: the minute worker opens the next date once the series has no open night from today on.
- **Phase timers:** each phase's open and close times are stored in the club's time zone (a club setting; Europe/London for SSBG). Every minute an "advance due phases" use case opens and closes whatever is due; running it twice does nothing extra, so a restart or a duplicate trigger is safe. That applies only to phases whose close is scheduled: by default each phase closes when the organiser decides, with no timer (decided 2026-12-09), and "closes soon" messages go out only for a scheduled close. The organiser can also close a scheduled phase early.
- **Messages:** "nominations open", "voting open", "voting closes soon", "you've been drawn to host" (Sortition), "tables published", "your seat changed", "your table was cancelled", "you're not seated yet", "a seat is offered to you" (reserves), "this date is cancelled or moved", and day-of reminders. Strategies add their own (for example, Players claim seats' "claiming opens"; see Extension points). Messages cover the workflow only; conversation stays in WhatsApp.
- **Channels:** each behind `INotificationChannel`: email first, then web push. On iPhone, web push works only once the app is added to the Home Screen (iOS 16.4 or later), so the app prompts members to install it; native apps later add store push notifications. WhatsApp is not used: its per-message fees are too high at this scale. Organisers can paste the club link, or a copyable tables summary or a ready-made reminder carrying the club link (the only reminder name-only members get, as they have no email), into the club's WhatsApp groups. The tables open on the club link without signing in, showing first names only.
- **Calendar:** each game night offers an .ics file so it shows in members' own calendars.
- **Channel choices:** members choose their channels and which messages they get.

## Technology choices

The app is a .NET modular monolith on Azure: one deployable unit with strict module boundaries, so modules can be split out later without a rewrite.

| Concern | Choice | Why |
| --- | --- | --- |
| Language and runtime | C# on .NET (current LTS) | Microsoft stack; one language from domain to UI |
| Web UI | One Blazor Web App on Blazor Server (decided), served by the same host as the API, responsive and installable as a progressive web app (PWA). Screens run on the server, so a strategy keeps its rules, endpoints and screens in one project. If native iOS and Android apps come later, the screens they need move into their own Razor class libraries then | One UI codebase and one deployable for web and phone; no separate static site to host. On touch screens the hover card opens as a bottom sheet from an info button |
| API | ASP.NET Core minimal APIs | Thin adapters over use cases |
| Real-time updates | SignalR inside the App; Azure SignalR Service only if the app is scaled out | Live votes and seat changes during the voting and claiming phases; each update is filtered by what that viewer may see |
| Data | SQLite with EF Core, one file per deployment in the site's home folder; each module has its own DbContext and migrations. SQLite is the one database, locally and in tests too (decided 2026-12-09; SQL Server as a second engine is removed, T211) | Relational data and joins (co-play counts) at no cost beyond the App Service plan. Azure SQL's free offer was rejected: the background workers read the database every few seconds and the site is always on, so it never pauses and the monthly allowance runs out, after which it pauses or bills. Trade-offs: one site instance only; SQLite is not tested on network storage, which App Service's home folder is; the file is backed up to the deployment's storage account. |
| Scheduled work | An "advance due phases" use case that reads the clock through `TimeProvider` and is safe to run twice, triggered every minute by an always-on worker or a Container Apps job; club times use the club's time zone setting. The BGG refresh takes a lease so only one worker calls BGG | Phase timers, recurrence and BGG refresh survive restarts, and tests move the clock instead of waiting |
| Messaging between modules | Domain events saved to an outbox in the same transaction, then dispatched in process; Azure Service Bus if split later | Keeps modules decoupled; no event is lost if the app stops mid-request |
| Sign-in | Auth0, with Google or Microsoft accounts or a one-time email code. Each deployment (each host club) uses its own Auth0 tenant, given in configuration; nothing tenant-specific is in the code (decided 2026-12-08) | Free for the expected members; no password storage; no new Azure dependency |
| Email | SMTP, with the hosting club's own SMTP account; off until it is set up (decided 2026-12-08, replacing Azure Communication Services) | No new Azure dependency; each club uses the mail account it already has |
| Seating solver (later) | Google OR-Tools for .NET | Assignment and constraint solving |
| Hosting | One host for web app, API, SignalR and workers: App Service B1, always on (decided 2026-12-08); Container Apps scaled to zero was the free alternative | No cold start when voting closes, and SignalR and the phase worker keep running; see Running cost |
| Local orchestration | .NET Aspire | One command starts the whole system locally, with a dashboard of logs, traces and metrics |
| Tests | xUnit, property-based tests, architecture tests and Playwright; see Test strategy | Enforces the hexagonal boundaries |
| CI/CD | GitHub Actions calling Build.ps1 | Matches the existing repository host; CI runs exactly what a developer runs locally |

Project layout screams what the app does, not how it is built. Folders carry the club's words; every project and namespace starts with GameKnights and matches its folder path.

- **The API is the only way in.** Every use case and query is an API operation of its capability; sign-in, the club link, privacy and audit are enforced there. A strategy adds its own operations only through its capability's slot, by exception.
- **Two front ends**, both clients of the API through `GameKnights.Api.Client` and nothing else: the screens (UX for people, `.Razor`) and the MCP server (UX for AI, `.Mcp`). Each is designed around the journeys of the people it serves, with its own tools, resources and prompts for MCP and its own pages and areas for screens; neither mirrors API operations one to one.
- **A capability** is a folder, `src/<Capability>/`, holding `GameKnights.<Capability>` (rules, use cases, data and its API endpoints, with Domain/, Application/, Data/ and Api/ folders kept apart by architecture tests), `GameKnights.<Capability>.Contracts` (the only code shared across the API: requests, responses, events, queries and the slot interfaces strategies implement), and its `.Razor` and `.Mcp` front ends for the capability's shared journeys.
- **A slot** is a folder inside its capability, `src/<Capability>/<Slot>/`, holding one folder per strategy.
- **A strategy** is a folder, `src/<Capability>/<Slot>/<Name>/`, holding `GameKnights.<Capability>.<Slot>.<Name>` (its rules, settings, messages, data, description and journey list, `Journey.cs`), and `.Razor` and `.Mcp` projects when it has those journeys. An outside-service adapter (BGG, email, Auth0) is a strategy with only the first project.
- **Parity:** every journey moment in a strategy's or capability's journey list is served by both front ends unless marked otherwise with a reason; `GameKnights.Parity.Tests` checks it.
- **References:** no front-end project references server code; a strategy references only its capability's `.Contracts` and the SharedKernel, never another strategy; only the hosts reference strategies, and the host wires each slot's strategies by name.
- **Hosts** live under `src/Hosts/`: the API, Web, MCP and Workers hosts, and the one deployable that runs them together until something needs more.
- **READMEs:** every capability, slot and strategy folder has one. The parts that describe code (settings, phases, messages, journeys, the slot's table of strategies) are generated by `./Build.ps1 -Target Docs`; a test fails if a README is missing or out of date.
- Only strategies in the first release have projects; later strategies get one when someone builds them.

**How the screens reach the API.** In the one deployable, GameKnights.Web calls GameKnights.Api over HTTP through GameKnights.Api.Client, at `Api:BaseAddress` or, by default, the app's own address on loopback. A Blazor Server circuit has no browser request to copy a cookie from, so the Web host seals the circuit's signed-in member into a five-minute `club` cookie with the cookie handler's own Data Protection keys and sends it on that server-to-server call only; it never reaches the browser. With nobody signed in nothing is sent, so the club link reaches the API anonymously. Live updates are not HTTP: the screens watch the SharedKernel's live-updates port in process, and browsers use the SignalR hub at `/hubs/votes`; a Web host split from the API would watch that hub instead.

```text
Build.ps1          Single entry point: build, test, package, deploy
infra/             Bicep: main.bicep, vault.bicep; Auth0.ps1; environments/<name>.json, one per deployment (public names only)
src/
  README.md                                   capabilities in one line each; how a request flows
  Hosts/
    GameKnights.Api/                          maps every capability's API; sign-in, club link, privacy,
                                              audit; publishes the API description
    GameKnights.Api.Client/                   typed client generated from the API description
    GameKnights.Web/                          screen front end: shell, theme, named areas; hosts every .Razor
    GameKnights.Mcp/                          AI front end: hosts every .Mcp
    GameKnights.Workers/                      minute worker, daily job, outbox dispatcher
    GameKnights.Host/                         the one deployable: runs all of the above
    GameKnights.AppHost/  GameKnights.ServiceDefaults/
  SharedKernel/
    GameKnights.SharedKernel/                 ids, events, outbox, live-updates port
    LiveUpdates/SignalR/                      GameKnights.SharedKernel.LiveUpdates.SignalR
  People/                                     GameKnights.People  .Contracts  .Razor  .Mcp
    SignIn/Auth0/  SignIn/Development/
  Membership/                                 GameKnights.Membership  .Contracts  .Razor  .Mcp
    ClubImages/BlobStorage/
  Games/                                      GameKnights.Games  .Contracts  .Razor  .Mcp
    Reference/Bgg/  Reference/Recorded/
  Library/                                    GameKnights.Library  .Contracts  .Razor  .Mcp
    CollectionImport/Bgg/
  PlayHistory/                                GameKnights.PlayHistory  .Contracts  .Razor  .Mcp
  Tastes/                                     GameKnights.Tastes  .Contracts  .Razor  .Mcp
    Ranking/BggCommunity/  Ranking/MyRatings/  Ranking/SimilarToFavourites/
  GameNights/                                 GameKnights.GameNights  .Contracts  .Razor  .Mcp
    Links/DataProtection/
  Selection/                                  GameKnights.Selection  .Contracts  .Razor  .Mcp
    Modes/Democracy/  Modes/Sortition/  Modes/Custom/
    HostSelection/OpenHostCall/  HostSelection/Raffle/
    GameOffering/HostPicks/  GameOffering/Curated/
    ParticipantChoice/RankedChoice/  ParticipantChoice/NoChoice/
    HostSuggestions/Requests/  HostSuggestions/MostPopular/
  Seating/                                    GameKnights.Seating  .Contracts  .Razor  .Mcp
                                              shared screens: tables, table page, Build tables,
                                              live view, exports
    TableBuilding/ByHand/  TableBuilding/Borda/  TableBuilding/Stv/  TableBuilding/PlayersClaimSeats/
      PlayersClaimSeats/  GameKnights.Seating.TableBuilding.PlayersClaimSeats        rules, settings, messages,
                                                                                    data, Journey.cs, README.md
                  GameKnights.Seating.TableBuilding.PlayersClaimSeats.Razor  settings panel, areas, claim page
                  GameKnights.Seating.TableBuilding.PlayersClaimSeats.Mcp    tools, resources, prompts
    PlacementRules/KeepApart/  PlacementRules/NewcomersOffHeavyGames/
    PlacementRules/NewcomersAtTeachingTables/  PlacementRules/NeedsATeachAtTeachingTables/
    PlacementRules/Fairness/
    Analyses/DemandVsSeats/  Analyses/ForecastTables/
  Notifications/                              GameKnights.Notifications  .Contracts  .Razor  .Mcp
    Channels/Email/  Channels/WebPush/
tests/             A test project beside each capability and strategy where it has rules of its own;
                   GameKnights.<Capability>.TestKit per capability's slots; GameKnights.Architecture.Tests,
                   GameKnights.Parity.Tests, GameKnights.Privacy.Tests (against the API),
                   GameKnights.EndToEnd.Tests (one journey per selection mode, on both front ends);
                   Fakes/ holds the in-memory fake for every slot
```

To add a strategy, run `./tools/New-Extension.ps1 -Capability <Capability> -Slot <Slot> -Name <Name> [-Razor] [-Mcp]`: it creates the strategy's folder, its projects, its test project and its README; nothing outside that folder changes except the solution file.

**Contributing strategies.** Anyone can contribute a strategy, and contributions come into this repository first:

- **How:** a pull request adding one strategy folder, `src/<Capability>/<Slot>/<Name>/`, with its tests.
- **Guide:** `docs/extensions.md` explains each slot, its interface in `.Contracts`, the settings record, journey list, messages, screens, MCP tools and the README, with Democracy's strategies as worked examples.
- **Checks:** each capability has a test kit every strategy of its slots must pass (for example, seating: seats never exceed a game's maximum; every strategy: settings have defaults and round-trip through a night's snapshot). Architecture tests prove the references above, that no shared screen names a strategy, and that a strategy not chosen for a night shows nothing in either front end. The parity test checks its journey list. The privacy test matrix covers every API operation, signed in and through the club link, and each selection mode has an end-to-end journey for an attendee on the club link. Review uses a checklist: accessibility (WCAG 2.2 AA, a button for every drag), theme roles only, privacy defaults, plain-language README, MCP tools that confirm before acting for someone else, and no new outside dependency without approval.
- **Shipping:** a merged strategy ships with the app and is off until a club chooses it for a night, a series or as its default; an unfinished strategy can be merged as unavailable.
- **Later:** strategies published as separate packages that a deployment adds by configuration, without changing this repository. The Contracts projects and test kits are designed so that needs no rewrite. Development stand-ins (the dev sign-in and the recorded BGG stub) are strategies too, for example `src/People/SignIn/Development/`.

**Local development with .NET Aspire:** `./Build.ps1 -Target Run` starts the Aspire AppHost, which runs the web app, API and workers alongside local stand-ins for the cloud services:

| Cloud service | Local stand-in |
| --- | --- |
| The database (a SQLite file when deployed) | A SQLite file, migrated and seeded with a sample club (decided 2026-12-09). As built until T211: SQL Server in a container when the app is given a connection string, SQLite otherwise |
| The club's SMTP account | A local SMTP catcher container, so no real email is sent |
| BGG XML API | A recorded-response stub by default; switchable to the real API with a developer's own token |
| Auth0 | A development sign-in that lets you pick a seeded member and role |
| Application Insights | The Aspire dashboard, through OpenTelemetry |

Aspire is used for local development only; the Bicep in `infra/` stays the single source of truth for Azure. The AppHost declares Azure SQL (`AddAzureSqlServer(...).RunAsContainer()`), which locally runs as a SQL Server container. Noted 2026-12-09: the deployed app does not use Azure SQL; it uses a SQLite file (see Technology choices), so local runs and the integration tests use a different database engine from the deployment. Decided 2026-12-09: local runs and tests move to SQLite and SQL Server is removed (T211). Docker runs the containers on Linux, macOS and CI; Windows stays on WSL Containers. Containers run on WSL Containers (`ASPIRE_CONTAINER_RUNTIME=wslc`, WSL 3.0.4 or later, Aspire CLI 17 or later), not Docker Desktop; that is the one prerequisite beyond the .NET SDK. Integration tests start the same AppHost resources through `Aspire.Hosting.Testing`.

**Infrastructure as code:** every Azure resource (App Service B1, Storage account for club images and database backups, Application Insights, Key Vault; no SQL database, as the club's data is a SQLite file in the web app's home folder) is defined in Bicep under `infra/`, and `Setup-Environment.ps1` sets up each environment from `infra/environments/<name>.json`: Key Vault first, then any missing keys, then Azure, then Auth0 (see `docs/environment-setup.md`). Email goes over SMTP and is off by default: each hosting club's organiser sets up its SMTP account in the app, never in the deployment (decided 2026-12-08). Nothing is created by hand in the portal. Deployment secrets live in Key Vault; club secrets entered in the app are stored encrypted. No secret is ever in the repository.

**Deploying a club:** `./Build.ps1 -Target Deploy` creates the whole Azure environment and deploys the app, asking only for the deployment's settings: resource group, region, deployment name (resource names derive from it), the Auth0 tenant and an optional custom domain. The deployment's public names (name, resource group, Key Vault, region, application name) are in `infra/environments/<name>.json`, which is committed and holds nothing private; everything else (the domain, the Auth0 tenant and client ids, keys) is asked for once and kept in the deployment's Key Vault, or read from a git-ignored file in `private/`, so a re-run asks nothing; the subscription is confirmed each time and never stored (corrected 2026-12-09: it said `.bicepparam`, and an environment of dev or prod). `./Build.ps1 -Target Setup` first checks prerequisites (.NET SDK, WSL Containers, Azure CLI and sign-in). A first deploy ends by printing a one-time setup link; whoever opens it signs in, becomes the first organiser and enters the club's details in the app, and the link then stops working. As built on 2026-12-09: the link makes the first organiser and then stops working, but the club's details are not yet entered in the app (the club's name and the BGG token come from the deployment's keys).

**Build.ps1** is the one script developers and CI both run. Each step is a parameter, so `./Build.ps1 -Target Test` runs only up to that step:

1. **Restore and build** the solution.
2. **Test:** unit, property-based and architecture tests, and Bicep linting. Fast, no containers.
3. **IntegrationTest:** module tests against SQL Server in a container, including migrations, the outbox and the inbox.
4. **E2E:** Playwright journeys against the app started by Aspire, with the clock moved by the test.
5. **Package:** container images and the web app.
6. **Plan:** `az deployment group what-if` shows the infrastructure changes.
7. **Deploy:** applies the Bicep, runs database migrations, then deploys the app. This step only runs with an explicit `-Environment` and needs confirmation, except in CI on the main branch.
8. **Smoke:** after a deploy, signs in as a test member of a test club, checks health, BGG and email, and fails the run if any break.

`-Target Run` and `-Target Perf` sit outside this pipeline: Run builds, then starts the Aspire AppHost for local development; Perf replays a vote-close spike (SSBG voting in the last ten minutes) against a test environment, on demand.

GitHub Actions signs in to Azure with OpenID Connect (federated credentials), so no Azure secrets are stored in GitHub.

## Test strategy

Most confidence comes from fast tests on the domain, because the rules (table building, phases, privacy) are where mistakes would hurt a club night. Slower tests cover what only real infrastructure can show.

| Layer | What it proves | Runs in |
| --- | --- | --- |
| Unit | Each rule in the domain and use cases, with fakes for every port | `Test` |
| Property-based | Invariants hold for thousands of random game nights and votes (below) | `Test` |
| Architecture | Domain and Application reference no EF Core, ASP.NET Core or SignalR; a capability references only other capabilities' Contracts and the SharedKernel, following the dependency direction; Contracts reference only other Contracts and the SharedKernel; front ends (Web, `.Razor`, `.Mcp`) reference only Contracts, the SharedKernel and GameKnights.Api.Client; a strategy references only its capability's Contracts and the SharedKernel, with listed exceptions; only the hosts reference strategies; each use case writes to one DbContext | `Test` |
| Integration | Each module against SQL Server in a container: migrations, outbox, inbox | `IntegrationTest` |
| End to end | A handful of Playwright journeys through the real app started by Aspire | `E2E` |
| Smoke | The deployed app signs in, reads BGG and sends email | `Smoke` |
| Performance | The vote-close spike for SSBG | `Perf`, on demand |

**Property tests.** For any input, every table building strategy that seats people seats nobody twice, keeps every table within its minimum and maximum, seats nobody where a hard placement rule that is on blocks them (keep-apart pairs included; only an organiser's override does that), never gives a seat to someone who didn't register, and returns the same answer for the same input and seed. Borda and STV build the same tables whatever order ballots arrive in, given the same seed for STV's draw, and a withdrawn game's votes always move to the next choice.

**Golden master on metrics.** Past weeks from the sheet, anonymised, are replayed through the app. The test compares outcome measures (share of people seated at a game they ranked, unseated count, table fill) rather than exact seating, so a better strategy passes and a worse one fails.

**Time-travel tests.** The clock is injected through `TimeProvider`, so a test can run a whole week (host call, vote, close, publish, reserve offer expiry, check-in) in milliseconds, including the clocks changing for British Summer Time.

**Privacy tests.** The privacy defaults table becomes a test matrix: for each kind of data, each role, name-only members and visitors, the test asserts what is visible, including in live updates and signed links.

**Seeding test sites and linking testers** (test data only; decided 2026-12-10, FR-038d). A test site is seeded from a scenario file (`tests/assets/senario-*.json`), which holds no emails. A private, git-ignored `private/test-accounts.json` (on a deployed test site, the same values from Key Vault) maps scenario people to testers, by email or by Auth0 user id (sub), with a role: member, host, organiser or system admin. Seeding pre-links each listed person; an entry with a sub is linked at once. On a tester's first Auth0 sign-in, an email Auth0 reports as verified links them to that person with the role and stores the sub, which the link follows from then on, so it survives an email change and a re-seed. An unverified email never links anyone. It never touches a real club's accounts, and no screen sets it.

**Testability built in.** Table building strategies work on the game night's SeatingSnapshot with no database access, and break ties with a seeded, stable rule: STV's final draw uses a seeded random source and is logged. Every outside service sits behind a port with an in-memory fake. Phases advance through one use case that tests can call directly.

**Definition of done.** A change is done when its rules have unit or property tests, the architecture tests pass, any affected journey passes end to end, migrations apply to a copy of production data, and `./Build.ps1 -Target E2E` passes locally and in CI, and the deployed app is usable for it: from a fresh deployment, a person can reach and use the change through the app's own screens and links, with no seed data, database edits or hand-run scripts, and Martin has tried it on the deployed site.

## Usability study plan

Each round uses real SSBG members on their own phones, with five or so people per round, which finds most problems at this scale. Proposed rounds:

| Round | When | Who | What is tested | Passes when |
| --- | --- | --- | --- | --- |
| R0 | Before building | 5 SSBG members, both organisers | Clickable mock-ups of voting and the organiser's Build tables screen | Everyone can rank three games and find their table without help |
| R1 | First slice built | Both SSBG organisers | Seating last month's real weeks from the sheet data | Publishing takes no longer than in the sheet |
| R2 | First slice | SSBG, run alongside the sheet for 3 weeks | The whole Monday cycle | Voting takes under 2 minutes; no week falls back to the sheet |
| R3 | Before switching off the sheet | First-time visitors, members without BGG, members without a smartphone | Joining, signing in by email code, voting by proxy | Every task completed; nobody needs the WhatsApp group to explain it |
| R4 | Second club joins | Organisers of another club deploying their own copy, and their members | Setting up a club, choosing a preset, a first week | The club runs a week without help from Martin |
|  |  |  |  |  |

Findings go into the backlog with the round and task that found them; a round repeats if its pass condition fails.

## Running cost

Launch SSBG (about 50 people a week) on the free tiers for about $0.50 a month, or about $14 a month always on, which is the chosen setup because vote night must not hit a cold start. Each other club that deploys its own copy pays its own similar costs.

Prices are US-dollar list prices from Microsoft's pricing pages, found through web search; the pages themselves could not be opened from this session. Check each in the Azure Pricing Calculator for UK South in pounds before budgeting.

**Usage assumed:** one game night a week; SSBG with about 50 attending each week, about 5 notifications each per game night, so about 22 messages per person a month. Attendance figures are from the club organisers. SSBG grew from 20 to 100 people over 4 years, about 50% a year; at that rate, growth at SSBG keeps email under $2 a month for years.

| Component | Option | List price | One club (about 50 people) | Larger club (per 1,000 people) |
| --- | --- | --- | --- | --- |
| Web app, API and workers (one host) | Container Apps consumption / App Service B1 Linux | Free grant each month: 180,000 vCPU-seconds, 360,000 GiB-seconds, 2 million requests / about $13.14 per month | $0 (scales to zero; cold starts) | From $13.14 flat (always on); size depends on load, not yet known |
| Database | SQLite file in the web app's home folder | Part of the B1 plan's 10 GB of storage | $0 | $0 while it fits in the plan's storage |
| Sign-in | Auth0 (one tenant per deployment) | Free plan: 25,000 monthly active users | $0 | $0 up to 25,000 people |
| Notifications | Email by SMTP through the club's own mail account, and web push | No charge from Azure; whatever the club's mail account costs it. Push free | $0 | $0 from Azure; a mail account that allows that many messages |

Corrected 2026-12-09: the Notifications row priced Azure Communication Services email (about $0.30 a month for one club, about $5 per 1,000 people). Email has been SMTP with the club's own account since 2026-12-08, so that cost is gone.

Totals by setup:

- **SSBG, scale to zero:** about $0.50 a month. Trade-offs: slow first page after idle, no SLA, phase timers need a Container Apps job, and the database may pause if the free allowance runs out.
- **SSBG, always on (chosen):** about $13 a month (App Service B1; email adds nothing in Azure).
- **Not counted:** monitoring (Application Insights), backups beyond the defaults, the domain name, any BGG licence fee, and, for native apps, the Apple Developer Program ($99 a year) and Google Play registration ($25 once).

**BGG licence:** the BGG XML API needs a registered application token (required since autumn 2025) and a "Powered by BGG" credit. The code is open source under the MIT licence (decided) and ships with no token: each deployment registers its own BGG application token and configures it before first use (decided). The app is free, with no fees or ads. Each deployment follows the [XML API Terms of Use](https://rpggeek.com/wiki/page/XML_API_Terms_of_Use) under its own token; the app doesn't compete with BGG.

Sources: [App Service Linux pricing](https://azure.microsoft.com/en-us/pricing/details/app-service/linux/) · [Container Apps billing](https://learn.microsoft.com/en-us/azure/container-apps/billing) · [Azure SQL free offer](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-offer) · [Auth0 pricing](https://auth0.com/pricing) · [ACS email pricing](https://learn.microsoft.com/en-us/azure/communication-services/concepts/email-pricing) · [BGG XML API commercial use](https://rpggeek.com/wiki/page/BGG_XML_API_Commercial_Use) · [BGG XML API](https://boardgamegeek.com/wiki/page/BGG_XML_API) · [Web push on iOS (WebKit)](https://webkit.org/blog/13878/) · [Apple Developer Program enrolment](https://developer.apple.com/support/enrollment/) · [Google Play developer registration](https://support.google.com/googleplay/android-developer/answer/6112435)

## Difficulty, releases and risks

Overall difficulty is medium. CRUD and BGG import are routine; the effort goes into the phase engine, seating and notifications. No time estimates are given: they depend on who builds it and how many hours a week.

**Releases**, each one usable on its own:

1. **Replace the sheet for SSBG:** everything the sheet does today, so no one loses anything. People and profiles with BGG and BGA usernames; co-organisers; the club link for name-only members, which is also how people join (decided 2026-12-09, in place of an open link per night and invite links), and member import (a one-off script that calls Add a name-only member); recurring game nights with calendar exceptions; Democracy and Sortition with phase timers, table building By hand, with Borda, with STV and by Players claim seats, and organiser override; reserve list, swaps, guests, walk-ins and check-in; BGG lookup; a game tutorial link per table and the newcomer flag (both in the first slice, decided 2026-12-09); the teaching choice on each nomination and the placement rules Keep-apart pairs, Newcomers off heavy games and Newcomers at teaching tables (first slice) and Fairness (second slice), decided 2026-12-09; voters' "Needs a teach" and "Knows the game" answers, with the placement rule Players who need a teach at teaching tables (first slice; the play data offer comes with play history in release 3); plain-language help on every screen; email and web push notifications; CSV and printable export of registrations and tables, so a night can run on paper if the app is down; basic stats (attendance from check-ins and the games that ran, as a composed screen); import of the sheet's history where names can be matched (a one-off script that calls the use cases).
2. **Help the players:** hover card, linked BGG collections and want-to-play sync, in-app ratings, club library (built by syncing members' BGG collections, with search, filters and each game's owners, and built for a large library; see Club library and game requests) and game requests, the For sale section (decided 2026-12-09, for this release: members' own listings, and what BGG's marketplace allows for members with a BGG username), the first three ranking algorithms, host suggestions (Requests, Most popular), privacy settings, and the first table analyses (demand vs seats, forecast tables). Releases 1 and 2 together are the first release.
3. **Automate:** auto-publish, play history recorded at the close of each night (with Shelf of shame and Not played yet), club night history read from Play history (its first, simpler form, read from Seating's final tables, is proposed for release 1), fairness and mixing analyses, the Sit-with and Mixing placement rules (keep-apart moved to the first slice on 2026-12-09, as the Keep-apart pairs rule), audit trail viewer.
4. **Extend:** more presets, ranking algorithms and analyses, yearly stats as the yearly summary for the club and for each member (see Yearly summary), native iOS and Android apps if the installable web app falls short.
5. **Open source:** a deploy guide and one-command setup (Bicep and Build.ps1) so another club can run its own copy; the Optimiser table building strategy (OR-Tools).

**Later:** special game nights (trips, conventions); what-if previews for analysis settings; whole-club data export; an offline table list for poor signal at the venue.

**Risks**

| Risk | Effect | Mitigation |
| --- | --- | --- |
| BGG rate limits or outages | Slow or failed imports | Queue, retry, and cache every game locally; collection sync shares the one throttled, leased worker, fetches details in batches and only when missing or stale, and spreads refreshes over the week |
| A large club library (about 2,730 games at SSBG) | Slow pages; a first sync that floods BGG | Paging, search and filters in the database on indexed columns; a performance test at 3,000 games; sync queued behind nominations |
| BGG licence terms | Commercial use refused or charged | Free and open source (MIT), so non-commercial; each deployment registers and configures its own BGG token (decided) |
| Members stay on WhatsApp | Low use of the app | Post links into WhatsApp; make registering one tap |
| Seating feels unfair | Loss of trust | Show why each player got their seat; organiser override |
| Raffle seen as rigged | Loss of trust | Publish the ticket counts (a requirement since 2026-12-09: each member sees their own, the night page explains the draw, and everyone's show once the draw is done; see Sortition); keep draws in the audit trail |

**Open questions**

- [ ] Confirm the proposed rules in Democracy (host call and after publishing), Game nights, attendance and reserves, and the privacy defaults table, including the 2-year retention period.
- [x] Licence: MIT (decided). BGG access: each deployment registers and configures its own BGG application token (decided). Corrected 2026-12-09: the token is asked for at deploy and kept in Key Vault, not entered in the app.
- [ ] Set an alert on the web app's storage use; act when it passes 80% of the plan's 10 GB.
- [ ] Confirm the first-release scope: the First slice, and the second strategy added to Game offering (Curated).
- [ ] Choose a second game reference source (not manual entry).
- [x] Table building (decided 2026-12-09): extension points have strategies; the four stages stay, with stage 4 named Table building; voting only collects ballots; the games that run and the seats are decided together at table building, which Seating owns; By hand and Borda are in the first slice and STV in the second (superseded later the same day: STV is in the first slice too; see "STV in the first slice" below); STV's quota is the game's maximum players and its final tie-break is a logged, seeded draw; Borda gives 4th and lower ranks 0; OK and no marks are hidden only on nights that start as STV; a night offers several strategies with a default; STV is not restricted by the rank limit but warns at 3 ranks or fewer; there is no separate extension point for views of the votes; Elected hosts wait. Also decided 2026-12-09: Democracy's default is Borda, with By hand and STV also offered (superseded later the same day: the default is By hand; see the next entry but one); under Players claim seats, anyone unclaimed at the cut-off goes on the organiser's unseated list (By hand); Seating publishes TablesBuilt for the audit trail; STV counts each host's offer as its own table; participants who don't vote are placed last by their ranking algorithm under Borda, and go on the unseated list under STV and By hand.
- [x] Capacity and the number of games (decided 2026-12-09): capacity is unlimited by default and a club may set a limit; registrations are never refused when no limit is set. The organiser decides how many games run: Borda and STV propose a number in their draft, the organiser sets or changes it on the Build tables screen, neither hosts nor the venue's tables fix it, and games need not run with full tables.
- [x] Organiser's answers (decided 2026-12-09): a club runs as many tables as it likes. The Vote Stats values (3, 2, 1, and 0.5 per comment mention) are confirmed for SSBG and are club settings. The Build tables screen always shows each game's points and its voters, under every strategy, By hand included. No free-text comments: special arrangements go by private message outside the app; OK marks stay. Democracy's default table building strategy is By hand, with Borda offered and STV when built, replacing the earlier Borda default. A host's ballot defaults to their own games and they can choose others; a host can see the points for their own games. Two hosts with the same game normally happens only at the organiser's request, and the Build tables screen lists other owners of an oversubscribed game once the library is built.
- [x] Corrections and a further answer (decided 2026-12-09): a club may set a table limit (for example 10 tables); it caps the number of games that run, never the players per game, and is not a seat limit; with none, the club runs as many tables as it likes. This replaces "the venue's tables are a guide, not a limit" in the two entries above. The club sets the points per rank as defaults and the organiser can customise them for a night, as night-level settings that are snapshotted. Hosts do not need accounts: a name-only member can nominate through the open link and an organiser can nominate for them. Any feature that needs an account is still shown, locked and marked "Login required".
- [x] Tutorials and the newcomer flag (decided 2026-12-09): the per-table game tutorial link and the newcomer flag are in the first slice. Help is provided throughout: plain-language in-app help on every screen, for people with no technical skills. Organisers can change any member's settings, signed-in members' included, audited (reversed 2026-12-10, plan NM-35: an organiser cannot open or change another member's settings; removed in T243).
- [x] Close times (decided 2026-12-09; "and registration" removed the same day, there is no registration phase): nominations and voting close when the organiser decides, or on an automatic schedule; each series and night chooses. SSBG's organiser decides: manual close is the default and a scheduled close is a setting.
- [x] Number of games and STV's quota (decided 2026-12-09): the organiser selects the number of games, defaulting to participants divided by the average table size, rounded up; STV's quota is the maximum players the host selected for that game (BGG's if none).
- [ ] Next ratification: principle 2 and the organiser requirement "No AI in key parts" still list "scoring" among the fixed rules; change it to "table building". The constitution's principle II needs the same change, and its Architecture Rules still use the old word for a strategy.
- [x] Decide how STV's count applies keep-apart pairs, the newcomer rule, sit-with requests and recent fairness; until then the organiser adjusts the draft. Decided 2026-12-09: they are placement rules, applied on top of every strategy. Under STV a hard rule means the person cannot stay at that game and transfers to their next choice; soft rules break ties for who stays at a full game, in the organiser's rule order, before the seeded draw.
- [x] Placement rules (decided 2026-12-09): a new extension point, owned by Seating, for rules about where a person may or should sit, applied on top of whichever table building strategy runs, so no strategy has its own copy. Each rule is a strategy in `Seating/PlacementRules/<Name>/` with its own settings, help and organiser admin page; it declares its kind (hard or soft) and one check that answers allow, block or prefer with a plain-language reason, and it owns its own data. The organiser chooses which rules apply and their order, can override the list for a night, and can always override any rule, hard ones included, on any seat. By hand: a hard rule is a warning on the seat and a soft rule a hint. Borda: a hard rule skips the seat and soft rules order a contested seat. Players claim seats: a hard rule refuses the claim with a reason and a soft rule is a hint. Anything a strategy could not satisfy is listed on the draft, and table analyses may report rule breaks. First rules: Keep-apart pairs (hard), Newcomers off heavy games (hard), Newcomers at teaching tables (soft) and Fairness (soft); later Sit-with and Mixing. The newcomer rule was split in two, each chosen on its own. Who is a newcomer is shared data, Membership's newcomer mark: flagged automatically for the first N nights of the person record, with an organiser able to mark or unmark; a person without an account who types their name afresh on a new device looks new, which picking their name from the list, unmarking or merging puts right. This replaces "rules every strategy keeps" for people.
- [x] Teaching (decided 2026-12-09): each nomination has a teaching choice, "Watch a video" (the default), "Willing to teach" or "Must watch a video". It is a suggestion only: nothing is enforced, and time gets at most a gentle hint. It shows on the game, the vote screen, the game night page, the Build tables screen and the tables link.
- [x] Teach answers (decided 2026-12-09): when voting, for each game they list, a voter can say "Needs a teach" or "Knows the game"; it is optional and unanswered by default, and the voter always chooses. For signed-in members the app can offer how many times they have played the game and how long ago, from play history and, where linked, BGG plays, possibly with a suggestion, and never sets the answer. Hosts see how many of their likely players need a teach; Voters by game and the Build tables screen show it; the soft placement rule Players who need a teach at teaching tables uses it; and it can feed the gentle time hint. The voter's choice and its display are first slice; the play data offer waits for play history and BGG plays in later releases.
- [x] "Volunteer as Table Host" (decided 2026-12-09): the profile switch once called "Volunteer as Table Lead" has this name. It is the opt-in to the host raffle and belongs to the Raffle host selection strategy that Sortition uses, not to every club: Raffle adds it to every member's profile when the club uses it. A name-only member opts in on the open link, or an organiser sets it for them.
- [x] Decided 2026-12-09, what was worded for teach answers and the host switch: a voter can answer for ranked games and for games marked OK; the answer is seen by the voter, organisers and, as a count, the host, and not beside people's picks; Players who need a teach at teaching tables is in the first slice; a newcomer's "Knows the game" switches Newcomers at teaching tables off for that game; the teach allowance is still added only when the host is "Willing to teach"; and "Volunteer as Table Host" is off until the member turns it on.
- [x] Decided 2026-12-09, what was worded for the placement rules and teaching: Fairness in the second slice with the other three rules in the first; Fairness looking back 4 weeks by default; the three first-slice rules on by default on a new deployment; keep-apart pairs moving from Membership to the Keep-apart pairs rule; a player refused by Keep-apart pairs being told only that the seat is not available; a host never being moved from their own game by a rule; the teach allowance counting only when the host is "Willing to teach"; and counting a person's first N nights from the nights they registered for until check-in is built.
- [x] Club night history (decided 2026-12-09): a club-wide view of past game nights, each with its tables and each table's game, host and players. Play history owns the read from release 3, built from TablesFinalised and GameNightClosed.
- [x] Club library at scale (decided 2026-12-09): the library is built by syncing members' BGG collections, with filters and each game's owners shown, and is designed for a large library (SSBG's holds about 2,730 games): paging, search and filters in the database, and sync throttled through the one BGG queue.
- [x] Yearly summary (decided 2026-12-09): the app produces a yearly summary for the club and for each member, in the manner of the "SSBG Wrapped" the organiser publishes by hand, built from club night history and play history. It is the yearly stats of release 4.
- [ ] Yearly summary, which stats: when the organiser's "SSBG Wrapped 2026" is released, compare it with what the app holds and decide which stats the app produces, for the club and for a member. None is fixed until then.
- [ ] Confirm what was assumed for the yearly summary: the organiser looks over and publishes the club's summary, and nothing goes out on its own; it can be shared into WhatsApp as a link or a picture, first names only; a member's own summary is seen only by them unless they share it; the organiser sets its title.
- [ ] Confirm what was worded for club night history and the library: an earlier, simpler club night history in release 1, composed from GameNights and Seating's final tables; members see past nights, visitors do not; whether "Hide from tablemates" hides a name in past nights; a library page of 50; the under-a-second measure at 3,000 games; and refreshing stale library games a share each night.
- [x] One club link (decided 2026-12-09): one link per club, the same until an organiser resets it, granting everything that needs no login. It replaces the open link per night, the invite link and the read-only tables link (`/t/…`); `/join/…` remains only as "Sign in instead"; there is no closing it, only reset. Entries above that say "open link" or "tables link" were written before this and stand as history: read them as the club link and the tables on it.
- [x] The club's look as built (2026-12-09): the SSBG theme is dark, as in the design canvas; themes have a folder with `theme.json` and, for SSBG, the logo; the logo replaces the initials in the header and shows on the home page and the centred pages; the theme roles gained `--head-weight`, `--logo`, `--logo-display` and `--mark-ink` (see Layout and club theme).
- [x] Status colours (decided 2026-12-09): the hues for OK, 3rd pick, warnings and errors are the same in every theme, and a dark theme may use lighter tints of them so they read on black. This replaces "fixed colours in every theme".
- [x] Standing open table (decided 2026-12-09): a table with no host and no game that any registered participant can join, for drop-ins and casual play; a club or night setting, usable in any selection mode, alongside the walk-in and open-seat rules.
- [x] Going, Maybe, Can't make it (decided 2026-12-09): a registration is one of the three, with the counts shown against capacity, for example "2/36 attending, 0 maybe". It is an optional club setting, off by default (decided later on 2026-12-09).
- [x] Raffle tickets visible (decided 2026-12-09): each member sees their own ticket count, the night page explains in plain language how hosts are drawn, from the Raffle strategy's own sentence, and everyone's counts are shown once the draw is done.
- [x] Maybe, what was proposed is decided (2026-12-09; the next entry says what the "Still to answer" part came to): it holds no place, does not count towards the hosts drawn and earns no raffle ticket; a Maybe can switch to Going while places remain; a Maybe is not seated until they say Going; Can't make it is what withdrawing records. Still to answer: whether a Maybe may vote or nominate before saying Going, what the count shows when the club has no capacity limit, what happens to people who answered Maybe if the club turns the setting off (proposed: they stay Maybe until they change it, and no new Maybe is taken), and which slice builds it (registration is in the first slice; proposed: after it, so the first slice ships Going only).
- [x] Maybe, the answers (decided 2026-12-09): people who answered Maybe stay Maybe if the club turns the setting off, and no new Maybe is taken; with no capacity limit the page shows the counts alone; it is built after the first slice, which ships Going only.
- [x] Maybe, voting and nominating (decided 2026-12-09; it was the last open part): people sign up to a night, so only those signed up (Going) vote and nominate. A Maybe does neither until they say Going.
- [x] No registration phase (decided 2026-12-09): signing up and voting are one act; a member adds their name and ranks games, and that signs them up for the night. A Democracy night has two phases, Host call then Voting. Table building is the organiser's work after voting closes, not a phase. Earlier text naming a registration window, phase or close time is superseded.
- [x] Phases belong to the selection mode (decided 2026-12-09): each mode has its own phases (Democracy: host call and voting), so their settings sit under that mode, not in general club settings.
- [x] Features belong to their modes (decided 2026-12-09): in Democracy, nominating a game is what makes you a host; there is no "offer to host" step. Offer to host (Volunteer as Table Host), raffle tickets, host pick and players claiming seats belong to Sortition only.
- [x] STV in the first slice (decided 2026-12-09): STV is a first-slice table building strategy, built and offered beside By hand (the default) and Borda. Its rules stand: the quota is the game's seat limit, a surplus moves as whole people, and the organiser is warned when the night's maximum ranks is 3 or fewer. This replaces "STV in the second slice" wherever an earlier entry says it.
- [ ] Confirm what was proposed for the standing open table: off by default; Seating's, snapshotted with the night; joined by people who are Going, from when claiming opens or tables are published; not a game that runs, so outside the table limit, placement rules and play records; shown as "Open table". Which release builds it is settled (2026-12-09): feature 002, with Sortition and Players claim seats; Sortition, Raffle, "Volunteer as Table Host" and visible raffle tickets are not in the first slice either.
- [ ] Confirm what was proposed for raffle tickets: first names after the draw; a name-only member sees their own count through the club link; the counts shown are those kept with the draw in the audit trail.
- [x] For sale (decided 2026-12-09): a For sale section where everyone, name-only members included, can list games they want to sell; for members who signed in and added their BGG username, their BGG marketplace listings are shown or linked; no payments in the app.
- [x] For sale, what was proposed is decided as written (2026-12-09): a listing holds the game, a price or "offers", one of five conditions, a note and the seller's first name; contact stays outside the app; seen by anyone with the club link and by signed-in members, not by visitors; a listing expires after 60 days unless renewed; Library owns it, with a Sale listing sources extension point (In-app listings, BGG GeekMarket); release 2, with the library. Decided with it: the 60 days is a club setting; a name-only member's listing is changed through the club link; an organiser can remove any listing; a member can turn off the BGG part; and the names Sale listing sources, In-app listings and BGG GeekMarket stand.
- [ ] For sale, to check against BGG before building (task T187; the one part of For sale still open): that the collection's "for trade" flag can be read for a member; whether the XML API's per-game marketplace listings are current and name the seller; whether a user's own GeekMarket listings have any public API; the addresses to link to; and that BGG's terms allow showing marketplace data. Where the answer is no, the app links out.
- [x] System admin area (decided 2026-12-09): an area separate from the organiser screens that holds Theme, Email setup, Import, Export and Backup. Theme and Email setup move there from the organiser area (`/organiser/theme`, `/organiser/email`). Import loads the club's history (for example the SSBG sheet, built by `tools/club-import`), and the build-time import and the page use the same import. Export is the whole club's data, not the per-night CSVs (FR-030). Backup: see backups, take one now, restore. See System admin area.
- [ ] System admin area, to confirm (answered 2026-12-10 except whether sign-in setup appears there; see the entries dated 2026-12-10 below): who may use it (the owner only, or organisers too); which slice or release; how a restore is made safe; the export's format; whether sign-in setup appears there (the BGG token stays in Key Vault, decided); the area's addresses and the names of its operations and tools; whether the theme page checks contrast before saving; and that backups are in fact copied to the `backups` storage container (only the container and its app setting were found).
- [x] The triage of 2026-12-09 (decided by Martin; the full list is in specs/001-first-slice/spec.md, Clarifications, "the plan by journey moment, and the triage", and plan.md section 4i). Decided to exist: installing the site on a phone; the name and Sign out in the top bar; the welcome after joining; a signed-in non-member told to open the club's link; a themed padlock beside account holders; provider-and-subject identity (the earlier one-account-per-email rule is superseded by FR-027b); the club's look on the sign-in page; opening a phase early; ending a series and putting a skipped date back; filter counts; how many are coming on the night's page; a host's own player range, raised with expansions; the tutorial link and teaching choice changeable after voting closes; hosts named on published tables; merges audited; a table's minimum and maximum set by the organiser; the last 6 drafts kept; a second run kept as a proposal; who was told after publishing; the WhatsApp text after moving or cancelling; the role-change email; the tutorial link in the table emails; TLS and removing the saved password on Email setup; organisers reading the audit trail; Import with a preview, a 20 MB limit and name-only people; BGG details refreshed after 7 days; "closes soon" as a setting; seating a latecomer signs them up; a sign-up with no picks. Decided not to exist: the Dashboard link for non-organisers; "Club look" on the dashboard; "Fit the phases around this date"; a second "open" email on reopen; "current night" addresses and club link operations with no night; the automatic preferred mark; the Suspended state; Save draft; sign-up time and channel on the print page; the club link copied on club defaults; an import that changes club settings; names made from emails; `ScoringMethod`, "Seating approach" and "Allocator"; a table limit of 12; email from deployment configuration outside development; club images storage; SQL Server.
- [x] No club's values built in (decided 2026-12-09): SSBG's Monday, 19:00 to 23:00, Europe/London and 15-minute teach allowance are not product defaults. The club's name, time zone, venue and teach allowance are asked for at first run; each series has its own day and times. The club defaults have an optional usual night and start time again, empty by default, as the starting values for a new series or one-off night (Martin, 2026-12-10, overriding T206, board 11).
- [x] Logs (decided 2026-12-09; built, f57efe8): the site sends its console, application and HTTP logs to the club's Log Analytics workspace, with Application Insights. No names or personal data go into telemetry.
- [x] Newcomers off heavy games blocks at the weight limit and above ("no 3.0+"; decided 2026-12-09, correcting "above").
- [ ] Needs Martin: the open questions a builder would otherwise have to guess are listed once, in specs/001-first-slice/plan.md section 9 (NM-1 to NM-27 answered 2026-12-10, NM-25 and NM-26 in part: the reminders' default channels, and whether SSBG's backup schedule is the product default, are open).
- [x] System admin area (decided 2026-12-10): only the owner uses it, whoever ran first run plus people they name, through a new system admin role. The area and the moves of Theme and Email setup into it are slice 1; Import, Export and Backup come in a later slice (moved into slice 1 the same day, NM-26, below). Its pages are `/admin/theme`, `/admin/email`, `/admin/import`, `/admin/export` and `/admin/backups`, with an "Admin" link in the header seen only by system admins. Its tools are `import_club_history`, `export_club_data`, `list_backups`, `take_backup` and `restore_backup`, with API operations named to match.
- [x] Export and Backup (decided 2026-12-10): Export is one JSON file, the same shape as the club import file. A restore is confirmed by typing the club's name and takes a backup automatically first. Backups are stored in blob storage, and a scheduled worker that actually takes backups into the blob container is to be built.
- [x] Theme contrast (decided 2026-12-10): the contrast check organisers see on the Theme page is removed; the automated contrast test stays.
- [x] Signing up (decided 2026-12-10): a person can add their own name during the Host call and late, after Voting closes; a late sign-up carries no ballot and table building fits them in. Sign-up does not close when voting closes.
- [x] Nominating signs the host up (decided 2026-12-10): nominating a game signs the host up for the night. "Signed up" means on the night's list: counted and seated by table building, shown on the sign-up list and sent the night's emails. Their nominated game counts as one of their picks.
- [x] Navigation (decided 2026-12-10): follow the design canvas, and rebuild the entire navigation. It must support members, organisers and system admins (organisers and system admins may also be members who take part), as one menu or several. It is not designed yet: a new design must be approved by Martin before any of it is built. (Approved later the same day: layout C, below.)
- [x] "Use with your AI assistant" (corrected 2026-12-10): it was never decided that it goes in a member's menu. It is not in any menu: it is only on the person's own admin page, which has an MCP page telling them how to use it.
- [x] Navigation layout C (decided 2026-12-10): approved for build ([docs/design-canvas/navigation/project/OptionC.dc.html](../docs/design-canvas/navigation/project/OptionC.dc.html); A and B are history only). A short header: Nights; Organise for organisers; Admin for system admins; the person's name, a Me menu. A side menu inside Organise and inside Admin. On a phone up to three bottom tabs (Nights, Organise, Me). Organise and Admin items are hidden, not disabled, for people without the role. See Information architecture.
- [x] The club link for Nights (decided 2026-12-10, replacing the "remembered club link" decided earlier that day): nothing is stored on the account; a deployment has one club, so for a signed-in member the app resolves the club's current link itself, and Nights opens the club's nights (`/n/{link}`).
- [x] The current night first (decided 2026-12-10, like the sheet): arriving by the club link, at Home for a person whose club link is known, or through Nights, with exactly one active night shows that night's page directly; with two or more active nights, the nights list.
- [x] An "active" night (decided 2026-12-10): from when its Host call opens until the night has happened (its date and time have passed).
- [x] No active night (decided 2026-12-10): the nights list, with the next scheduled night at the top and a line saying when it opens.
- [x] The organiser menu label for night control is "Nights and series" (decided 2026-12-10).
- [x] Admin on a phone (decided 2026-12-10): under Me, shown only to system admins; no fourth tab.
- [x] "Use with your AI assistant" (decided 2026-12-10): in no menu and on no tile; only a page reached from inside the person's own account page. The home tiles for it go.
- [x] The side menus (decided 2026-12-10): Organise: Dashboard, Nights and series, Build tables, Members, Policies, Club settings, Audit trail. Admin: Theme, Email, Import, Export, Backups, System admins.
- [x] The account page's route (decided 2026-12-10): `/me`. Your emails moves to `/me/emails` (was `/me/channels`); later on 2026-12-10 the page became Notifications at `/me/notifications`, and `/me/emails` redirects there. The MCP page is `/me/ai-assistant`, reached only from inside `/me`.
- [x] Theme and Email (decided 2026-12-10): moved to `/admin` as they are; any visual change needs an approved board.
- [x] The night's page, board 1 (decided 2026-12-10, FR-055c, T233): layout C's header with the board's body as drawn; "Host games" in the "Coming along?" card opens the BGG search and the host's nominations in place, above "Games offered", with the other hosts' games and who picked them in view; a "Not on BGG? Add it yourself" link in that search opens the NM-28 form; one phase pill per phase from the night's timeline, with its close date and time or "until an organiser closes it"; with no capacity set, "{n} coming" and no bar; the footer's fixed bit.ly link becomes the club link with a Copy button; the games search (complexity band, host, BGG mechanism) stays beside the people search; published tables move to the board 4 page, linked from the night once published; "Join the club" and sign-in go to layout C's header and Me menu; the "Game nights" list above the night is dropped; the help note stays, at the end; one hero line for each state (voting closed with late sign-up and no ballot, tables published, cancelled or moved); on a phone the sections stack in the board's order above the bottom tabs, accepted for now.
- [x] The nights list, board 17 (decided 2026-12-10, FR-055d, T230): every scheduled night is listed; an unopened night opens board 1 with "Not open yet — opens {when}" and no actions; "Join the club" (the name step) shows first, in its current look, only to a browser with no name; each night shows its phase, close time and "you're hosting", and the nights view's MCP tool returns the same; tags "Open now" and "Next night"; phone tabs as drawn.
- [x] Policies, board 18 (decided 2026-12-10, FR-044a, T221, T222): club, series and night policies screens are all built now (`GET · PUT /api/series/{id}/policies`, `GET · PUT /api/game-nights/{id}/policies`; `get_policies` and `set_policies` with a scope of club, series or night); a series or night inherits until changed and a night freezes its policies when it opens; it turns policies on or off and changes settings, in the club's order; groups shown: Keep apart always, Newcomers when NewcomerNights is 1 or more, Teaching when any series uses a teaching choice, any policy that is on; "Manage pairs (n)" expands in place; "Mark new" leaves the page and stays on Members (board 10); one "Save policies" and "Cancel", pairs save at once; the host's table-teach switch is `PUT /api/game-nights/{id}/nominations/{nid}/table-teach`, tool `set_table_teach`. Fairness stays hidden: it is feature 002's and not built here.
- [x] One nominate route (decided 2026-12-10, FR-012c): there is no separate hosting page. On the night's page (`/n/{link}/nights/{id}`) a "Host games" button opens the game search and the host's own nominations in place, while the other hosts' games and who picked them stay in view. `/host-call` and `/n/{link}/nights/{id}/host` both go to the current night's page (current night first, T230); T231 removes the separate page.
- [x] Game type (decided 2026-12-11, FR-013, FR-018a, T248): the shared game finder (night page, vote screen, Collection, Find a game) gains a "Game type" multi-select and each game card shows its type chips, from BGG's subdomains; the board, [board 32](design-canvas/GameType.dc.html) and phone [32b](design-canvas/GameTypePhone.dc.html), approved by Martin 2026-12-11.
- [x] Board 1's phase pill after the host call reads "Host call closed" (decided 2026-12-11).
- [x] The header and footer (decided 2026-12-11): the header stays within the page width and never wraps; the footer has the "Powered by BGG" logo and a link to the GameKnights repository.
- [x] The claim step (decided 2026-12-11, replacing "a simple list"): "Are you one of these people?" is a short card over the night page with a name search, 3 to 5 suggestions, a confirm on pick and never the full list; a member whose account is already linked never sees it (FR-006a, T234).
- [x] Past nights and a past night (decided 2026-12-11): boards 20 v2, 33 and 33b approved; `/past-nights/{date}`, `GET /api/past-nights/{date}` and `get_past_night`; every date shows its year (T235).
- [x] A table's player count always includes its host, once (decided 2026-12-11).
- [x] Stats (decided 2026-12-11): boards 34 and 34b approved; stored, and recomputed when what they depend on changes (T249).
- [x] Newcomer guidance (decided 2026-12-11): built from the extension points and the night's snapshot; boards 35 to 36b are redrawn, with a Sortition example, and await approval (T250).
- [ ] Newcomer guidance, open: SSBG's close days and times as drawn; "Say you're coming" as a fixed first step; whether source tags are hidden on the real page; the night guide at `/n/{link}/nights/{date}/how`.
- [x] Sign-in and notifications email (decided by Martin 2026-12-11): sign-in is the Auth0 identity, never the email, shown read-only on My account; a separate notifications email, defaulting to the email from sign-in, is changed by the member (FR-027b, T251).
- [ ] Notifications email, open: (a) confirm a changed one by a link when SMTP is configured, stored unconfirmed without (proposed); (b) organisers do not see it (proposed).
- [x] Games not on BGG (decided 2026-12-10, FR-012d): a host can nominate a game that isn't on BGG (T232). Decided 2026-12-10 (NM-28): the host enters a name, minimum and maximum players and playing time, and may give weight, a link and a picture; it shows on the same game card with a "Not on BGG" label in place of the BGG link and rating, and a plain placeholder without a picture; it is saved in the club's games so anyone can nominate it again, its host can edit it, and the BGG refresh skips it; a rule that uses weight does not apply without a weight, and Build tables shows the organiser a "no weight" hint.
- [ ] An `/admin` landing page (proposed: a short list of the area's pages, the target of the header Admin link; it would need a page row and design approval).
- [ ] Organiser pages check the organiser role on each page (proposed by the review; the defect is task T229) and the "Dashboard" header link for non-organisers goes (already decided 2026-12-09, T203).
- [ ] Series under Nights (proposed: `/organiser/nights/series`, with a redirect from `/organiser/series`).
- [ ] Policies linked from Build tables and Series (proposed, besides the Organise side menu).
- [ ] What the home page's "Your pages" tiles become once the navigation is rebuilt (not answered; Your emails sits inside `/me`, decided 2026-12-10).
- [x] Democracy's host selection strategy (decided 2026-12-10): renamed "Open host call" (it was "Volunteer").
- [x] "Closes soon" reminders (decided 2026-12-10): up to 3 reminders, each on its own timer before a scheduled close, configurable; each goes to browser notifications, email, or both. Browser notifications are new and needed by this decision; their design and which slice builds them were not decided then (slice 1: NM-25, below).
- [x] Table teach (decided 2026-12-10): the club's policies set whether "table teach" (players who need a teach at teaching tables) is on or off by default; each host can override it for their table.
- [x] Policies (decided 2026-12-10): placement rules are renamed Policies; strategies stay strategies, and the earlier ban on the word "policy" no longer applies to them. One shared page, as built, with policies grouped by the feature they come from and pertain to, showing only policies that apply to things that are configured. There are Club policies, and Night and series policies that take the club's default but may differ; the inheritance must be well tested.
- [x] Organiser tools (decided 2026-12-10): `nominate_for_member`, `sign_up_for_member`, `list_strategies`, `change_night` and `set_table_players`.
- [x] Newcomers (decided 2026-12-10): organisers are not flagged as newcomers, as built.
- [x] Unpublish tables (decided 2026-12-10): later, not in the first slice; organisers can still move seats after publishing.
- [x] The design canvas (decided 2026-12-10): exported into the repository with each board's approval status, linked from each page in the plan, and kept up to date for each page.
- [x] Host call (decided 2026-12-10): adding your name and clicking "Host games" makes you a host, and then you pick games, so it is still two stages, host selection then game offering. Which strategy owns the Host call phase in code was left open, then closed the same day (below).
- [x] Phases belong to the selection mode (decided 2026-12-10, NM-21, as decided 2026-12-09): Democracy declares its phases, Host call then Voting. Strategies do not own or contribute phases; they run inside the mode's phases. The flow is unchanged: open the app, click "Host games", then pick games; one engine for all nights.
- [x] Naming another system admin (decided 2026-12-10, NM-24): a "System admins" page at `/admin/people`, picking from the club's members who have an account, to add or remove; API `PUT` and `DELETE /api/admin/system-admins/{personId}`; MCP tools `add_system_admin` and `remove_system_admin`; a caller who is not a system admin is refused with 403 `not-system-admin`; there is always at least one system admin; the role lives in Membership and every change is audited. A new page: built only once Martin has approved its design.
- [x] Browser notifications (decided 2026-12-10, NM-25): slice 1, alongside email, because email is unlikely to be available at launch and cannot reach people who do not sign in. Each of the 3 "closes soon" reminders can go by email, browser notification or both; they default to 12 hours, 5 hours and 1 hour before a scheduled close. The "turn on notifications" control, and where it lives, needs a design Martin approves.
- [ ] The default channels of the 3 "closes soon" reminders (NM-25): not given.
- [x] Import, Export and Backups (decided 2026-12-10, NM-26): slice 1, the pages, restore and the scheduled backup worker writing to blob storage, so that end-to-end test scenarios can be run; their pages need designs Martin approves. How often backups run and how long they are kept is a setting the system admin chooses on the Backups page; SSBG's values are weekly on Tuesday, kept 30 days.
- [ ] Whether SSBG's backup schedule (weekly on Tuesday, kept 30 days) is also the product default (NM-26).
- [x] One name at every layer (decided 2026-12-10, NM-27): once a name is agreed it is used consistently at every layer, following screaming architecture (names say the domain purpose in the users' language). "Open host call" is renamed everywhere: `src/Selection/HostSelection/Volunteer/` becomes `src/Selection/HostSelection/OpenHostCall/`, with its projects and classes; the strategy id is `open-host-call` in the API and MCP; a data migration renames stored nights holding the old name.
- [x] Changes after voting closes (decided 2026-12-10): an organiser can change a nomination's player range or expansions; the host cannot.
- [x] First run (decided 2026-12-10): the teach allowance may be left empty (no allowance added); when the club has no name the first organiser lands on Club settings, not `/organiser`; there is no 19:00 start-time fallback in code, and the series start time is asked at first run.
- [ ] Module name: keep "Seating", or rename it now that it also decides the games that run ("Tables" is the candidate; "TableBuilding" names only the stage).
- [x] UI render mode: Blazor Server (decided).
- [ ] Confirm always-on App Service B1 hosting.
