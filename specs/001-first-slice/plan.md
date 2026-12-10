# Implementation Plan: First Slice — Run the Weekly Game Night Without the Sheet

**Branch**: `001-first-slice` | **Date**: 2026-12-09 | **Spec**: [spec.md](spec.md)

**Input**: `specs/001-first-slice/spec.md`; `docs/design.md` (primary: its dated "decided" entries and
ticked open questions); `.specify/memory/constitution.md`. The plan of 2026-12-07 is kept whole in
[plan.history.md](plan.history.md).

## How to read this plan

This plan is written so the slice can be built without guessing. It has four lists:

1. **Journey moments** (section 4): one row for every thing a person, or the app itself, does in
   slice 1. Each row names who, where, the page, the API operation, the MCP tool, the owning module,
   the settings read, the events, the data, the tests and the requirement.
2. **Pages** (section 5): every page, its route, who may open it, where it sits in the menu, and how
   it behaves on a phone.
3. **Settings** (section 6): every setting, its level, its default and its owner.
4. **Needs Martin** (section 9): everything a builder would otherwise have to invent. Nothing in
   that list is written into a row as if it were decided; a cell that depends on it says `NM-n`.

**Rule used to write it**: a cell holds only what is decided (a dated "decided" entry or a ticked
item in `docs/design.md`, or a Clarification in `spec.md`), what Martin said
(`private/martin-decisions-by-mode.md`), what the mode matrix records
(`private/decisions-2026-12-09.md`), or what the code already does (named "as built", with its
file). Questions and hypotheticals are not decisions.

## 1. Summary

SSBG runs its weekly Democracy cycle in the app, beside the sheet. Slice 1 is Democracy and
everything that belongs to every mode; Sortition (offer to host, raffle tickets, host pick, claiming
seats) is feature 002.

Decisions of 2026-12-09 that shape this plan:

- **No registration phase.** Signing up and voting are one act: a person adds their name and ranks
  games, and that signs them up. A Democracy night has two phases, **Host call** then **Voting**.
  Table building is the organiser's work after voting closes, not a phase.
- **Phases belong to the selection mode.** Democracy's two phases and how they close are settings
  under Democracy, not general club settings.
- **Features belong to their modes.** In Democracy, nominating a game is what makes a person a
  host; there is no "offer to host" step. Offer to host ("Volunteer as Table Host"), raffle tickets,
  host pick and claiming seats are Sortition only.
- **STV is in slice 1**, offered beside By hand (the default) and Borda.
- **No table limit and no capacity limit by default.**
- **Votes are open**: everyone with the club link sees everyone's picks, first names only.
- **System admin area**: a separate area holding Theme, Email setup, Import, Export and Backup.

## 2. Technical Context

**Language/Version**: C# 14 on .NET 10

**Primary Dependencies**: ASP.NET Core minimal APIs; Blazor Web App (interactive server); EF Core
10; SignalR (live picks); .NET Aspire (local); Auth0 (OIDC: email one-time code, Google,
Microsoft); SMTP email, set up in the app; ASP.NET Core Data Protection (the club link, stored
secrets); ModelContextProtocol server at `/mcp`

**Storage**: SQLite file per deployment in Azure, SQL Server locally; one DbContext, outbox and
inbox per module

**Testing**: xUnit, FsCheck, NetArchTest, Aspire.Hosting.Testing, Playwright for .NET, `TimeProvider` fakes

**Target Platform**: Linux App Service B1; phones (iOS Safari 16.4+, Android Chrome) and laptops

**Project Type**: Web application, single deployable (modular monolith)

**Performance Goals**: register and vote from the club link in under 60 s on a phone (SC-001); about
50 members voting in 10 minutes with pages under 1 s

**Constraints**: no passwords; no club id on rows; one use case writes one DbContext; Domain and
Application free of EF Core, ASP.NET Core and SignalR; BGG calls through one leased worker; WCAG
2.2 AA; every drag has buttons; parity (screen, API operation and MCP tool) on every commit

**Scale/Scope**: one club, about 50 participants a week, about 15 offered games, about 12 tables;
96 journey moments, 26 routes, 59 settings (sections 4 to 6)

## 3. Constitution Check

*GATE: passes before Phase 0 and again after Phase 1 design.*

| Rule | How this plan meets it | Status |
|---|---|---|
| I. No harder than the sheet | Rows M02, M22: open the link, add a name, pick games; no sign-in on that path | Pass |
| II. Rules, not AI | Table building strategies and placement rules are pure functions of the seating snapshot and a seed | Pass |
| III. Organisers have the final say | Rows M31, M60, M40 to M43: organisers override registrations, picks, seats and phases; every override audited | Pass |
| IV. Keep data small, keep it fixable | Name-only = name; account = name and email; CSV and print (M71 to M73) | Pass |
| V. Named after the club's work | Modules People, Membership, GameNights, Selection, Seating, Library, Notifications | Pass |
| One club per deployment | No club id anywhere | Pass |
| Dependency direction; one DbContext per use case; outbox | Section 4 names one owning module per row; cross-module change is by the events in `contracts/domain-events.md` | Pass |
| Parity | Every row has page, operation and tool, or a reason in the journey list (`tests/Architecture/ParityTests.cs`) | Pass |
| Nothing a strategy is chosen by code | Rows M47, M50 and tasks T100 to T102, T108, T111 finish the settings snapshot | Open work, no violation |

No violations, so Complexity Tracking is empty.

## 4. Journey moments

**Legend**

- **Who**: **L** = visitor through the club link (a name-only member; no account); **M** = member
  signed in; **H** = host (a person who nominated a game for that night; L or M); **O** =
  organiser; **S** = system admin (who that is: NM-1; as built, organisers); **App** = the app
  itself (a worker or an event handler).
- **Mode**: **All** = every selection mode; **Democracy** = Democracy only. Sortition's moments are
  feature 002 and have no row.
- **Stage**: the stage and strategy the moment belongs to, and the phase it needs open.
- **Page**: route · Razor component · project. Projects: **GN** =
  `src/GameNights/GameKnights.GameNights.Razor`; **VOL** =
  `src/Selection/HostSelection/Volunteer/GameKnights.Selection.HostSelection.Volunteer.Razor`;
  **HP** = `src/Selection/GameOffering/HostPicks/GameKnights.Selection.GameOffering.HostPicks.Razor`;
  **RC** = `src/Selection/ParticipantChoice/RankedChoice/GameKnights.Selection.ParticipantChoice.RankedChoice.Razor`;
  **SEAT** = `src/Seating/GameKnights.Seating.Razor`; **MEM** =
  `src/Membership/GameKnights.Membership.Razor`; **NOT** =
  `src/Notifications/GameKnights.Notifications.Razor`; **WEB** = `src/Hosts/GameKnights.Web`.
- **API**: every route is under `/api` unless it starts with `/n/`, where it is `/api/n/…`, or is
  marked "(page address)". Bodies and full refusal lists are in
  [contracts/http-api.md](contracts/http-api.md). Refusals named here: **link** = 404
  `link-invalid`; **acct** = 403 `account-holder` (the person has an account, so the link cannot
  change their entries); **closed** = 409 phase closed; **full** = 409 `night-full` (only where a
  capacity limit is set); **org** = 400 `sign-in-required`, 403 `organisers-only`; **mem** = 403
  `members-only`.
- **Tool**: the MCP tool (account holders only). "none: name-only" = name-only members have no
  account and the MCP server needs one, the journey list's recorded reason.
- **State**: Built · Part (built in part; the task says what is missing) · Not built.

### 4a. Getting in and finding your way (all modes)

| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M01 | See the public home page at the bare address | All | none | anyone | `/` · `Pages/Home.razor` · WEB | GET `/club/look` | none: a page that links into the journeys | Membership · club look query | Club name, theme (club) | none | ClubSettings | to write: `tests/E2E/PublicPagesTests.cs` (T198) | FR-001c, FR-001d | Built, untested |
| M02 | Join by name through the club link | All | none | L | `/n/{Link}` · `Pages/OpenLink/GameNightPage.razor` · GN | POST `/n/{link}/people` `{ name }` · refusals: link, 409 duplicate name | none: name-only | People · `IAddNameOnlyMember`; Membership handles NameOnlyMemberAdded | Club link version (club) | NameOnlyMemberAdded | Person, Membership, cookie `club_link` | `tests/Unit/People/DisplayNameTests.cs`, `tests/E2E/AttendeeWithoutAccountJourneyTests.cs`, `tests/E2E/ClubLinkJourneyTests.cs` | FR-001, FR-001a, FR-002, FR-006 | Built |
| M03 | Be remembered on this device, or "Forget me on this device" | All | none | L | `/n/{Link}` · `GameNightPage.razor` · GN; `/` · `Home.razor` · WEB | GET `/attend/remember?link=&person=&returnUrl=`, GET `/attend/forget?returnUrl=` (page addresses) | none: name-only | GameKnights.Api · `Auth/AttendeeCookie.cs` | Club link version (club) | none | cookie `club_link` | `tests/E2E/AttendeeWithoutAccountJourneyTests.cs` | FR-001, FR-001c | Built |
| M04 | Sign in, or "Sign in instead" from the club link | All | none | L, M, O | `/sign-in`, `/join/{link}` (page addresses; no component) | GET `/sign-in?returnUrl=`, GET `/join/{link}?signin=1` · refusals redirect to `/notice/{code}`: `invite-invalid`, `suspended`, `sign-in-failed` | none: the MCP server signs people in itself | People · `ISignIn`; Membership · `IJoinTheClub` | Sign-in strategy (deployment) | MemberJoined | Person, Membership | `tests/E2E/JoinAndMergeJourneyTests.cs` | FR-005, FR-006, FR-038b | Built |
| M05 | See who I am signed in as | All | none | M, O | none: the top bar of every page shows the name (`Shared/MainLayout.razor` · WEB) | GET `/me` · mem | `who_am_i` | People · `IPeopleQueries` | none | none | Person | `tests/E2E/McpJourneyTests.cs` | FR-005 | Built |
| M06 | See the upcoming nights | All | none | L, M | `/n/{Link}` · `GameNightPage.razor` · GN | GET `/n/{link}/nights` · link; GET `/me/nights` · mem | `list_upcoming_nights` | GameNights · `IGameNightQueries` | none | none | GameNight, Registration | `tests/E2E/AttendeeWithoutAccountJourneyTests.cs`, `tests/E2E/McpJourneyTests.cs` | FR-001 | Built |
| M07 | Open one night: games offered, who is coming with their picks, the tables once published | All | none | L, M | `/n/{Link}/nights/{NightId:guid}` · `GameNightPage.razor` · GN | GET `/n/{link}/nights/{nightId}` · link; GET `/me/nights/{id}` · mem | `get_night` | GameKnights.Api · `Screens/OpenLinkScreen.cs` (composes GameNights, Selection, Seating, Library) | Max ranks (strategy, night snapshot) | none | GameNight, Nomination, Ballot, SeatingPlan.Published | `tests/E2E/OpenLinkJourneyTests.cs`, `tests/E2E/PrivacyTests.cs` | FR-018, FR-026, FR-032 | Built |
| M08 | See what happened when something can't go ahead | All | none | anyone | `/notice/{Code}` · `Pages/Notice.razor`; `/not-found`, `/{*path:nonfile}` · `Pages/NotFound.razor`; `/error` · `Pages/Error.razor`; "Sign in first" in `Routes.razor` · all WEB | none (page addresses); unknown `/api` paths answer problem details 404 | none: pages that end a journey | GameKnights.Api · `Auth/Notice.cs` | Club name, theme (club) | none | none | to write: `tests/E2E/PublicPagesTests.cs` (T198) | FR-038a | Built, untested |
| M09 | See a feature that needs an account as locked, marked "Login required" | All | none | L | `/n/{Link}` · `GameNightPage.razor` · GN; `/` · `Home.razor` · WEB | carried in GET `/n/{link}/nights/{nightId}` | none: name-only | GameKnights.Api · `Screens/OpenLinkScreen.cs` | none | none | none | `tests/E2E/AttendeeWithoutAccountJourneyTests.cs`; to write: no weekly-cycle action is locked (T150) | FR-001b | Part |
| M10 | Set up an AI assistant | All | none | M, O (L sees it locked) | `/me/ai-assistant` · `Pages/Me/AiAssistant.razor` · WEB | none | none: an assistant needs the steps before it can connect | none | none | none | none | `tests/E2E/McpJourneyTests.cs` | design: MCP setup on the screens | Built |
| M11 | Choose which emails I get | All | none | M, O | `/me/channels` · `Pages/Me/Channels.razor` · NOT | GET · PUT `/me/channels` `{ kind, on }` · mem | `get_my_emails`, `set_my_email` | Notifications · `IChannelPreferences` | Email per message kind (member) | none | ChannelPreference | `tests/Unit/Notifications/MessageRulesTests.cs` | FR-028 | Built |

### 4b. Host call phase (Democracy: Volunteer hosts, Host picks)

Nominating a game is what makes a person a host. There is no "offer to host" step in Democracy.

| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M12 | Find a game on BoardGameGeek | Democracy | 2 Game offering: Host picks · Host call open | L, M | `/host-call` · `Pages/HostCall.razor` · VOL; `/n/{Link}/nights/{NightId:guid}/host` · `Pages/LinkHostCall.razor` · VOL (area `NominateGames.razor` · HP) | GET `/games/search?q=`; GET `/n/{link}/games/search?q=` · link | `search_games` | Library · `IFindAGame` (cache, then BGG through `IGameReference`) | BGG token (club; NM-5) | GameUpdated | Game | `tests/Integration/BggAdapterTests.cs`, `tests/E2E/HostCallJourneyTests.cs` | FR-012, FR-013 | Built |
| M13 | See the host call and my nominations, each with its points and how many likely players need a teach | Democracy | 2 Host picks | H (L, M) | as M12 | GET `/host-call`; GET `/game-nights/{id}/host-call`; GET `/n/{link}/nights/{nightId}/host-call/{personId}` · link | `get_my_nominations` | GameKnights.Api · `Screens/HostCallScreen.cs` (Selection `ISelectionQueries`; Seating points for own games) | Games per host (strategy); points per rank (night) | none | Nomination, Ballot | `tests/E2E/HostCallJourneyTests.cs`; to write: a host sees points for their own games only (T146) | FR-016c, FR-016d | Part |
| M14 | Nominate a game, which makes me a host | Democracy | 1 Host selection: Volunteer; 2 Host picks · Host call open | L, M | as M12 | POST `/game-nights/{id}/nominations` `{ gameId, preferred, minPlayers?, maxPlayers?, tutorialLink?, teaching? }`; POST `/n/{link}/nights/{nightId}/host-call/{personId}/nominations` `{ bggId, preferred, minPlayers?, maxPlayers? }` · refusals: link, acct, closed, 409 over the limit | `nominate_game` | Selection · `INominate` | Games per host, default 3 (strategy) | GamesOffered (actor, channel) | Nomination | `tests/Unit/Selection/NominationTests.cs`, `tests/E2E/HostCallJourneyTests.cs`, `tests/E2E/AttendeeWithoutAccountJourneyTests.cs` | FR-001, FR-012 | Built; wording to fix (T199) |
| M15 | Withdraw a nomination | Democracy | 2 Host picks · until Voting closes | H | as M12 | DELETE `/game-nights/{id}/nominations/{nid}`; DELETE `/n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}` · link, acct, closed | `withdraw_nomination` | Selection · `INominate` | none | NominationWithdrawn | Nomination; votes on it move up | `tests/Unit/Selection/NominationTests.cs` | FR-015 | Built |
| M16 | Mark a nomination preferred | Democracy | 2 Host picks | H | as M12 | POST `…/nominations/{nid}/preferred` (member and club link forms) · link, acct | `mark_preferred_nomination` | Selection · `INominate` | none | GamesOffered | Nomination.Preferred | `tests/Unit/Selection/NominationTests.cs` | FR-012 | Built |
| M17 | Set a nomination's minimum and maximum players | Democracy | 2 Host picks | H | as M12 | PUT `…/nominations/{nid}/players` `{ minPlayers, maxPlayers }` (member and club link forms) | `set_nomination_players` | Selection · `INominate` | none | GamesOffered | Nomination.MinPlayers, MaxPlayers | `tests/Unit/Selection/NominationTests.cs` | FR-037 | Built |
| M18 | Add or remove an expansion | Democracy | 2 Host picks | H | as M12 | POST · DELETE `…/nominations/{nid}/expansions` `{ bggId?, name }`, `?name=` (member and club link forms) | `add_expansion`, `remove_expansion` | Selection · `INominate` | none | GamesOffered | Nomination.Expansions | `tests/Unit/Selection/NominationExpansionTests.cs` | FR-037 | Built |
| M19 | Say how players learn the game (the teaching choice) | Democracy | 2 Host picks | H | as M12 | PUT `/game-nights/{id}/nominations/{nid}/teaching` `{ teaching }`; PUT `/n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/teaching` | `set_nomination_teaching` | Selection · `INominate` | Teaching choice of a new nomination: "Watch a video" (strategy) | GamesOffered | Nomination.Teaching | `tests/Unit/Selection/NominationTeachingTests.cs` | FR-012b | Built |
| M20 | Give the game a tutorial link | Democracy | 2 Host picks | H | as M12 | PUT `/game-nights/{id}/nominations/{nid}/tutorial` `{ tutorialLink }`; the club link form under `/n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/tutorial` | `set_tutorial_link` | Selection · `INominate` | none | GamesOffered | Nomination.TutorialLink | `tests/Unit/Selection/NominationTeachingTests.cs` | FR-012a | Built |
| M21 | Organiser nominates, changes or withdraws for any member (proxy) | Democracy | 2 Host picks · any time | O | `/host-call` · `HostCall.razor` · VOL, acting for a chosen member | POST · PUT · DELETE `/game-nights/{id}/nominations/for/{personId}`; PUT `/game-nights/{id}/nominations/{nid}/teaching/for/{personId}` · org | not named: NM-17 | Selection · `INominate` (proxy) | none | GamesOffered, NominationWithdrawn (channel Proxy) | Nomination.IsProxy | to write: `tests/Unit/Selection/NominationTests.cs` proxy cases; `tests/E2E/HostCallJourneyTests.cs` (T149) | FR-006, FR-012 | Not built |
| M22 | See a gentle hint when a game may not finish before closing | Democracy | 2 Host picks | H | on the game card: `GameCard.razor` · `src/Library/GameKnights.Library.Razor` | carried in M13 | carried in `get_my_nominations` | Library · playing-time fit (pure rule) | Closing time (night); teach allowance (club) | none | Game, Nomination.Teaching | `tests/Unit/Games/PlayingTimeFitTests.cs` | FR-014 | Part (T167) |

### 4c. Voting phase (Democracy: Ranked choice). Signing up is voting

| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M23 | Sign up for a night: add my name and pick my games, in one act | Democracy | 3 Participant choice: Ranked choice · Voting open | L, M | `/n/{Link}/nights/{NightId:guid}/picks/{PersonId:guid}` · `Pages/OpenLink/PicksPage.razor` · GN (area `EditPicks.razor` · RC) | The screen calls, in turn: POST `/n/{link}/nights/{nightId}/registrations` `{ name }` or `{ personId }`, then PUT `/n/{link}/nights/{nightId}/ballots/{personId}`; signed in: PUT `/me/nights/{id}/registration`, then PUT `/me/nights/{id}/ballot` · refusals: link, acct, closed, full, 409 duplicate name | `register_for_night` then `set_my_picks` | GameNights · `IRegister` (who is coming); Selection · `IRankOfferedGames` (the ballot) | Capacity limit (night); max and min ranks (strategy, night snapshot) | RegistrationChanged, VotesChanged | Registration, Ballot | `tests/E2E/OpenLinkJourneyTests.cs` (under 60 s), `tests/Unit/Selection/BallotTests.cs` | FR-001, FR-002, FR-011, FR-016 | Built as two steps; one act on the screen is T200. A sign-up with no picks: NM-7 |
| M24 | See my picks | Democracy | 3 Ranked choice | L, M | `/n/{Link}/nights/{NightId:guid}` · `GameNightPage.razor` · GN | GET `/n/{link}/nights/{nightId}/ballots/{personId}`; GET `/me/nights/{id}/ballot` | `get_my_picks` | Selection · `ISelectionQueries` | none | none | Ballot | `tests/E2E/McpJourneyTests.cs` | FR-016 | Built |
| M25 | Change my picks until voting closes: 1st, 2nd, 3rd by buttons and by drag, OK and Not for me | Democracy | 3 Ranked choice · Voting open | L, M | PicksPage (as M23) | PUT `/n/{link}/nights/{nightId}/ballots/{personId}` `{ ranks, ok, no, teach? }`; PUT `/me/nights/{id}/ballot` · link, acct, closed | `set_my_picks` | Selection · `IRankOfferedGames` | Max ranks 3, min 1; OK and no marks shown, hidden on a night that starts as STV (strategy, night snapshot) | VotesChanged (actor, channel) | Ballot | `tests/Unit/Selection/BallotTests.cs`, `tests/E2E/AttendeeScreensJourneyTests.cs` | FR-016, FR-016b, FR-017, FR-033 | Built; STV-night hiding is T142 |
| M26 | Say "Needs a teach" or "Knows the game" for a game on my picks | Democracy | 3 Ranked choice · Voting open | L, M | PicksPage (area `TeachAnswers.razor` · RC) | `teach` in the ballot PUT of M25 | `set_teach_answers` | Selection · `IRankOfferedGames` | none | VotesChanged (carries no answer) | Ballot.Teach | `tests/Unit/Selection/BallotTeachTests.cs`, `tests/E2E/TeachAnswerJourneyTests.cs` | FR-016d | Built |
| M27 | Withdraw from a night | All | none · until Voting closes in Democracy | L, M | `/n/{Link}/nights/{NightId:guid}` · `GameNightPage.razor` · GN | DELETE `/n/{link}/nights/{nightId}/registrations/{personId}` · link, acct; DELETE `/me/nights/{id}/registration` | `withdraw_from_night` | GameNights · `IRegister` | none | RegistrationChanged | Registration.Withdrawn | `tests/E2E/OpenLinkJourneyTests.cs` | FR-001 | Built |
| M28 | Search, filter (complexity, host, mechanism) and sort the games offered | Democracy | 3 Ranked choice | L, M | `/n/{Link}/nights/{NightId:guid}` · `GameNightPage.razor` · GN (`GameFinder.razor` · `src/Library/GameKnights.Library.Razor`) | carried in M07 | `list_offered_games` | GameKnights.Api.Client · `Screens/OfferedGameFinder.cs` (no rule on the server) | none | none | none | `tests/Unit/Games/OfferedGameFinderTests.cs`, `tests/E2E/AttendeeScreensJourneyTests.cs` | FR-018a | Built (9640338) |
| M29 | Search, filter and sort the games while picking | Democracy | 3 Ranked choice | L, M | PicksPage (as M23) | carried in M07 | `list_offered_games` | as M28 | none | none | none | as M28 | FR-018a | Built (9640338) |
| M30 | Find a person or a game in who is coming, me first, hosts marked | All | none | L, M | `/n/{Link}/nights/{NightId:guid}` · `GameNightPage.razor` · GN | carried in M07 | `get_night` | GameKnights.Api · `Screens/OpenLinkScreen.cs` | none | none | Registration, Ballot | `tests/E2E/AttendeeScreensJourneyTests.cs` | FR-018 | Built (9640338) |
| M31 | See each game's BGG details, with mechanisms and description on hover, focus or tap | All | none | L, M, O | game card: `GameCard.razor` · `src/Library/GameKnights.Library.Razor` | carried in M07 and M13 | `list_offered_games` | Library · `IGameQueries` | none | GameUpdated | Game (mechanisms, description cached) | `tests/Unit/Games/GameDetailsTests.cs`, `tests/Integration/BggGameDetailsTests.cs` | FR-013 | Built (9640338) |
| M32 | A host's picks default to their own nominations, preferred first, until they change them | Democracy | 3 Ranked choice | App, for H | shown as defaults on GameNightPage and PicksPage | carried in the ballot GET of M24 | carried in `get_my_picks` | Selection · `ISelectionQueries` (default ballot) | none | none | Ballot (default), Nomination | `tests/Unit/Selection/HostDefaultPicksTests.cs` | FR-016a | Built (9640338) |
| M33 | See everyone's picks update live | Democracy | 3 Ranked choice | L, M | GameNightPage | SignalR hub `/hubs/votes`: `RankedCounts(gameNightId, [{ gameId, count }])`, then the page reloads M07 | none: live updates are a screen behaviour | Selection · `Application/LiveVotes.cs` through the SharedKernel live-updates port | none | handles VotesChanged | none | `tests/Unit/Selection/PublishRankedCountsTests.cs` | FR-018 | Built |
| M34 | Organiser signs a member up, or sets their picks, for them (proxy), at any time | All | none · 3 Ranked choice | O | not on any page today: T201 puts it on `/organiser/build-tables` (the "Not seated yet" list and Voters by game) | PUT `/game-nights/{id}/registrations/{personId}`, PUT `/game-nights/{id}/ballots/{personId}` · org | not named: NM-17 | GameKnights.Api · `Screens/OrganiserOverrides.cs` over `IRegister`, `IRankOfferedGames` | none | RegistrationChanged, VotesChanged (channel Proxy) | Registration, Ballot (IsProxy) | `tests/E2E/AuditTrailCoverageTests.cs` | FR-006, FR-027 | Part: operations built; no page, no tool, not in the journey list |

### 4d. Nights, series and phases (organiser; the phases are the mode's)

`{kind}` is `HostCall` or `Voting` on a Democracy night. `Registration` as a kind, the
`/registration/close|reopen|extend` routes and the Registration row of the phase schedule are as
built and are removed (T197): there is no registration phase.

| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M35 | The night at a glance, and the WhatsApp reminder to copy | All | none | O | `/organiser` · `Pages/Organiser/Dashboard.razor` · WEB | GET `/dashboard`; GET `/game-nights/{id}/reminder/whatsapp` · org | `get_organiser_dashboard` | GameKnights.Api · `Screens/DashboardScreen.cs` | Club link (club); how the open phase closes (mode, night snapshot) | none | GameNight, Phase, Registration, Nomination | `tests/E2E/SchedulingJourneyTests.cs` | FR-029 | Built |
| M36 | See the series | All | none | O | `/organiser/series` · `Pages/Organiser/Series.razor` · GN | GET `/series` · org | `list_series` | GameNights · `IScheduleNights` | none | none | GameNightSeries | `tests/E2E/SchedulingJourneyTests.cs` | FR-008 | Built |
| M37 | Create or edit a series | All | none | O | `/organiser/series` · `Series.razor` · GN | POST `/series`, PUT `/series/{id}` `{ name, weekday, everyWeeks, startTime, closingTime, venue?, capacity?, firstNight, lastNight?, phaseSchedule? }` · org, 400 `series-invalid`, 404 `series-not-found` | `create_series`, `edit_series` | GameNights · `IScheduleNights` | Club defaults (club) | GameNightOpened (its next night) | GameNightSeries | `tests/Unit/GameNights/WeeklyCycleTests.cs`, `tests/E2E/SchedulingJourneyTests.cs` | FR-008 | Part: no table limit or selection mode on a series (T070, T100, T145) |
| M38 | End a series | All | none | O | `/organiser/series` · `Series.razor` · GN | POST `/series/{id}/end` · org | `end_series` (confirm) | GameNights · `IScheduleNights` | none | audited | GameNightSeries | `tests/Unit/GameNights/WeeklyCycleTests.cs` | FR-008 | Built |
| M39 | Skip a series date, or put it back | All | none | O | `/organiser/series` · `Series.razor` · GN | POST `/series/{id}/skipped` `{ date }`, DELETE `/series/{id}/skipped/{date}` · org, 400 `not-a-series-date` | `skip_date`, `unskip_date` | GameNights · `IScheduleNights` | none | GameNightCancelled, GameNightOpened | GameNightSeries, GameNight | `tests/Unit/GameNights/WeeklyCycleTests.cs` | FR-010 | Built |
| M40 | Create a one-off night | All | none | O | `/organiser/nights/new` · `Pages/Organiser/OneOffNight.razor` · GN | POST `/game-nights` `{ date, startTime?, closingTime?, name?, venue?, capacity?, fitPhases? }` · org, 400 `date-in-past` | `create_one_off_night` | GameNights · `IScheduleNights` | Club defaults (club) | GameNightOpened | GameNight | `tests/E2E/SchedulingJourneyTests.cs` | FR-008 | Part: no selection mode or table limit on the night (T100, T145) |
| M41 | See each phase of a night: pending, open or closed, when, and its counts | Democracy (the phases shown are the mode's) | Phases: Host call, Voting | O | `/organiser/nights` · `Pages/Organiser/Nights.razor` · GN | GET `/night-control?night={id}` · 403 `organisers-only` | `get_night_control` | GameKnights.Api · `Screens/NightControlScreen.cs` (Selection `ISelectionQueries`, GameNights) | How each phase closes (mode, night snapshot) | none | Phase, GameNight | `tests/E2E/SchedulingJourneyTests.cs` | FR-009, FR-010 | Built; shows a Registration phase to remove (T197) |
| M42 | Close a phase now (the default way a phase ends); the next phase opens | Democracy | Phases | O | `/organiser/nights` · `Nights.razor` · GN | POST `/game-nights/{id}/phases/{kind}/close` · org, 409 `phase-closed`, 409 `tables-published`, 404 `phase-not-found` | `close_phase` | Selection · `IControlPhases` | none | PhaseClosed, PhaseOpened (actor) | Phase | `tests/Unit/Selection/PhaseTests.cs`, `tests/E2E/SchedulingJourneyTests.cs` | FR-009, FR-010 | Built |
| M43 | Open a phase that hasn't opened yet, now | Democracy | Phases | O | `/organiser/nights` · `Nights.razor` · GN | POST `…/phases/{kind}/open` · org, 409 `phase-not-pending` | `open_phase` | Selection · `IControlPhases` | none | PhaseOpened | Phase | `tests/Unit/Selection/PhaseTests.cs` | FR-010 | Built |
| M44 | Reopen a closed phase, until a time or until closed by hand; not after tables are published | Democracy | Phases | O | `/organiser/nights` · `Nights.razor` · GN | POST `…/phases/{kind}/reopen` `{ until? }` · org, 400 `reopen-in-past`, 409 `tables-published` | `reopen_phase` | Selection · `IControlPhases` | none | PhaseOpened | Phase | `tests/E2E/SchedulingJourneyTests.cs` | FR-010 | Built |
| M45 | Extend an open phase | Democracy | Phases | O | `/organiser/nights` · `Nights.razor` · GN | POST `…/phases/{kind}/extend` `{ until? }` · org, 400 `close-before-open` | `extend_phase` | Selection · `IControlPhases` | none | PhaseExtended | Phase | `tests/E2E/SchedulingJourneyTests.cs` | FR-010 | Built |
| M46 | Move a night to another date; the people signed up are told | All | none | O | `/organiser/nights` · `Nights.razor` · GN | POST `/game-nights/{id}/move` `{ date }` · org, 400 `date-in-past`, 409 `night-not-open` | `move_night` | GameNights · `IScheduleNights` | none | GameNightMoved | GameNight | `tests/Unit/GameNights/WeeklyCycleTests.cs`, `tests/Unit/Notifications/NightChangeNoticeTests.cs` | FR-010 | Built (d33bff2) |
| M47 | Cancel a night; the people signed up are told | All | none | O | `/organiser/nights` · `Nights.razor` · GN | POST `/game-nights/{id}/cancel` · org, 409 `night-not-open` | `cancel_night` (confirm) | GameNights · `IScheduleNights` | none | GameNightCancelled | GameNight.Status | as M46 | FR-010 | Built (d33bff2) |
| M48 | See and change the club's defaults | All | none | O | `/organiser/club` · `Pages/Organiser/ClubSettings.razor` · WEB | GET · PUT `/club/defaults` `{ clubName, venue, meetingDay, startTime, closingTime, tables, capacity?, phaseSchedule }` · org | `get_club_defaults`, `set_club_defaults` | Membership · `IChangeClubSettings` | every Club row of section 6 | ClubSettingsChanged | ClubSettings | `tests/E2E/SchedulingJourneyTests.cs` | FR-008, FR-036 | Part: `phaseSchedule` moves under Democracy (T102, T136); table limit default is 12, must be none (T202) |
| M49 | Choose the selection mode and its settings: the club's default, a series', a night's (until it opens) | All | Selection.Modes | O | sections of `/organiser/club` · `ClubSettings.razor` · WEB, `/organiser/series` · `Series.razor` · GN and `/organiser/nights/new` · `OneOffNight.razor` · GN; the Democracy section holds its phases, games per host, maximum ranks and the table building strategies offered with their default | GET `/selection/strategies` (every stage strategy by name, its settings and whether it is built); the mode travels in the club defaults, series and night bodies (fields in `contracts/http-api.md`, Selection mode) · org, 409 when the combination is not compatible | carried by `set_club_defaults`, `create_series`, `edit_series`, `create_one_off_night`; reading the strategies: not named, NM-17 | Selection · Choose a selection mode (`ISelectionMode` registry; compatibility check) | Default selection mode (club → series → night) | SelectionModeChanged | SelectionMode | to write: `tests/Unit/Selection/SelectionModeTests.cs` (T100) | FR-039, FR-040 | Not built (T100) |
| M50 | Change an open night's venue, closing time, capacity limit or table limit | All | none | O | `/organiser/nights` · `Nights.razor` · GN | PUT `/game-nights/{id}/settings` · org | not named: NM-17 | GameNights · Edit a game night | none | GameNightEdited | GameNight | to write: `tests/Unit/GameNights/WeeklyCycleTests.cs` (T144) | FR-008, FR-011 | Not built (T144) |
| M51 | Each series' next night opens by itself when it has no open night | All | none | App (minute worker) | none | none | none | GameNights · `IOpenNextNights`; `src/Hosts/GameKnights.Workers/MinuteWorker.cs` | Series recurrence, skipped dates (series) | GameNightOpened | GameNight | `tests/Unit/GameNights/WeeklyCycleTests.cs`, `tests/E2E/WorkersOnSqliteTests.cs` | FR-009 | Built |
| M52 | Each module snapshots the night's mode and settings when the night opens | All | all | App (handlers of GameNightOpened) | none | none | none | Selection (mode, stage settings, phases from its strategies); Seating (strategies offered, default, points, placement rule list) | every mode, strategy and night row of section 6 | handles GameNightOpened | settings snapshots | to write: `tests/Unit/GameNights/WeeklyCycleTests.cs` snapshot case (T069, T101) | FR-039, FR-040 | Not built (T101, T102) |
| M53 | A phase with a scheduled close closes within a minute; a phase closed by hand never closes by itself | Democracy | Phases | App (minute worker) | none | none | none | Selection · `IAdvanceDuePhases` | How each phase closes; "closes soon" lead time (mode; NM-13) | PhaseOpened, PhaseClosed, PhaseClosingSoon | Phase | `tests/Unit/Selection/PhaseTests.cs` | FR-009 | Built; lead time fixed at 3 hours in code (T148) |

### 4e. Table building and publishing (stage 4; not a phase)

| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M54 | See each offered game's points and its voters (Voters by game), under every strategy and before any is run | Democracy (needs ranked ballots; By hand shows the games with no points on other nights) | 4 Table building | O | `/organiser/build-tables` · `Pages/Organiser/BuildTables.razor` · SEAT | GET `/seating/current`; GET `/game-nights/{id}/seating/voters` · org | `get_build_tables` | Seating · `ISeatingQueries` (GamePoints view; ballots read from Selection by query) | Points per rank and for OK (club default, night) | none | Ballot (read), SeatingPlan | `tests/Unit/Seating/BuildTablesUseCaseTests.cs`, `tests/E2E/SeatingJourneyTests.cs` | FR-022, SC-005 | Built |
| M55 | Run a table building strategy (By hand, Borda or STV) and take its draft | Democracy offers all three, By hand the default | 4 Table building | O | BuildTables | POST `/game-nights/{id}/seating/build` `{ strategy, gamesToRun? }` · org; warnings returned (STV with 3 ranks or fewer; draws) | `choose_table_building_strategy` | Seating · `IArrangeSeating` (Build tables) through `ITableBuildingStrategy` | Strategies offered and default (mode, night snapshot); number of games (night); table limit (night); placement rule list (night) | TablesBuilt (strategy, rules applied, seed, actor) | SeatingPlan.Draft | `tests/Unit/Seating/TableBuildingTests.cs`, `tests/Unit/Seating/StvTableBuildingTests.cs`, `tests/Property/ScoringProperties.cs` | FR-019, FR-019a, FR-019b, FR-020, FR-021 | Built; offers every built strategy, not the night's (T108) |
| M56 | Choose the games that run by ticking them (By hand) | All | 4 Table building: By hand | O | BuildTables | PUT `/game-nights/{id}/seating/games-that-run` `{ offerIds }` · org, 409 `one-game-per-host`, 409 `table-limit` | `set_games_that_run` | Seating · `IArrangeSeating` | Table limit (night) | GamesThatRunSet (audited) | SeatingPlan.Draft | `tests/Unit/Seating/BuildTablesUseCaseTests.cs`, `tests/E2E/SeatingJourneyTests.cs` | FR-021 | Built |
| M57 | Keep a strategy's draft as a proposal, to compare with others | Democracy | 4 Table building | O | BuildTables | POST `/game-nights/{id}/seating/proposals` `{ strategy, gamesToRun? }` · org | `propose_tables` | Seating · `IArrangeSeating` | as M55 | TablesBuilt | Proposal | `tests/Unit/Seating/BuildTablesUseCaseTests.cs` | FR-019a, FR-041 | Built (1220743); analyses to compare with are T109 |
| M58 | Adopt a kept proposal as the draft | Democracy | 4 Table building | O | BuildTables | POST `/game-nights/{id}/seating/proposals/{pid}/adopt` · org | `adopt_tables_proposal` | Seating · `IArrangeSeating` (Adopt a draft) | none | audited | SeatingPlan.Draft | `tests/Unit/Seating/BuildTablesUseCaseTests.cs` | FR-041 | Built (1220743) |
| M59 | Set or change how many games run | All | 4 Table building | O | BuildTables | PUT `/game-nights/{id}/seating/games-to-run` `{ count }` · org; cleared, the strategy proposes participants ÷ average table size, rounded up | `set_games_to_run` | Seating · `IArrangeSeating` | Average table size (club); table limit (night) | audited | SeatingPlan.GamesToRun | `tests/Unit/Seating/BuildTablesUseCaseTests.cs` | FR-021, FR-022 | Built (1220743) |
| M60 | Customise the points per rank for this night | Democracy | 4 Table building | O | BuildTables | PUT `/game-nights/{id}/seating/points` `{ perRank: [3, 2, 1], ok: 0.5 }` · org | `set_night_points` | Seating · `IArrangeSeating` | Points per rank (club default) | audited | TableBuildingSettings (night) | `tests/Unit/Seating/BuildTablesUseCaseTests.cs` | FR-021a | Built (1220743) |
| M61 | Add a table for an offered game and its host, drop a table, or change a table's game | All | 4 Table building: By hand | O | BuildTables | POST `/game-nights/{id}/seating/tables`, DELETE `…/seating/tables/{tableNo}`, PUT `…/seating/tables/{tableNo}/game` · org, 409 `one-game-per-host`, 409 `table-limit` | `add_table`, `remove_table`, `swap_table_game` | Seating · `IArrangeSeating` | Table limit (night) | audited | SeatingPlan.Draft | `tests/Unit/Seating/SeatingPlanTests.cs` | FR-021, FR-023 | Built (1220743) |
| M62 | Seat, move or unseat a person, by drag and by buttons, seeing each placement rule's warning or hint; an organiser may override any rule | All | 4 Table building; placement rules | O | BuildTables (`MoveTo.razor` · SEAT) | PUT `/game-nights/{id}/seating/draft`, PUT `…/seating/draft/tables/{tableNo}` · org; never refused because of a rule; each seat comes back with its rule results | `seat_person` | Seating · `IArrangeSeating` (Override a seat); `IPlacementRules` | Placement rule list (night); each rule's settings | SeatChanged (naming any hard rule overridden) | SeatingPlan.Draft, Seat.OverriddenRules | `tests/Unit/Seating/SeatingPlanTests.cs`, `tests/Unit/Seating/PlacementOverrideTests.cs`, `tests/E2E/AuditTrailCoverageTests.cs` | FR-023, FR-027, FR-045, FR-045a | Built (21c2ecc) |
| M63 | Confirm the draft is saved | All | 4 Table building | O | BuildTables | GET `/seating/current` (every change is saved as made) | `save_tables_draft` | Seating · `ISeatingQueries` | none | none | SeatingPlan.Draft | `tests/E2E/SeatingJourneyTests.cs` | FR-024 | Built |
| M64 | Preview, then publish the tables; a later publish tells only the people whose seat changed | All | 4 Table building | O | BuildTables | POST `/game-nights/{id}/seating/publish` · org; warnings returned, never blocking: people not seated, tables below minimum, seats that break a hard rule | `publish_tables` | Seating · `IArrangeSeating` (Publish tables) | none | TablesPublished (changed personIds) | SeatingPlan.Published | `tests/Unit/Seating/SeatingPlanTests.cs`, `tests/E2E/SeatingJourneyTests.cs` | FR-024, FR-025 | Built |
| M65 | See where I am sitting, once published, first names only | All | 4 Table building | L, M | `/n/{Link}/nights/{NightId:guid}` · `GameNightPage.razor` · GN (`PublicTables.razor` · SEAT) | carried in M07; GET `/me/nights/{id}/table` · mem | `where_am_i_sitting` | Seating · `ISeatingQueries` | none | none | SeatingPlan.Published | `tests/E2E/SeatingJourneyTests.cs`, `tests/E2E/PrivacyTests.cs` | FR-026 | Built |
| M66 | Turn placement rules on or off and order them (the organiser's standing list) | All | Placement rules | O | `/organiser/placement-rules` · `Pages/Organiser/PlacementRules.razor` · SEAT | GET · PUT `/seating/placement-rules` `{ rules: [{ name, on }] }` · org | `get_placement_rules`, `set_placement_rules` | Seating · `IManagePlacementRules` | Placement rule list (organiser's standing list) | PlacementRulesChanged | PlacementRuleList | `tests/Unit/Seating/PlacementRuleTests.cs` | FR-043, FR-044 | Built (21c2ecc); one page for all rules, FR-044 asks one per rule: NM-16 |
| M67 | Change a placement rule's settings (Newcomers off heavy games: the weight limit) | All | Placement rules | O | PlacementRules | PUT `/seating/placement-rules/{name}/settings` `{ weightLimit }` · org | `set_placement_rule_settings` | Seating · `IManagePlacementRules` | Weight limit 3.0 (rule) | PlacementRulesChanged | rule settings | `tests/Unit/Seating/PlacementRuleTests.cs` | FR-044, FR-046 | Built (21c2ecc) |
| M68 | Keep two people apart: add or remove a pair; only organisers ever see the pairs | All | Placement rules: Keep-apart pairs | O | PlacementRules | GET · POST `/seating/placement-rules/KeepApart/pairs` `{ personA, personB }`, DELETE `…/pairs/{pairId}` · org, 409 when it exists or names one person twice | `add_keep_apart_pair`, `remove_keep_apart_pair` | Seating · `IManagePlacementRules` | none | PlacementRulesChanged | KeepApartPair | `tests/Unit/Seating/PlacementRuleTests.cs`; to write: a privacy case that no one else reads a pair (T077) | FR-046 | Built (21c2ecc) |
| M69 | Mark or unmark a member as new, over the automatic flag | All | none (Membership's newcomer mark) | O | PlacementRules | PUT `/members/{personId}/new` `{ isNew }` (`null` returns to automatic) · org | `mark_newcomer` | Membership owns the mark (decided); as built it is set through Seating's `PlacementRulesApplication.cs`: moves in T152 | Newcomer nights (club) | NewcomerMarkChanged | Membership.NewcomerOverride | `tests/Unit/Seating/PlacementRuleTests.cs` | FR-022b | Part (T152) |
| M70 | Change one night's placement rules, or return the night to the standing list | All | Placement rules | O | PlacementRules (night chosen on the page) | GET · PUT · DELETE `/game-nights/{id}/seating/placement-rules` · org | `set_placement_rules`, `clear_night_placement_rules` | Seating · `IManagePlacementRules` | Placement rule list (night) | PlacementRulesChanged | NightPlacementRules | `tests/Unit/Seating/PlacementRuleTests.cs` | FR-043 | Built (21c2ecc) |
| M71 | A person counts as new for their first N game nights | All | none | App | flagged on BuildTables: the Not seated yet list, Voters by game and tables | carried in M54 | carried in `get_build_tables` | Membership · newcomer marks query | Newcomer nights, default 3 (club) | none | Membership.IsNew; counted from the nights signed up for until check-in exists | to write: `tests/Unit/Membership/NewcomerMarkTests.cs` (T152) | FR-022b | Part: organisers are left out as built (NM-18) |
| M72 | Export a night's registrations with picks as CSV | All | none | O | `/organiser/nights` · `Nights.razor` · GN (link "On paper") | GET `/game-nights/{id}/exports/registrations.csv` · 403 `organisers-only`, 404 `night-not-found` | `export_registrations_csv` | GameKnights.Api · `Screens/ExportsScreen.cs` | none | none | Registration, Ballot | `tests/Unit/Exports/CsvExportTests.cs`, `tests/E2E/ExportJourneyTests.cs` | FR-030 | Built |
| M73 | Export a night's published tables as CSV | All | none | O | BuildTables (link "On paper") | GET `/game-nights/{id}/exports/tables.csv` | `export_tables_csv` | GameKnights.Api · `Screens/ExportsScreen.cs` | none | none | SeatingPlan.Published | as M72 | FR-030 | Built |
| M74 | Print the night: tables and everyone signed up with their picks | All | none | O | `/organiser/nights/{NightId:guid}/print` · `Pages/Organiser/PrintNight.razor` · SEAT | GET `/game-nights/{id}/exports` | none: a print stylesheet is web-only; an assistant gets the same lists as CSV | GameKnights.Api · `Screens/ExportsScreen.cs` | none | none | as M72, M73 | `tests/E2E/ExportJourneyTests.cs` | FR-030 | Built |

### 4f. Members and the club (organiser)

| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M75 | See and copy the club link | All | none | O | `/organiser/members` · `Pages/Organiser/Members.razor` · MEM | GET `/club-link` · org | `get_club_link` | Membership · `IClubLink` | Club link version (club) | none | ClubSettings.ClubLinkVersion | `tests/Unit/Membership/ClubLinkTests.cs`, `tests/E2E/ClubLinkJourneyTests.cs` | FR-004 | Built |
| M76 | Reset the club link, after confirming; the old link and its cookies stop at once | All | none | O | Members | POST `/club-link/reset` · org | `reset_club_link` (confirm) | Membership · `IClubLink` | none | ClubLinkReset | ClubSettings.ClubLinkVersion | as M75 | FR-004 | Built |
| M77 | See the members and name-only members | All | none | O | Members | GET `/members` · org | `list_members` | GameKnights.Api · `Screens/MembersScreen.cs` | none | none | Person, Membership | `tests/E2E/JoinAndMergeJourneyTests.cs` | FR-006 | Built |
| M78 | Add a name-only member | All | none | O | Members | POST `/people/name-only` `{ name }` · org, 409 duplicate name | `add_name_only_member` | People · `IAddNameOnlyMember` | none | NameOnlyMemberAdded | Person | `tests/Unit/People/DisplayNameTests.cs` | FR-006 | Built |
| M79 | Merge a name-only member into an account | All | none | O | Members | POST `/people/{id}/merge` · org | `merge_name_only_member` (confirm) | People · `IMergePeople` | none | PeopleMerged | every module's person ids | `tests/Unit/People/MergeTests.cs`, `tests/E2E/JoinAndMergeJourneyTests.cs` | FR-006 | Built |
| M80 | Make a member with an account an organiser; they are emailed | All | none | O | Members | POST `/members/{personId}/make-organiser` · org, `organiser-needs-account` | `make_organiser` (confirm) | Membership · `IChangeRole` | none | RoleChanged | Membership.Role | `tests/Unit/Membership/RoleChangeTests.cs`, `tests/E2E/OrganiserRoleJourneyTests.cs`, `tests/Unit/Notifications/RoleChangeMessageTests.cs` | FR-042 | Built |
| M81 | Step an organiser down, oneself included; the club keeps at least two | All | none | O | Members | POST `/members/{personId}/step-down` · org, `organisers-last`, 409 `organisers-minimum` | `step_down_organiser` (confirm) | Membership · `IChangeRole` | none | RoleChanged | Membership.Role | as M80 | FR-042 | Built |
| M82 | See a member's settings | All | none | O | `/organiser/members/{PersonId:guid}/settings` · `Pages/Organiser/MemberSettings.razor` · MEM | GET `/members/{id}/settings` · org, 404 `person-not-found` | `get_member_settings` | GameKnights.Api · `Screens/MemberSettingsScreen.cs` | Display name, emails (member) | none | Person, ChannelPreference | `tests/Unit/People/MemberSettingsTests.cs` | FR-027a | Built |
| M83 | Change a member's display name for them | All | none | O | MemberSettings | PUT `/members/{id}/name` `{ name }` · org, 409 `name-taken` | `rename_member` (confirm) | People · `IRenameMember` | none | MemberSettingsChanged (channel Proxy) | Person.DisplayName | `tests/Unit/People/MemberSettingsTests.cs` | FR-027a | Built |
| M84 | Change which emails a member gets, for them | All | none | O | MemberSettings | PUT `/members/{id}/emails` `{ kind, on }` · org, 400 `needs-account` | `set_member_email` (confirm) | Notifications · `ISetMemberEmails` | none | MemberSettingsChanged | ChannelPreference | `tests/Unit/People/MemberSettingsTests.cs` | FR-027a | Built |
| M85 | Read the audit trail, filtered by night, person, kind and dates | All | none | O | `/organiser/audit` · `Pages/Organiser/Audit.razor` · MEM | GET `/audit?night=&person=&kind=&from=&to=&page=&pageSize=` · 403 `organisers-only`, 400 `dates-invalid` | `get_audit_log` | Membership · audit trail query | none | handles every auditable event | AuditEntry | `tests/E2E/AuditJourneyTests.cs`, `tests/E2E/AuditTrailCoverageTests.cs` | FR-031, SC-006 | Built |
| M86 | Open the one-time setup link, become the first organiser and enter the club's details | All | none | first organiser | `/setup/{token}` (page address); the first-run page `Pages/Setup/FirstRun.razor` · WEB is not built | GET `/setup/{token}` · refusals redirect to `/notice/already-set-up`, `/notice/club-name-required` | none: there is no account yet | Membership · `ISetUpTheClub` | Club name (club; from configuration as built) | RoleChanged, ClubSettingsChanged | Membership, ClubSettings | `tests/E2E/FirstRunTests.cs` | FR-035, FR-036 | Part: no club details in the flow (T086) |

### 4g. System admin area

Decided: the area is separate from the organiser screens and holds Theme, Email setup, Import,
Export and Backup; Theme and Email setup move into it. Not decided: who may use it (NM-1), which
slice builds Import, Export and Backup (NM-2), its addresses and the names of its new operations and
tools (NM-3). The built operations and tools keep their paths and names.

| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M87 | Choose the club's theme | All | none | S | as built `/organiser/theme` · `Pages/Organiser/Theme.razor` · WEB; moves into the area, address NM-3 | GET `/club/themes`, PUT `/club/theme` `{ theme }` (`neutral` or `ssbg`) · org as built | `get_club_themes`, `set_club_theme` | Membership · `IChangeClubSettings` | Theme (club) | ClubSettingsChanged | ClubSettings.Theme | `tests/E2E/ThemeJourneyTests.cs`, `tests/Unit/Membership/ClubThemeContrastTests.cs` | FR-038, FR-051 | Built; the move is T192; the contrast check shown to organisers is NM-6 |
| M88 | See the club's email setup | All | none | S | as built `/organiser/email` · `Pages/Organiser/EmailSetup.razor` · NOT; moves, address NM-3 | GET `/club/email` · org as built | `get_email_setup` | Notifications · `IEmailSetup` | Email setup (club) | none | EmailSetup | `tests/Unit/Notifications/EmailSetupTests.cs` | FR-051a | Built; the move is T192 |
| M89 | Set the club's mail account and switch email on or off | All | none | S | as M88 | PUT `/club/email` `{ on, host, port, from, userName?, password?, useSsl }` · 400 `email-port`, `email-from`, `email-incomplete`, `email-host` | `set_email_setup` (confirm; never takes the password) | Notifications · `IEmailSetup` | none | EmailSetupChanged (never with the password) | EmailSetup (password encrypted) | `tests/Unit/Notifications/EmailSetupTests.cs` | FR-051a | Built |
| M90 | Send a test email to myself | All | none | S | as M88 | POST `/club/email/test` · 400 `email-off`, `no-email` | `send_test_email` | Notifications · `IEmailSetup` | none | none | none | `tests/Unit/Notifications/EmailSetupTests.cs` | FR-051a | Built |
| M91 | Import the club's history from the club import file | All | none | S | not built; address NM-3 | not named: NM-3 | not named: NM-3 | one "Import club history" use case, the same one `Build.ps1` and the seed use; composed over People, GameNights and Seating | none | the events of the use cases it calls; no email is sent for an imported night | Person, GameNight, SeatingPlan.Published | to write with T193 | FR-052 | Not built; slice NM-2 |
| M92 | Export the whole club's data | All | none | S | not built; address NM-3 | not named: NM-3 | not named: NM-3 | not designed: format NM-4 | none | audited | every module's data | to write with T194 | FR-053 | Not built; slice NM-2 |
| M93 | See the backups, take one now, restore one | All | none | S | not built; address NM-3 | not named: NM-3 | not named: NM-3 | not designed: a safe restore is NM-4 | none | audited | the `backups` storage container | to write with T195 | FR-054 | Not built; slice NM-2 |
| M94 | Enter the club's BGG token in the app, stored encrypted | All | none | O or S: NM-5 | not built; page NM-5 | not named: NM-5 | not named: NM-5 | Library · game reference settings | BGG token (club) | ClubSettingsChanged | the token, encrypted with Data Protection | to write with T087 | FR-036 | Not built: the token is in Key Vault (`Bgg--Token`) |

### 4h. Messages (the app; account holders only)

| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M95 | Email at each phase: "nominations open", "voting open", "voting closes soon" (scheduled close only) | Democracy | Phases | App → M | the email links to the club link opened on the night (M07) | none | none | Notifications · handlers in `Application/NotificationsApplication.cs` | Email on (club); email per kind (member) | handles PhaseOpened, PhaseClosingSoon | Message | `tests/Unit/Notifications/MessageRulesTests.cs` | FR-028 | Built; the three kinds are fixed in Notifications, not declared by Democracy's strategies (T124) |
| M96 | Email for every mode: "tables published", "your seat changed", "night cancelled", "night moved", "role changed" | All | none | App → M | the email links to the night (M07) | none | none | Notifications · as M95, `Application/RoleChangeMessages.cs` | as M95 | handles TablesPublished, SeatChanged, GameNightCancelled, GameNightMoved, RoleChanged | Message | `tests/Unit/Notifications/MessageRulesTests.cs`, `tests/Unit/Notifications/NightChangeNoticeTests.cs`, `tests/Unit/Notifications/RoleChangeMessageTests.cs` | FR-028, FR-042 | Built |

**Counts**: 96 moments: 11 getting in, 11 host call, 12 voting, 19 nights and phases, 21 table
building, 12 members and the club, 8 system admin, 2 messages. 84 are for every mode and 12 are
Democracy's only in the sense that another mode's night shows none of them (M12 to M22 and M23 to
M26, M28, M29, M32, M33 come from Democracy's strategies; the phase rows M41 to M45 and M53 show
whatever phases the night's mode has).

## 5. Pages

Every page uses the shared layout (`src/Hosts/GameKnights.Web/Shared/MainLayout.razor`) and the
theme roles in `src/Hosts/GameKnights.Web/wwwroot/app.css`, follows the design canvas, and carries a
plain-language help block (`tests/Architecture/HelpTests.cs` fails when one is missing).

**The menu as built** (`MainLayout.razor`): the club's name and mark link to `/`. An organiser gets
a row of links: Dashboard, Nights, Build tables, Members, Audit trail, Club settings, Email. A
signed-in member who is not an organiser gets one link, "Dashboard" (to `/organiser`, which they
cannot open: a defect, T203). Everyone signed in gets their name and "Sign out"; everyone else gets
"Sign in". **Decided changes**: Email leaves the organiser menu for the System admin area (T192);
"Use with your AI assistant" is in every member's menu (decided 2026-12-09; as built it is a tile
on the home page). **Not decided**: the organiser menu's entries and order (the design canvas shows
Dashboard, Seating, Members, Nominate games), whether there is a member menu, and where the System
admin area is linked from: NM-10, NM-11.

**On a phone** (as built, `app.css`): one breakpoint at `max-width: 40rem`; below it the content is
one column and the tables of people and games stack. Attendee pages are designed phone-first (the
participant's and host's main device is the phone); Build tables is designed for a laptop and
stays usable on a phone because every drag has a button ("Move to table…"). Game details that show
on hover on a laptop show on focus and from a tap on a phone (FR-013). A print stylesheet leaves
out the top bar and buttons.

| # | Route | Component · project | Who may open it | In the menu | Not in the menu: reached from | On a phone | Moments |
|---|---|---|---|---|---|---|---|
| P01 | `/` | `Pages/Home.razor` · WEB | anyone; shows the public welcome, or "Your pages" tiles when signed in or remembered | the club's name in the top bar | | one column of tiles | M01, M03, M09 |
| P02 | `/n/{Link}` | `Pages/OpenLink/GameNightPage.razor` · GN | anyone with the club link | no | the link shared in WhatsApp; the cookie from `/` | phone-first; nights as a list | M02, M03, M06 |
| P03 | `/n/{Link}/nights/{NightId:guid}` (also `/n/{Link}?night=`) | `GameNightPage.razor` · GN | anyone with the club link | no | P02; links in emails and the WhatsApp reminder | phone-first; games as cards, people table stacks; details from a tap | M07, M24, M27, M28, M30, M65 |
| P04 | `/n/{Link}/nights/{NightId:guid}/picks/{PersonId:guid}` | `Pages/OpenLink/PicksPage.razor` · GN, with `EditPicks.razor` and `TeachAnswers.razor` · RC | anyone with the club link, for a name-only person; the member themself when signed in | no | P03 "Pick your games" | phone-first; 1st, 2nd, 3rd, OK and Not for me are buttons; reorder by buttons | M23, M25, M26, M29 |
| P05 | `/n/{Link}/nights/{NightId:guid}/host` | `Pages/LinkHostCall.razor` · VOL, with `NominateGames.razor` · HP | anyone with the club link, for a name-only person | no | P02 and P03 "Nominate games" | phone-first | M12 to M20 |
| P06 | `/host-call` | `Pages/HostCall.razor` · VOL, with `NominateGames.razor` · HP | member | no | home tile "Nominate games" | phone-first | M12 to M21 |
| P07 | `/me/channels` | `Pages/Me/Channels.razor` · NOT | member | no | home tile "Your emails" | one column of switches | M11 |
| P08 | `/me/ai-assistant` | `Pages/Me/AiAssistant.razor` · WEB | member; shown locked with "Login required" to others | no (decided: in every member's menu; NM-11) | home tile "Use with your AI assistant" | one column | M10 |
| P09 | `/organiser` | `Pages/Organiser/Dashboard.razor` · WEB | organiser | Dashboard | | one column; the reminder has a Copy button | M35 |
| P10 | `/organiser/nights` | `Pages/Organiser/Nights.razor` · GN | organiser | Nights | | phase rows stack; every action is a button | M41 to M47, M50, M72 |
| P11 | `/organiser/nights/new` | `Pages/Organiser/OneOffNight.razor` · GN | organiser | no | P10 "Add a one-off night" | form in one column | M40, M49 |
| P12 | `/organiser/series` | `Pages/Organiser/Series.razor` · GN, with `PhaseScheduleEditor.razor` | organiser | no | P10 and P15 | form in one column | M36 to M39, M49 |
| P13 | `/organiser/build-tables` | `Pages/Organiser/BuildTables.razor` · SEAT, with `MoveTo.razor` | organiser | Build tables | | built for a laptop; usable by buttons | M34, M54 to M64, M73 |
| P14 | `/organiser/placement-rules` | `Pages/Organiser/PlacementRules.razor` · SEAT | organiser | no | P13 and P15 | list; reorder by buttons | M66 to M70 |
| P15 | `/organiser/club` | `Pages/Organiser/ClubSettings.razor` · WEB | organiser | Club settings | | form in one column | M48, M49 |
| P16 | `/organiser/members` | `Pages/Organiser/Members.razor` · MEM | organiser | Members | | list stacks | M75 to M81 |
| P17 | `/organiser/members/{PersonId:guid}/settings` | `Pages/Organiser/MemberSettings.razor` · MEM | organiser | no | P16, beside a member | form in one column | M82 to M84 |
| P18 | `/organiser/audit` | `Pages/Organiser/Audit.razor` · MEM | organiser | Audit trail | | entries stack | M85 |
| P19 | `/organiser/nights/{NightId:guid}/print` | `Pages/Organiser/PrintNight.razor` · SEAT | organiser | no | P10 and P13 "On paper" | prints | M74 |
| P20 | `/organiser/theme` (moves into the System admin area: NM-3) | `Pages/Organiser/Theme.razor` · WEB | as built organiser; decided system admin (NM-1) | no | P09 "Club look" | one column | M87 |
| P21 | `/organiser/email` (moves into the System admin area: NM-3) | `Pages/Organiser/EmailSetup.razor` · NOT | as built organiser; decided system admin (NM-1) | Email, as built; leaves the organiser menu (T192) | | form in one column | M88 to M90 |
| P22 | `/notice/{Code}` | `Pages/Notice.razor` · WEB | anyone | no | redirects from `/join/{link}`, `/setup/{token}` and sign-in | centred page | M08 |
| P23 | `/not-found`, `/{*path:nonfile}` | `Pages/NotFound.razor` · WEB | anyone | no | any address with nothing there (404) | centred page | M08 |
| P24 | `/error` | `Pages/Error.razor` · WEB | anyone | no | a failure on the server | centred page | M08 |
| P25 | `/organiser/seating` | `Pages/Organiser/Seating.razor` · SEAT | organiser | no | old links only: it redirects to P13 | redirects | none |
| P26 | "Sign in first" (no route of its own) | `Routes.razor` · WEB | anyone not signed in who opens a page that needs an account | no | any member or organiser page | centred page with a Sign in button | M08 |

Page addresses with no component: `/sign-in`, `/join/{link}`, `/setup/{token}`, `/attend/remember`,
`/attend/forget`, `/auth/sign-out`, `/mcp` (see `contracts/http-api.md`).

**Pages that do not exist and are not planned**: a separate registration page (signing up is
picking, P04); an "offer to host" page; `/t/{tables}` (the tables are on P03); a first-run page
(T086, when built: `Pages/Setup/FirstRun.razor` · WEB); the System admin area's own pages (NM-1 to
NM-3).

**Counts**: 26 pages (25 routes with a component and "Sign in first"): 8 for attendees and
members, 13 for organisers (two of them move to the System admin area), 5 that end a journey or
redirect.

## 6. Settings

Levels: **club** (the club's default; set on `/organiser/club`) → **mode** (the selection mode's
own settings, shown under that mode: Democracy) → **strategy** (a stage strategy's setting, shown
under its mode) → **series** → **night** (snapshotted when the night opens; a later change applies
from the next night) → **member**. A series or night row that says "from the club" starts from the
level above and can override it. Owner = the module that stores it.

"As built" says where the code keeps it today when that differs; the task moves it.

### 6a. Club (Membership unless said)

| # | Setting | Level | Default | Owner | As built |
|---|---|---|---|---|---|
| S01 | Club name | club | none: entered at first run | Membership | from configuration `Club:Name` (T086) |
| S02 | Default venue | club → series → night | none | Membership; GameNights for a series and night | built |
| S03 | Time zone | club | Europe/London | Membership | built |
| S04 | Usual day, start time, closing time | club → series → night | NM-15 (as built Monday, 19:00, 23:00, which are SSBG's values) | Membership; GameNights for a series and night | built |
| S05 | Capacity limit (people) | club → series → night | none: nobody is refused | Membership; GameNights | built ("attendee limit" on the screens) |
| S06 | Table limit (caps the games that run, never the players at a table) | club → series → night | none | Membership; GameNights | default 12 as built; not on a series or night (T202, T145) |
| S07 | Average table size | club | 4 | Membership | built |
| S08 | Teach allowance, minutes (a gentle hint only) | club | NM-15 (as built 15) | Membership | built |
| S09 | Newcomer nights | club | 3 | Membership | T152 |
| S10 | Theme | club | neutral | Membership | built |
| S11 | Club link (its version; reset only) | club | version 1 | Membership | built |
| S12 | BGG token | club | none | Library (stored encrypted) | Key Vault `Bgg--Token` (T087, NM-5) |
| S13 | Email setup: on, server, port, from, user name, password, use SSL | club | off; port 587; SSL on | Notifications | built |
| S14 | Default selection mode | club → series → night | Democracy | Selection | Membership `ClubSettings.SelectionMode`; no series or night choice (T100) |

### 6b. Democracy (mode) and its stage strategies (Selection unless said)

| # | Setting | Level | Default | Owner | As built |
|---|---|---|---|---|---|
| S15 | How Host call closes | mode → series → night | by hand; or scheduled (a weekday and time on a series, a date and time on a one-off night) | Selection | club and series `phaseSchedule` in Membership and GameNights (T102) |
| S16 | How Voting closes | mode → series → night | by hand; or scheduled | Selection | as S15 |
| S17 | "Closes soon" lead time (scheduled closes only) | mode | NM-13 (as built 3 hours, fixed in code) | Selection | `SelectionApplication.cs` (T148) |
| S18 | Host selection: Volunteer · games each host may run | strategy | 1; the preferred game wins a tie between a host's own nominations | Selection | built as a rule |
| S19 | Game offering: Host picks · games per host | strategy | 3 | Selection | Membership `ClubSettings` (T136) |
| S20 | Host picks · time limit to pick | strategy | none in Democracy | Selection | not applicable until Sortition |
| S21 | Host picks · duplicate nominations allowed | strategy | yes | Selection | built as a rule |
| S22 | Host picks · teaching choice of a new nomination | strategy (per nomination) | "Watch a video" | Selection | built |
| S23 | Participant choice: Ranked choice · maximum ranks | strategy | 3 | Selection | Membership `ClubSettings` (T136) |
| S24 | Ranked choice · minimum ranks | strategy | 1 | Selection | built as a rule (a sign-up with no picks: NM-7) |
| S25 | Ranked choice · OK and no marks | strategy | shown; hidden on a night that starts as STV | Selection | always shown (T142) |
| S26 | Table building · strategies offered | mode → series → night | By hand, Borda, STV | Selection stores; Seating reads | every built strategy is offered (T108) |
| S27 | Table building · default strategy | mode → series → night | By hand | Selection stores; Seating reads | built as By hand |

### 6c. Table building and placement rules (Seating)

| # | Setting | Level | Default | Owner | As built |
|---|---|---|---|---|---|
| S28 | Points per rank | club → night | 3, 2, 1 for 1st to 3rd; 0 for 4th and lower | Seating | the club's in Membership `ClubSettings` (T136); the night's built |
| S29 | Points for a game marked OK | club → night | 0.5; an unmarked game 0 | Seating | as S28 |
| S30 | Number of games that run | night | proposed: participants ÷ average table size, rounded up; the organiser sets or changes it | Seating | built |
| S31 | STV · seat limit per game (the quota) | strategy | the host's maximum players for the game (BGG's if none) | Seating | built |
| S32 | STV · final tie-break | strategy | a seeded draw, logged | Seating | built |
| S33 | STV · low-rank warning | strategy | warn when the night's maximum ranks is 3 or fewer | Seating | built |
| S34 | Placement rules · which are on, and their order (the standing list) | organiser's standing list | Keep-apart pairs, Newcomers off heavy games, Newcomers at teaching tables: on, in that order. Players who need a teach at teaching tables: NM-14 | Seating | built |
| S35 | Placement rules for one night | night | the standing list when the night opens | Seating | built |
| S36 | Keep-apart pairs · the pairs | rule data | none | Seating | built |
| S37 | Newcomers off heavy games · weight limit | rule | BGG weight 3.0 | Seating | built |
| S38 | Auto-publish | — | not in slice 1 (later) | Seating | not built |

### 6d. Series and night (GameNights unless said)

| # | Setting | Level | Default | Owner | As built |
|---|---|---|---|---|---|
| S39 | Series name | series | none | GameNights | built |
| S40 | Recurrence: every 1 to 8 weeks on a weekday | series | every week | GameNights | built |
| S41 | First night, last night | series | last night empty | GameNights | built |
| S42 | Skipped dates | series | none | GameNights | built |
| S43 | When the next night opens | series | when the series has no open night (open on close) | GameNights | built; no "days ahead" choice in slice 1 |
| S44 | Night date, name | night | none | GameNights | built |
| S45 | Venue, start time, closing time | series, night | from the club (S02, S04) | GameNights | built |
| S46 | Capacity limit | series, night | from the club (S05) | GameNights | built; not changeable once open (T144) |
| S47 | Table limit | series, night | from the club (S06) | GameNights | T145 |
| S48 | Selection mode and its settings | series, night (until it opens) | from the club (S14 to S27) | Selection | T100, T101 |
| S49 | The games that run (the Runs ticks) | night | none until table building | Seating | built |

### 6e. Member

| # | Setting | Level | Default | Owner | Who sets it |
|---|---|---|---|---|---|
| S50 | Display name (unique in the club; 1 to 40 characters) | member | as typed or from sign-in | People | the member; an organiser for them (M83) |
| S51 | Email "nominations open" | member | on | Notifications | the member (M11); an organiser for them (M84) |
| S52 | Email "voting open" | member | on | Notifications | as S51 |
| S53 | Email "voting closes soon" | member | on | Notifications | as S51 |
| S54 | Email "tables published" | member | on | Notifications | as S51 |
| S55 | Email "your seat changed" | member | on | Notifications | as S51 |
| S56 | Email "night cancelled", "night moved" | member | on | Notifications | as S51 |
| S57 | Email "role changed" | member | on | Notifications | as S51 |
| S58 | Newcomer mark | member | automatic (S09) | Membership | an organiser marks or unmarks (M69) |
| S59 | Remembered name on this device | device | none | the `club_link` cookie | the person (M03) |

Not settings in slice 1: "Volunteer as Table Host" (Sortition's Raffle, feature 002); the Maybe
answer (after slice 1); the standing open table (feature 002); a member's sign-in and email
address (theirs, never changed for them).

**Counts**: 59 settings: 14 club, 13 Democracy, 11 table building and placement rules, 11 series
and night, 10 member.

## 7. Contracts

Brought in line with sections 4 to 6 on 2026-12-09:

- [contracts/http-api.md](contracts/http-api.md): section 4 of this plan is the index from moment
  to operation, and the contract holds each body and refusal. Signing up and picking are described
  as one act; "offers to host" wording is gone from Democracy; `Registration` as a phase kind and
  the registration window routes are marked as built and to remove (T197); the operations built
  since (tables, the club link tutorial link, clearing a night's placement rules, themes) are
  listed; what is not built is named; a Selection mode section says what M49 sends.
- [contracts/mcp-tools.md](contracts/mcp-tools.md): the 19 tools built since the last reconcile
  are listed; `nominate_game` no longer says "offer to host"; the four moments with no tool name
  are named (NM-17).
- [contracts/domain-events.md](contracts/domain-events.md): RegistrationClosed and
  RegistrationReopened are marked to remove (T197); the events the code publishes that were
  missing (GamesThatRunSet, EmailSetupChanged, GameUpdated, MemberJoined) and the two planned ones
  (SelectionModeChanged, GameNightEdited) are listed.
- `contracts/club-import.md` is unchanged: it belongs to M91, whose slice is NM-2.

`data-model.md` gains a dated note for the same decisions (no registration window; the club's
default mode is Selection's; the fourth placement rule). `research.md` and `quickstart.md` are
unchanged.

## 8. Project Structure

### Documentation (this feature)

```text
specs/001-first-slice/
├── plan.md               this file
├── plan.history.md       the plan before 2026-12-09, whole
├── research.md
├── data-model.md
├── quickstart.md
├── compliance.md         requirement-by-requirement state of the code (written against 9e42d87)
├── contracts/            http-api.md, mcp-tools.md, domain-events.md, club-import.md
├── tasks.md              one task per piece of work, each naming its rows
└── tasks.history.md      tasks.md before 2026-12-09, whole
```

### Source Code (repository root)

```text
src/
  SharedKernel/                     ids, Result, ApiResult, events, outbox, live-updates port
  People/                           GameKnights.People, .Contracts, .Mcp; SignIn/Auth0, SignIn/Development
  Membership/                       GameKnights.Membership, .Contracts, .Razor, .Mcp
  Library/                          GameKnights.Library, .Contracts, .Razor (GameCard, GameFinder); Reference/Bgg, Reference/Recorded
  GameNights/                       GameKnights.GameNights, .Contracts, .Razor, .Mcp; Links/DataProtection
  Selection/                        GameKnights.Selection, .Contracts, .Razor, .Mcp
    Modes/Democracy/
    HostSelection/Volunteer/        + .Razor (HostCall, LinkHostCall)
    GameOffering/HostPicks/         + .Razor (NominateGames)
    ParticipantChoice/RankedChoice/ + .Razor (EditPicks, TeachAnswers)
  Seating/                          GameKnights.Seating, .Contracts, .Razor, .Mcp
    TableBuilding/ByHand/  Borda/  Stv/
    PlacementRules/KeepApart/  NewcomersOffHeavyGames/  NewcomersAtTeachingTables/  NeedsATeachAtTeachingTables/
    Approaches/  Allocators/  Analyses/
  Notifications/                    GameKnights.Notifications, .Contracts, .Razor, .Mcp; Channels/Email
  Hosts/
    GameKnights.Api/                Endpoints/, Screens/, Auth/
    GameKnights.Api.Client/         IClubApi (ClubApi*.cs), HttpClubApi, Screens/ views
    GameKnights.Web/                Shared/MainLayout.razor, Pages/, wwwroot/app.css, themes/, fonts/
    GameKnights.Mcp/  GameKnights.Workers/  GameKnights.Host/  GameKnights.AppHost/  GameKnights.ServiceDefaults/
tests/
  Unit/ Property/ Architecture/ Integration/ E2E/ Perf/ Fakes/
```

**Structure Decision**: unchanged from the plan of 2026-12-07 (see plan.history.md): the design
doc's layout, limited to the seven modules this slice needs.

## 9. Needs Martin

One line each. Until answered, the cells that name them stay as they are and their tasks are
blocked.

| # | Question | Blocks |
|---|---|---|
| NM-1 | System admin area: who may use it, the owner only or every organiser? | M87 to M93, T191, T192 |
| NM-2 | System admin area: are the area, Import, Export and Backup slice 1, or later? | M91 to M93, T191, T193 to T195 |
| NM-3 | System admin area: its page addresses, where it is linked from, and the names of the Import, Export and Backup operations and tools (the contract's names are placeholders). | M87 to M93, T192 to T195 |
| NM-4 | Export: which format? Backup: how is a restore made safe, and are backups really copied to storage (no code was found)? | M92, M93, T194, T195 |
| NM-5 | BGG token: entered in the app (as decided, FR-036) or left in Key Vault as built, and on which page? | M94, T086, T087 |
| NM-6 | Theme page: remove the contrast check that organisers see (it is built; the design says "to confirm")? | M87, T099, T180 |
| NM-7 | Can a person sign up with no picks ("I'll play anything")? The API and `register_for_night` allow it today. | M23, T200 |
| NM-8 | When can a person add their own name: only while Voting is open? Before it opens (during Host call)? After it closes (latecomers), or does an organiser add them then? | M23, M34, T197, T200 |
| NM-9 | Does nominating a game sign the host up for the night, since their default picks are their ballot? | M14, M32, T200 |
| NM-10 | Organiser menu: which entries, in what order? Built: Dashboard, Nights, Build tables, Members, Audit trail, Club settings, Email. The design canvas shows Dashboard, Seating, Members, Nominate games. | section 5, T203 |
| NM-11 | Members' menu: "Use with your AI assistant" is decided as a menu entry, but members have no menu, only tiles on the home page. Is a member menu wanted, and what is in it? | P08, T203 |
| NM-12 | The name of Democracy's host selection strategy: "Volunteer" now clashes with Sortition's "Volunteer as Table Host". Keep or rename? | T103, T199 |
| NM-13 | "Voting closes soon": how long before a scheduled close (3 hours is fixed in code today)? | S17, T148 |
| NM-14 | Is "Players who need a teach at teaching tables" on by default on a new deployment? The other three are decided as on. | S34 |
| NM-15 | Product defaults for the usual day, start time, closing time and teach allowance: none (each club enters them), or which values? Built: Monday, 19:00 to 23:00, 15 minutes, which are SSBG's. | S04, S08, T202 |
| NM-16 | Placement rules: one admin page per rule (FR-044) or the one shared page as built? | M66, T164 |
| NM-17 | Names for the MCP tools of four organiser moments that have none: nominate for a member (M21), sign up or vote for a member (M34), list the stage strategies (M49), change an open night (M50). | M21, M34, M49, M50 |
| NM-18 | Are organisers flagged as newcomers for their first nights like everyone else (FR-022b)? Built: organisers are left out. | M71, T152 |
| NM-19 | Phases lock once tables are published. Is "Unpublish tables" (which unlocks them) in slice 1? It is not built. | M44, M64 |
| NM-20 | The design canvas (boards 11 to 16) is not in the repository. Where does a builder read it, and is board 11's selection mode section approved? | T073, T112, M49 |
| NM-21 | Which strategy contributes the Host call phase, Volunteer (as built) or Host picks? Needed to build phases from the night's strategies. | T102 |

## Complexity Tracking

No constitution violations to justify.
