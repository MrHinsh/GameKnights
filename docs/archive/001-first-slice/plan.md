# Implementation Plan: First Slice — Run the Weekly Game Night Without the Sheet

**Acceptance baseline (14 December 2026):** [the unified design](../../archive/design.md) and [specification](spec.md) contain the approved requirements. The [decision ledger](decisions-2026-12-13.md) is provenance; the [completion plan](completion-plan.md) tracks delivery. R01/R02 visuals are approved; R03–R24/C01 remain pending. Planned requirements are not implementation or acceptance claims.

**Feature identifier**: `001-first-slice` (current checkout: `main`) | **Date**: 2026-12-09 | **Spec**: [spec.md](spec.md)

**Input**: `specs/001-first-slice/spec.md`; `docs/archive/design.md` (primary: its dated "decided" entries and
ticked open questions); `.specify/memory/constitution.md`. The plan of 2026-12-07 is kept whole in
[plan.history.md](plan.history.md).

## How to read this plan

This plan is written so the slice can be built without guessing. It has five lists:

1. **Journey moments** (section 4): one row for every thing a person, or the app itself, does in
   slice 1. Each row names who, where, the page, the API operation, the MCP tool, the owning module,
   the settings read, the events, the data, the tests and the requirement.
2. **Pages** (section 5): every page, its route, who may open it, where it sits in the menu, and how
   it behaves on a phone.
3. **Settings** (section 6): every setting, its level, its default and its owner.
4. **Sections 4i/4j** describe additional current journey contracts and invariants. Each planned change remains distinct from the recorded implementation state.
5. **Needs Martin** (section 9): everything a builder would otherwise have to invent. Nothing in
   that list is written into a row as if it were decided; a cell that depends on it says `NM-n`.

**Rule used to write it**: a cell holds only what is decided (a dated "decided" entry or a ticked
item in `docs/archive/design.md`, or a Clarification in `spec.md`), what Martin said
(`private/martin-decisions-by-mode.md`), what the mode matrix records
(`private/decisions-2026-12-09.md`; the triage Martin decided on 2026-12-09,
`private/spec-check/triage.md`: every "Keep" and every item a decision already asked for is a
decided feature, every "Remove" and every item that contradicted a decision is decided not to
exist), or what the code already does (named "as built", with its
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
- **Votes are open**: everyone with the club link sees everyone's picks, first names, adding surname initials only for collisions (Q24).
- **System admin area**: a separate area holding Theme, Email setup, Import, Export and Backup.
- **Answers of 2026-12-10** (section 9): the System admin area is for system admins only (a new role) and is slice 1 with Theme and Email setup, at `/admin/…`; nominating a game signs the host up; a person can add their name during the Host call and late after Voting closes; placement rules are renamed Policies; Democracy's host selection strategy is "Open host call"; up to 3 "closes soon" reminders; the whole navigation is rebuilt from a design Martin approves first.
- **Later the same day** (section 4i): a sign-up with no picks is allowed; seating a latecomer signs
  them up; the BGG token stays in Key Vault; the club's name, time zone, venue and each series' day
  and times are asked for in the app, never built in (SSBG's Monday, 19:00 to 23:00 and 15-minute
  teach allowance are not product defaults); there is no "current night" address, no Save draft
  button, no Suspended state, no SQL Server; SQLite is the one database.
- **Two options at every extension point** (decided by Martin 2026-12-11: "I want to ensure that
  every extension point has two options"): every extension point offers at least two working
  strategies. Slice 1 leaves gaps that feature 002 must close (NM-41; docs/archive/design.md, "Two options
  at every extension point").
- **Sign-in and notifications email** (decided by Martin 2026-12-11): a person is identified by their
  Auth0 identity, never by email; emails go to a separate notifications email that the member
  changes, defaulting to the email from sign-in (FR-027b, M120, T251; NM-39 open).

## 2. Technical Context

**Language/Version**: C# 14 on .NET 10

**Primary Dependencies**: ASP.NET Core minimal APIs; Blazor Web App (interactive server); EF Core
10; SignalR (live picks); .NET Aspire (local); Auth0 (OIDC: email one-time code, Google,
Microsoft); SMTP email, set up in the app; ASP.NET Core Data Protection (the club link, stored
secrets); ModelContextProtocol server at `/mcp`

**Storage**: SQLite, a file per deployment, everywhere (decided 2026-12-09: SQL Server as a second
engine is removed, T211); one DbContext, outbox and inbox per module

**Testing**: xUnit, FsCheck, NetArchTest, Aspire.Hosting.Testing, Playwright for .NET, `TimeProvider` fakes

**Target Platform**: Linux App Service B1; phones (iOS Safari 16.4+, Android Chrome) and laptops

**Project Type**: Web application, single deployable (modular monolith)

**Performance Goals**: register and vote from the club link in under 60 s on a phone (SC-001); about
50 members voting in 10 minutes with pages under 1 s

**Constraints**: no passwords; no club id on rows; one use case writes one DbContext; Domain and
Application free of EF Core, ASP.NET Core and SignalR; BGG calls through one leased worker; WCAG
2.2 AA; every drag has buttons; parity (screen, API operation and MCP tool) on every commit

**Scale/Scope**: one club, about 50 participants a week, about 15 offered games, about 12 tables;
102 journey moments (104 rows: M63 is removed and M94 records that the BGG token is the deployment's), 30 pages (P27 to P30 added 2026-12-10, not built), 58 settings (sections 4 to 6)

## 3. Constitution Check

*GATE: passes before Phase 0 and again after Phase 1 design.*

| Rule | How this plan meets it | Status |
|---|---|---|
| I. No harder than the sheet | Rows M02, M22: open the link, add a name, pick games; no sign-in on that path | Pass |
| II. Rules, not AI | Table building strategies and placement rules are pure functions of the seating snapshot and a seed | Pass |
| III. Organisers have the final say | Rows M34, M62, M42 to M45: organisers override registrations, picks, seats and phases; every override audited | Pass |
| IV. Keep data small, keep it fixable | Name-only = name; account = name and email; CSV and print (M71 to M73) | Pass |
| V. Named after the club's work | Modules People, Membership, GameNights, Selection, Seating, Library, Notifications | Pass |
| One club per deployment | No club id anywhere | Pass |
| Dependency direction; one DbContext per use case; outbox | Section 4 names one owning module per row; cross-module change is by the events in `contracts/domain-events.md` | Pass |
| Parity | Every row has page, operation and tool, or a reason in the journey list (`tests/Architecture/ParityTests.cs`) | Pass |
| Nothing a strategy is chosen by code | Rows M47, M50 and tasks T100 to T102, T108, T111 finish the settings snapshot | Open work, no violation |

No violations, so Complexity Tracking is empty.

### 3a. Delivery and parity boundaries

The [completion plan](completion-plan.md) supersedes older proposed work ordering for remaining Slice 1 work. All 46 decisions are mapped to requirements/owners/tasks in the [ledger](decisions-2026-12-13.md). Existing checked tasks describe historical implementation, not conformance to these amendments.

| New/changed journey | Owner and API / MCP contract | Screen / approval state |
|---|---|---|
| Organiser compose → audience/content preview → Send → delivery report | Notifications; `POST /api/organiser/messages/preview`, `POST /api/organiser/messages`, `GET /api/organiser/messages/{id}`; `preview_organiser_message`, `send_organiser_message`, `get_organiser_message` | Proposed `/organiser/messages`; gallery R04; not built/approved |
| Name-only browser opt-in, per-kind preferences and device revocation | Notifications behind validated club-link attendee identity; `/api/n/{link}/notifications/*`, analogous account operations; browser permission/keys remain device-only | Night → notification controls, R05. MCP can manage account preferences/revoke own subscriptions, but cannot grant browser permission or obtain its device keys: explicit device-only exemption |
| Email pending/confirm/resend/clear | People `/api/me/notifications-email*`; matching `set_notifications_email`, `confirm_notifications_email`, `resend_notifications_email_confirmation` | My account R06; confirmation token travels only in its designated email link, never in audit/broadcast |
| Full recovery readiness/status | Membership backup use case + host driven recovery ports; existing backup routes gain preflight/result fields; new GET `/api/admin/backups/restores/{restoreId}` and `get_restore_status` provide authorised status | R11; maintenance/status is operational display, not a second recovery command |
| Provider readiness and authorised tool catalogue | Safe read queries from host composition, `/api/admin/sign-in/readiness`, `/api/me/assistant-tools`; `get_sign_in_readiness`, `list_my_assistant_tools` | R16/R17; configuration remains deployment-managed |
| Prefer four / frozen order / configured reminder channels | Owning existing settings/policy operations; same screen/API/MCP payload semantics | R09/R10; gallery drafts pending |

New paths above are proposed contract targets, not claims of implemented routes. Per-browser permission/native printing/current-page unsaved theme preview are explicitly device/presentation-only; their underlying data/configuration operations retain parity. Do not add meaningless tools that pretend to operate someone else's browser.

Validation must cover multi-browser delivery/revocation, pending vs active email and privacy, audience authorisation/Markdown safety/idempotent sends, atomic last-admin protection, additive import conflicts/version compatibility, portable-data fidelity versus full restore, policy data/order snapshots and stronger-policy precedence for target four. New data-model fields need implementing task citations; see T255–T271.

## 4. Journey moments

**Legend**

- **Who**: **L** = visitor through the club link (a name-only member; no account); **M** = member
  signed in; **H** = host (a person who nominated a game for that night; L or M); **O** =
  organiser; **S** = system admin (decided 2026-12-10, NM-1: a new role, held by whoever ran first run and the people a system admin names; as built, organisers); **App** = the app
  itself (a worker or an event handler).
- **Mode**: **All** = every selection mode; **Democracy** = Democracy only. Sortition's moments are
  feature 002 and have no row.
- **Stage**: the stage and strategy the moment belongs to, and the phase it needs open.
- **Page**: route · Razor component · project. Projects: **GN** =
  `src/GameNights/GameKnights.GameNights.Razor`; **OHC** =
  `src/Selection/HostSelection/OpenHostCall/GameKnights.Selection.HostSelection.OpenHostCall.Razor`
  (as built `src/Selection/HostSelection/Volunteer/GameKnights.Selection.HostSelection.Volunteer.Razor`;
  renamed by T219, NM-27);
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
| M02 | Join by name through the club link, one field suggesting club names as you type (board 17d, T314; `suggest_names`, GET `/n/{link}/people/suggest?q=`) | All | none | L | `/n/{Link}` · `Pages/OpenLink/GameNightPage.razor` · GN | POST `/n/{link}/people` `{ name }` · refusals: link, 409 duplicate name | none: name-only | People · `IAddNameOnlyMember`; Membership handles NameOnlyMemberAdded | Club link version (club) | NameOnlyMemberAdded | Person, Membership, cookie `club_link` | `tests/Unit/People/DisplayNameTests.cs`, `tests/E2E/AttendeeWithoutAccountJourneyTests.cs`, `tests/E2E/ClubLinkJourneyTests.cs` | FR-001, FR-001a, FR-002, FR-006 | Built |
| M02a | Get name suggestions while joining (decided 2026-12-16, board 17d, T314) | All | none | L | `/n/{Link}` · the name field on the nights list and night page · GN | GET `/n/{link}/people/suggest?q=` · refusals: link, 400 fewer than 2 letters | `suggest_names` | People | none | none | Person | to be added with T314 | FR-055d | Not built |
| M03 | Be remembered on this device, or "Forget me on this device" | All | none | L | `/n/{Link}` · `GameNightPage.razor` · GN; `/` · `Home.razor` · WEB | GET `/attend/remember?link=&person=&returnUrl=`, GET `/attend/forget?returnUrl=` (page addresses) | none: name-only | GameKnights.Api · `Auth/AttendeeCookie.cs` | Club link version (club) | none | cookie `club_link` | `tests/E2E/AttendeeWithoutAccountJourneyTests.cs` | FR-001, FR-001c | Built |
| M04 | Sign in, or "Sign in instead" from the club link | All | none | L, M, O | `/sign-in`, `/join/{link}` (page addresses; no component) | GET `/sign-in?returnUrl=`, GET `/join/{link}?signin=1` · refusals redirect to `/notice/{code}`: `invite-invalid`, `suspended`, `sign-in-failed` | none: the MCP server signs people in itself | People · `ISignIn`; Membership · `IJoinTheClub` | Sign-in strategy (deployment) | MemberJoined | Person, Membership | `tests/E2E/JoinAndMergeJourneyTests.cs` | FR-005, FR-006, FR-038b | Built |
| M05 | See who I am signed in as | All | none | M, O | none: the top bar of every page shows the name (`Shared/MainLayout.razor` · WEB) | GET `/me` · mem | `who_am_i` | People · `IPeopleQueries` | none | none | Person | `tests/E2E/McpJourneyTests.cs` | FR-005 | Built |
| M06 | See the upcoming nights; "Join the club" is one name field (board 17d, T314) | All | none | L, M | `/n/{Link}` · `GameNightPage.razor` · GN | GET `/n/{link}/nights` · link; GET `/me/nights` · mem | `list_upcoming_nights` | GameNights · `IGameNightQueries` | none | none | GameNight, Registration | `tests/E2E/AttendeeWithoutAccountJourneyTests.cs`, `tests/E2E/McpJourneyTests.cs` | FR-001 | Built |
| M07 | Open one night: games offered, who is coming with their picks, the tables once published | All | none | L, M | `/n/{Link}/nights/{NightId:guid}` · `GameNightPage.razor` · GN | GET `/n/{link}/nights/{nightId}` · link; GET `/me/nights/{id}` · mem | `get_night` | GameKnights.Api · `Screens/OpenLinkScreen.cs` (composes GameNights, Selection, Seating, Library) | Max ranks (strategy, night snapshot) | none | GameNight, Nomination, Ballot, SeatingPlan.Published | `tests/E2E/OpenLinkJourneyTests.cs`, `tests/E2E/PrivacyTests.cs` | FR-018, FR-026, FR-032 | Built; Planned Q44/R24 amendment: existing night response and `get_night` include optional attendance-gated `estimatedTableSize`, same applicable snapshot configuration/privacy; T267 |
| M08 | See what happened when something can't go ahead | All | none | anyone | `/notice/{Code}` · `Pages/Notice.razor`; `/not-found`, `/{*path:nonfile}` · `Pages/NotFound.razor`; `/error` · `Pages/Error.razor`; a signed-out person on a page that needs an account is sent to `/sign-in` by `Routes.razor` (no "Sign in first" page, decided 2026-12-15) · all WEB | none (page addresses); unknown `/api` paths answer problem details 404 | none: pages that end a journey | GameKnights.Api · `Auth/Notice.cs` | Club name, theme (club) | none | none | to write: `tests/E2E/PublicPagesTests.cs` (T198) | FR-038a | Built, untested |
| M09 | See a feature that needs an account as locked, marked "Login required" | All | none | L | `/n/{Link}` · `GameNightPage.razor` · GN; `/` · `Home.razor` · WEB | carried in GET `/n/{link}/nights/{nightId}` | none: name-only | GameKnights.Api · `Screens/OpenLinkScreen.cs` | none | none | none | `tests/E2E/AttendeeWithoutAccountJourneyTests.cs`; to write: no weekly-cycle action is locked (T150) | FR-001b | Part |
| M10 | Set up an AI assistant | All | none | M, O (L sees it locked) | `/me/ai-assistant` · `Pages/Me/AiAssistant.razor` · WEB | none | none: an assistant needs the steps before it can connect | none | none | none | none | `tests/E2E/McpJourneyTests.cs` | design: MCP setup on the screens | Built |
| M11 | Choose which emails I get | All | none | M, O | `/me/notifications` (decided 2026-12-10; `/me/emails` and `/me/channels` redirect there) · `Pages/Me/Channels.razor` · NOT | GET · PUT `/me/emails` (was `/me/channels`) `{ kind, on }` · mem | `get_my_emails`, `set_my_email` | Notifications · `IChannelPreferences` | Email per message kind (member) | none | ChannelPreference | `tests/Unit/Notifications/MessageRulesTests.cs` | FR-028 | Built |

### 4b. Host call phase (Democracy: Open host call, Host picks)

Nominating a game is what makes a person a host. There is no "offer to host" step in Democracy.
Decided 2026-12-10 (NM-21): adding your name and clicking "Host games" makes you a host, and then you
pick games, so it is still two stages: host selection (Open host call, named Volunteer as built until T219 renames it, and
in the **OHC** project), then game offering (Host picks). Phases belong to the selection mode, not
to strategies (decided 2026-12-10, NM-21, as decided 2026-12-09): Democracy declares its phases,
Host call then Voting, and its strategies run inside them; one engine for all nights (T102). Nominating a game signs the host up for the night, and the nominated
game counts as one of their picks (NM-9, T216).

| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M12 | Find a game on BoardGameGeek | Democracy | 2 Game offering: Host picks · Host call open | L, M | the night's page `/n/{Link}/nights/{NightId:guid}` (P03): "Host games" opens the search and the host's own nominations in place, with the other hosts' games in view (area `NominateGames.razor` · HP; FR-012c, T231); as built `/host-call` · `Pages/HostCall.razor` · OHC and `…/host` · `Pages/LinkHostCall.razor` · OHC, which go to the night's page by T231 | GET `/games/search?q=`; GET `/n/{link}/games/search?q=` · link | `search_games` | Library · `IFindAGame` (cache, then BGG through `IGameReference`) | BGG token (deployment, Key Vault) | GameUpdated | Game | `tests/Integration/BggAdapterTests.cs`, `tests/E2E/HostCallJourneyTests.cs` | FR-012, FR-013 | Built |
| M13 | See the host call and my nominations, each with its points and how many likely players need a teach | Democracy | 2 Host picks | H (L, M) | as M12 | GET `/game-nights/{id}/host-call`; GET `/n/{link}/nights/{nightId}/host-call/{personId}` · link (`GET /host-call`, "the current night", is removed: 4i) | `get_my_nominations` (takes the night) | GameKnights.Api · `Screens/HostCallScreen.cs` (Selection `ISelectionQueries`; Seating points for own games) | Games per host (strategy); points per rank (night) | none | Nomination, Ballot | `tests/E2E/HostCallJourneyTests.cs`; to write: a host sees points for their own games only (T146) | FR-016c, FR-016d | Part |
| M14 | Nominate a game, which makes me a host | Democracy | 1 Host selection: Open host call; 2 Host picks · Host call open | L, M | as M12 | POST `/game-nights/{id}/nominations` `{ gameId, preferred, minPlayers?, maxPlayers?, tutorialLink?, teaching? }`; POST `/n/{link}/nights/{nightId}/host-call/{personId}/nominations` `{ bggId, preferred, minPlayers?, maxPlayers? }` · refusals: link, acct, closed, 409 over the limit; either takes, in place of a BGG game, a game not on BGG: `{ name, minPlayers, maxPlayers, playingTimeMinutes, weight?, link?, imageUrl? }`, saved in the club's games (FR-012d, T232) | `nominate_game` | Selection · `INominate`; Library saves the game not on BGG | Games per host, default 3 (strategy) | GamesOffered (actor, channel); the host is signed up (NM-9) | Nomination, Registration, Game | `tests/Unit/Selection/NominationTests.cs`, `tests/E2E/HostCallJourneyTests.cs`, `tests/E2E/AttendeeWithoutAccountJourneyTests.cs`; to write for T232: `tests/E2E/OpenLinkJourneyTests.cs` | FR-001, FR-012, FR-012d | Built; wording to fix (T199); signing the host up is T216; a game not on BGG is T232 |
| M14a | Edit a game not on BGG that I host (FR-012d) | All | 2 Host picks | H | as M12, on the game card | PUT `/games/{gameId}` (name not confirmed) | `edit_game` (name not confirmed) | Library | none | GameUpdated | Game | to write: `tests/Unit/Games/GameDetailsTests.cs`, `tests/E2E/OpenLinkJourneyTests.cs` (T232) | FR-012d | Not built (T232) |
| M15 | Withdraw a nomination | Democracy | 2 Host picks · until Voting closes | H | as M12 | DELETE `/game-nights/{id}/nominations/{nid}`; DELETE `/n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}` · link, acct, closed | `withdraw_nomination` | Selection · `INominate` | none | NominationWithdrawn | Nomination; votes on it move up | `tests/Unit/Selection/NominationTests.cs` | FR-015 | Built |
| M16 | Mark a nomination preferred | Democracy | 2 Host picks | H | as M12 | POST `…/nominations/{nid}/preferred` (member and club link forms) · link, acct | `mark_preferred_nomination` | Selection · `INominate` | none | GamesOffered | Nomination.Preferred | `tests/Unit/Selection/NominationTests.cs` | FR-012 | Built |
| M17 | Set a nomination's minimum and maximum players | Democracy | 2 Host picks | H | as M12 | PUT `…/nominations/{nid}/players` `{ minPlayers, maxPlayers }` (member and club link forms) | `set_nomination_players` | Selection · `INominate` | none | GamesOffered | Nomination.MinPlayers, MaxPlayers | `tests/Unit/Selection/NominationTests.cs` | FR-037 | Built; after Voting closes an organiser may change it, the host may not (NM-22, T225) |
| M18 | Add or remove an expansion | Democracy | 2 Host picks | H | as M12 | POST · DELETE `…/nominations/{nid}/expansions` `{ bggId?, name }`, `?name=` (member and club link forms) | `add_expansion`, `remove_expansion` | Selection · `INominate` | none | GamesOffered | Nomination.Expansions | `tests/Unit/Selection/NominationExpansionTests.cs` | FR-037 | Built; after Voting closes an organiser may change them, the host may not (NM-22, T225) |
| M19 | Say how players learn the game (the teaching choice) | Democracy | 2 Host picks | H | as M12 | PUT `/game-nights/{id}/nominations/{nid}/teaching` `{ teaching }`; PUT `/n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/teaching` | `set_nomination_teaching` | Selection · `INominate` | Teaching choice of a new nomination: "Watch a video" (strategy) | GamesOffered | Nomination.Teaching | `tests/Unit/Selection/NominationTeachingTests.cs` | FR-012b | Built |
| M20 | Give the game a tutorial link | Democracy | 2 Host picks | H | as M12 | PUT `/game-nights/{id}/nominations/{nid}/tutorial` `{ tutorialLink }`; the club link form under `/n/{link}/nights/{nightId}/host-call/{personId}/nominations/{nid}/tutorial` | `set_tutorial_link` | Selection · `INominate` | none | GamesOffered | Nomination.TutorialLink | `tests/Unit/Selection/NominationTeachingTests.cs` | FR-012a | Built |
| M21 | Organiser nominates, changes or withdraws for any member (proxy) | Democracy | 2 Host picks · any time | O | the night's page (P03), "Host games" acting for a chosen member (T231; as built `/host-call` · `HostCall.razor` · OHC) | POST · PUT · DELETE `/game-nights/{id}/nominations/for/{personId}`; PUT `/game-nights/{id}/nominations/{nid}/teaching/for/{personId}` · org | `nominate_for_member` (named 2026-12-10, NM-17; not built) | Selection · `INominate` (proxy) | none | GamesOffered, NominationWithdrawn (channel Proxy) | Nomination.IsProxy | to write: `tests/Unit/Selection/NominationTests.cs` proxy cases; `tests/E2E/HostCallJourneyTests.cs` (T149) | FR-006, FR-012 | Not built |
| M22 | See a gentle hint when a game may not finish before closing | Democracy | 2 Host picks | H | on the game card: `GameCard.razor` · `src/Library/GameKnights.Library.Razor` | carried in M13 | carried in `get_my_nominations` | Library · playing-time fit (pure rule) | Closing time (night); teach allowance (club) | none | Game, Nomination.Teaching | `tests/Unit/Games/PlayingTimeFitTests.cs` | FR-014 | Part (T167) |

### 4c. Voting phase (Democracy: Ranked choice). Signing up is voting

R01 phone/desktop design is approved: always-visible numbered ranks, direct reorder/remove at any configured K, aligned desktop actions/phone groups and explicit Save/Cancel until voting closes. Local draft and popup state are presentation-only; existing ballot operations/tool preserve parity (T094/T095/T269).


| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M23 | Sign up for a night: add my name and pick my games, in one act | Democracy | 3 Participant choice: Ranked choice · Voting open; adding my name alone also during the Host call and late after Voting closes, with no ballot (decided 2026-12-10, NM-8; T215) | L, M | `/n/{Link}/nights/{NightId:guid}/picks/{PersonId:guid}` · `Pages/OpenLink/PicksPage.razor` · GN (area `EditPicks.razor` · RC) | The screen calls, in turn: POST `/n/{link}/nights/{nightId}/registrations` `{ name }` or `{ personId }`, then PUT `/n/{link}/nights/{nightId}/ballots/{personId}`; signed in: PUT `/me/nights/{id}/registration`, then PUT `/me/nights/{id}/ballot` · refusals: link, acct, closed, full, 409 duplicate name | `register_for_night` then `set_my_picks` | GameNights · `IRegister` (who is coming); Selection · `IRankOfferedGames` (the ballot) | Capacity limit (night); max and min ranks (strategy, night snapshot) | RegistrationChanged, VotesChanged | Registration, Ballot | `tests/E2E/OpenLinkJourneyTests.cs` (under 60 s), `tests/Unit/Selection/BallotTests.cs` | FR-001, FR-002, FR-011, FR-016 | Built as two steps; one act on the screen is T200. A sign-up with no picks is allowed (decided 2026-12-09; T205) |
| M24 | See my picks | Democracy | 3 Ranked choice | L, M | `/n/{Link}/nights/{NightId:guid}` · `GameNightPage.razor` · GN | GET `/n/{link}/nights/{nightId}/ballots/{personId}`; GET `/me/nights/{id}/ballot` | `get_my_picks` | Selection · `ISelectionQueries` | none | none | Ballot | `tests/E2E/McpJourneyTests.cs` | FR-016 | Built |
| M25 | Change my picks until voting closes: 1st, 2nd, 3rd by buttons and by drag, OK and Not for me | Democracy | 3 Ranked choice · Voting open | L, M | PicksPage (as M23) | PUT `/n/{link}/nights/{nightId}/ballots/{personId}` `{ ranks, ok, no, teach? }`; PUT `/me/nights/{id}/ballot` · link, acct, closed | `set_my_picks` | Selection · `IRankOfferedGames` | Max ranks default 3, no minimum (empty picks allowed); OK and no marks shown; on a night that starts as STV the no mark is hidden and OK shows (strategy, night snapshot) | VotesChanged (actor, channel) | Ballot | `tests/Unit/Selection/BallotTests.cs`, `tests/E2E/AttendeeScreensJourneyTests.cs` | FR-016, FR-016b, FR-017, FR-033 | Built; STV-night no-mark hiding is T142 |
| M26 | Say "Needs a teach" or "Knows the game" for a game on my picks | Democracy | 3 Ranked choice · Voting open | L, M | PicksPage (area `TeachAnswers.razor` · RC) | `teach` in the ballot PUT of M25 | `set_teach_answers` | Selection · `IRankOfferedGames` | none | VotesChanged (carries no answer) | Ballot.Teach | `tests/Unit/Selection/BallotTeachTests.cs`, `tests/E2E/TeachAnswerJourneyTests.cs` | FR-016d | Built |
| M27 | Withdraw from a night | All | none · until Voting closes in Democracy | L, M | `/n/{Link}/nights/{NightId:guid}` · `GameNightPage.razor` · GN | DELETE `/n/{link}/nights/{nightId}/registrations/{personId}` · link, acct; DELETE `/me/nights/{id}/registration` | `withdraw_from_night` | GameNights · `IRegister` | none | RegistrationChanged | Registration.Withdrawn | `tests/E2E/OpenLinkJourneyTests.cs` | FR-001 | Built |
| M28 | Search, filter (complexity, game type (T248, added 2026-12-11), host, mechanism; players, playing time and teaching decided 2026-12-16, T312) and sort the games offered; on a phone behind a Filters sheet (boards 1c and S4) | Democracy | 3 Ranked choice | L, M | `/n/{Link}/nights/{NightId:guid}` · `GameNightPage.razor` · GN (`GameFinder.razor` · `src/Library/GameKnights.Library.Razor`) | carried in M07 | `list_offered_games` | GameKnights.Api.Client · `Screens/OfferedGameFinder.cs` (no rule on the server) | none | none | none | `tests/Unit/Games/OfferedGameFinderTests.cs`, `tests/E2E/AttendeeScreensJourneyTests.cs` | FR-018a | Built (9640338) |
| M29 | Search, filter and sort the games while picking, with "Hide what I've picked" (decided 2026-12-16, board S4, T312) | Democracy | 3 Ranked choice | L, M | PicksPage (as M23) | carried in M07 | `list_offered_games` | as M28 | none | none | none | as M28 | FR-018a | Built (9640338) |
| M30 | Find a person or a game in who is coming, me first, hosts marked | All | none | L, M | `/n/{Link}/nights/{NightId:guid}` · `GameNightPage.razor` · GN | carried in M07 | `get_night` | GameKnights.Api · `Screens/OpenLinkScreen.cs` | none | none | Registration, Ballot | `tests/E2E/AttendeeScreensJourneyTests.cs` | FR-018 | Built (9640338) |
| M31 | See each game's BGG details and game type chips (T248), with mechanisms and description on hover, focus or tap | All | none | L, M, O | game card: `GameCard.razor` · `src/Library/GameKnights.Library.Razor` | carried in M07 and M13 | `list_offered_games` | Library · `IGameQueries` | none | GameUpdated | Game (mechanisms, description cached) | `tests/Unit/Games/GameDetailsTests.cs`, `tests/Integration/BggGameDetailsTests.cs` | FR-013 | Built (9640338) |
| M32 | A host's picks default to their own nominations, preferred first, until they change them | Democracy | 3 Ranked choice | App, for H | shown as defaults on GameNightPage and PicksPage | carried in the ballot GET of M24 | carried in `get_my_picks` | Selection · `ISelectionQueries` (default ballot) | none | none | Ballot (default), Nomination | `tests/Unit/Selection/HostDefaultPicksTests.cs` | FR-016a | Built (9640338) |
| M33 | See everyone's picks update live | Democracy | 3 Ranked choice | L, M | GameNightPage | SignalR hub `/hubs/votes`: `RankedCounts(gameNightId, [{ gameId, count }])`, then the page reloads M07 | none: live updates are a screen behaviour | Selection · `Application/LiveVotes.cs` through the SharedKernel live-updates port | none | handles VotesChanged | none | `tests/Unit/Selection/PublishRankedCountsTests.cs` | FR-018 | Built |
| M34 | Organiser signs a member up, or sets their picks, for them (proxy), at any time | All | none · 3 Ranked choice | O | not on any page today: T201 puts it on `/organiser/build-tables` (the "Not seated yet" list and Voters by game) | PUT `/game-nights/{id}/registrations/{personId}`, PUT `/game-nights/{id}/ballots/{personId}` · org | `sign_up_for_member` (named 2026-12-10, NM-17; not built) | GameKnights.Api · `Screens/OrganiserOverrides.cs` over `IRegister`, `IRankOfferedGames` | none | RegistrationChanged, VotesChanged (channel Proxy) | Registration, Ballot (IsProxy) | `tests/E2E/AuditTrailCoverageTests.cs` | FR-006, FR-027 | Part: operations built; no page, no tool (T201), not in the journey list |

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
| M39 | Skip a series date, or put it back | All | none | O | `/organiser/series` · `Series.razor` · GN | POST `/series/{id}/skipped` `{ date, reason? }`, DELETE `/series/{id}/skipped/{date}` · org, 400 `not-a-series-date` | `skip_date`, `unskip_date` | GameNights · `IScheduleNights` | none | GameNightCancelled, GameNightOpened | GameNightSeries, GameNight | `tests/Unit/GameNights/WeeklyCycleTests.cs` | FR-010 | Built |
| M40 | Create a one-off night | All | none | O | `/organiser/nights/new` · `Pages/Organiser/OneOffNight.razor` · GN | POST `/game-nights` `{ date, startTime?, closingTime?, name?, venue?, capacity?, fitPhases? }` · org, 400 `date-in-past` | `create_one_off_night` | GameNights · `IScheduleNights` | Club defaults (club) | GameNightOpened | GameNight | `tests/E2E/SchedulingJourneyTests.cs` | FR-008 | Part: no selection mode or table limit on the night (T100, T145) |
| M41 | See each phase of a night: pending, open or closed, when, and its counts | Democracy (the phases shown are the mode's) | Phases: Host call, Voting | O | `/organiser/nights` · `Pages/Organiser/Nights.razor` · GN | GET `/night-control?night={id}` · 403 `organisers-only` | `get_night_control` | GameKnights.Api · `Screens/NightControlScreen.cs` (Selection `ISelectionQueries`, GameNights) | How each phase closes (mode, night snapshot) | none | Phase, GameNight | `tests/E2E/SchedulingJourneyTests.cs` | FR-009, FR-010 | Built; shows a Registration phase to remove (T197) |
| M42 | Close a phase now (the default way a phase ends); the next phase opens | Democracy | Phases | O | `/organiser/nights` · `Nights.razor` · GN | POST `/game-nights/{id}/phases/{kind}/close` · org, 409 `phase-closed`, 409 `tables-published`, 404 `phase-not-found` | `close_phase` | Selection · `IControlPhases` | none | PhaseClosed, PhaseOpened (actor) | Phase | `tests/Unit/Selection/PhaseTests.cs`, `tests/E2E/SchedulingJourneyTests.cs` | FR-009, FR-010 | Built |
| M43 | Open a phase that hasn't opened yet, now | Democracy | Phases | O | `/organiser/nights` · `Nights.razor` · GN | POST `…/phases/{kind}/open` · org, 409 `phase-not-pending` | `open_phase` | Selection · `IControlPhases` | none | PhaseOpened | Phase | `tests/Unit/Selection/PhaseTests.cs` | FR-010 | Built |
| M44 | Reopen a closed phase, until a time or until closed by hand; not after tables are published | Democracy | Phases | O | `/organiser/nights` · `Nights.razor` · GN | POST `…/phases/{kind}/reopen` `{ until? }` · org, 400 `reopen-in-past`, 409 `tables-published` | `reopen_phase` | Selection · `IControlPhases` | none | PhaseOpened | Phase | `tests/E2E/SchedulingJourneyTests.cs` | FR-010 | Built |
| M45 | Extend an open phase | Democracy | Phases | O | `/organiser/nights` · `Nights.razor` · GN | POST `…/phases/{kind}/extend` `{ until? }` · org, 400 `close-before-open` | `extend_phase` | Selection · `IControlPhases` | none | PhaseExtended | Phase | `tests/E2E/SchedulingJourneyTests.cs` | FR-010 | Built |
| M46 | Move a night to another date; the people signed up are told | All | none | O | `/organiser/nights` · `Nights.razor` · GN | POST `/game-nights/{id}/move` `{ date }` · org, 400 `date-in-past`, 409 `night-not-open` | `move_night` | GameNights · `IScheduleNights` | none | GameNightMoved | GameNight | `tests/Unit/GameNights/WeeklyCycleTests.cs`, `tests/Unit/Notifications/NightChangeNoticeTests.cs` | FR-010 | Built (d33bff2) |
| M47 | Cancel a night; the people signed up are told | All | none | O | `/organiser/nights` · `Nights.razor` · GN | POST `/game-nights/{id}/cancel` · org, 409 `night-not-open` | `cancel_night` (confirm) | GameNights · `IScheduleNights` | none | GameNightCancelled | GameNight.Status | as M46 | FR-010 | Built (d33bff2) |
| M48 | See and change the club's defaults | All | none | O | `/organiser/club` · `Pages/Organiser/ClubSettings.razor` · WEB | GET · PUT `/club/defaults` `{ clubName, venue, meetingDay, startTime, closingTime, tables, capacity?, phaseSchedule }` · org | `get_club_defaults`, `set_club_defaults` | Membership · `IChangeClubSettings` | every Club row of section 6 | ClubSettingsChanged | ClubSettings | `tests/E2E/SchedulingJourneyTests.cs` | FR-008, FR-036 | Part: `phaseSchedule` moves under Democracy (T102, T136); table limit default is 12, must be none (T202) |
| M49 | Choose the selection mode and its settings: the club's default, a series', a night's (until it opens) | All | Selection.Modes | O | sections of `/organiser/club` · `ClubSettings.razor` · WEB, `/organiser/series` · `Series.razor` · GN and `/organiser/nights/new` · `OneOffNight.razor` · GN; the Democracy section holds its phases, games per host, maximum ranks and the table building strategies offered with their default | GET `/selection/strategies` (every stage strategy by name, its settings and whether it is built); the mode travels in the club defaults, series and night bodies (fields in `contracts/http-api.md`, Selection mode) · org, 409 when the combination is not compatible | carried by `set_club_defaults`, `create_series`, `edit_series`, `create_one_off_night`; reading the strategies: `list_strategies` (named 2026-12-10, NM-17; built 2026-12-10 with `GET /selection/strategies`, no screen until T100) | Selection · Choose a selection mode (`ISelectionMode` registry; compatibility check) | Default selection mode (club → series → night) | SelectionModeChanged | SelectionMode | to write: `tests/Unit/Selection/SelectionModeTests.cs` (T100) | FR-039, FR-040 | Not built (T100) |
| M50 | Change an open night's venue, closing time, capacity limit or table limit | All | none | O | `/organiser/nights` · `Nights.razor` · GN | PUT `/game-nights/{id}/settings` · org | `change_night` (named 2026-12-10, NM-17; not built) | GameNights · Edit a game night | none | GameNightEdited | GameNight | to write: `tests/Unit/GameNights/WeeklyCycleTests.cs` (T144) | FR-008, FR-011 | Not built (T144) |
| M51 | Each series' next night opens by itself when it has no open night | All | none | App (minute worker) | none | none | none | GameNights · `IOpenNextNights`; `src/Hosts/GameKnights.Workers/MinuteWorker.cs` | Series recurrence, skipped dates (series) | GameNightOpened | GameNight | `tests/Unit/GameNights/WeeklyCycleTests.cs`, `tests/E2E/WorkersOnSqliteTests.cs` | FR-009 | Built |
| M52 | Each module snapshots the night's mode and settings when the night opens | All | all | App (handlers of GameNightOpened) | none | none | none | Selection (mode, stage settings, phases from its selection mode, NM-21); Seating (strategies offered, default, points, placement rule list) | every mode, strategy and night row of section 6 | handles GameNightOpened | settings snapshots | to write: `tests/Unit/GameNights/WeeklyCycleTests.cs` snapshot case (T069, T101) | FR-039, FR-040 | Not built (T101, T102) |
| M53 | A phase with a scheduled close closes within a minute; a phase closed by hand never closes by itself | Democracy | Phases | App (minute worker) | none | none | none | Selection · `IAdvanceDuePhases` | How each phase closes; up to 3 "closes soon" reminders, each with its own lead time and channels (mode; decided 2026-12-10, NM-13) | PhaseOpened, PhaseClosed, PhaseClosingSoon | Phase | `tests/Unit/Selection/PhaseTests.cs` | FR-009 | Built; one reminder fixed at 3 hours in code (T148, T220) |

### 4e. Table building and publishing (stage 4; not a phase)

| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M54 | See each offered game's points and its voters (Voters by game), under every strategy and before any is run | Democracy (needs ranked ballots; By hand shows the games with no points on other nights) | 4 Table building | O | `/organiser/build-tables` · `Pages/Organiser/BuildTables.razor` · SEAT | GET `/game-nights/{id}/seating/draft`; GET `/game-nights/{id}/seating/voters` · org (`GET /seating/current` is removed: 4i) | `get_build_tables` (takes the night) | Seating · `ISeatingQueries` (GamePoints view; ballots read from Selection by query) | Points per rank and for OK (club default, night) | none | Ballot (read), SeatingPlan | `tests/Unit/Seating/BuildTablesUseCaseTests.cs`, `tests/E2E/SeatingJourneyTests.cs` | FR-022, SC-005 | Built |
| M55 | Run a table building strategy (By hand, Borda or STV) and take its draft | Democracy offers all three, By hand the default | 4 Table building | O | BuildTables | POST `/game-nights/{id}/seating/build` `{ strategy, gamesToRun? }` · org; warnings returned (STV with 3 ranks or fewer; draws) | `choose_table_building_strategy` | Seating · `IArrangeSeating` (Build tables) through `ITableBuildingStrategy` | Strategies offered and default (mode, night snapshot); number of games (night); table limit (night); placement rule list (night) | TablesBuilt (strategy, rules applied, seed, actor) | SeatingPlan.Draft | `tests/Unit/Seating/TableBuildingTests.cs`, `tests/Unit/Seating/StvTableBuildingTests.cs`, `tests/Property/ScoringProperties.cs` | FR-019, FR-019a, FR-019b, FR-020, FR-021 | Built; offers every built strategy, not the night's (T108) |
| M56 | Choose the games that run by ticking them (By hand) | All | 4 Table building: By hand | O | BuildTables | PUT `/game-nights/{id}/seating/games-that-run` `{ offerIds }` · org, 409 `one-game-per-host`, 409 `table-limit` | `set_games_that_run` | Seating · `IArrangeSeating` | Table limit (night) | GamesThatRunSet (audited) | SeatingPlan.Draft | `tests/Unit/Seating/BuildTablesUseCaseTests.cs`, `tests/E2E/SeatingJourneyTests.cs` | FR-021 | Built |
| M57 | Keep a strategy's draft as a proposal, to compare with others | Democracy | 4 Table building | O | BuildTables | POST `/game-nights/{id}/seating/proposals` `{ strategy, gamesToRun? }` · org | `propose_tables` | Seating · `IArrangeSeating` | as M55 | TablesBuilt | Proposal | `tests/Unit/Seating/BuildTablesUseCaseTests.cs` | FR-019a, FR-041 | Built (1220743); analyses to compare with are T109 |
| M58 | Adopt a kept proposal as the draft | Democracy | 4 Table building | O | BuildTables | POST `/game-nights/{id}/seating/proposals/{pid}/adopt` · org | `adopt_tables_proposal` | Seating · `IArrangeSeating` (Adopt a draft) | none | audited | SeatingPlan.Draft | `tests/Unit/Seating/BuildTablesUseCaseTests.cs` | FR-041 | Built (1220743) |
| M59 | Set or change how many games run | All | 4 Table building | O | BuildTables | PUT `/game-nights/{id}/seating/games-to-run` `{ count }` · org; cleared, the strategy proposes participants ÷ average table size, rounded up | `set_games_to_run` | Seating · `IArrangeSeating` | Average table size (club); table limit (night) | audited | SeatingPlan.GamesToRun | `tests/Unit/Seating/BuildTablesUseCaseTests.cs` | FR-021, FR-022 | Built (1220743) |
| M60 | Customise the points per rank for this night | Democracy | 4 Table building | O | BuildTables | PUT `/game-nights/{id}/seating/points` `{ perRank: [3, 2, 1], ok: 0.5 }` · org | `set_night_points` | Seating · `IArrangeSeating` | Points per rank (club default) | audited | TableBuildingSettings (night) | `tests/Unit/Seating/BuildTablesUseCaseTests.cs` | FR-021a | Built (1220743) |
| M61 | Add a table for an offered game and its host, drop a table, or change a table's game | All | 4 Table building: By hand | O | BuildTables | POST `/game-nights/{id}/seating/tables`, DELETE `…/seating/tables/{tableNo}`, PUT `…/seating/tables/{tableNo}/game` · org, 409 `one-game-per-host`, 409 `table-limit` | `add_table`, `remove_table`, `swap_table_game` | Seating · `IArrangeSeating` | Table limit (night) | audited | SeatingPlan.Draft | `tests/Unit/Seating/SeatingPlanTests.cs` | FR-021, FR-023 | Built (1220743) |
| M62 | Seat, move or unseat a person, by drag and by buttons, seeing each placement rule's warning or hint; an organiser may override any rule | All | 4 Table building; placement rules | O | BuildTables (`MoveTo.razor` · SEAT) | PUT `/game-nights/{id}/seating/draft`, PUT `…/seating/draft/tables/{tableNo}` · org; never refused because of a rule; each seat comes back with its rule results | `seat_person` | Seating · `IArrangeSeating` (Override a seat); `IPlacementRules` | Placement rule list (night); each rule's settings | SeatChanged (naming any hard rule overridden) | SeatingPlan.Draft, Seat.OverriddenRules | `tests/Unit/Seating/SeatingPlanTests.cs`, `tests/Unit/Seating/PlacementOverrideTests.cs`, `tests/E2E/AuditTrailCoverageTests.cs` | FR-023, FR-027, FR-045, FR-045a | Built (21c2ecc) |
| M63 | **Removed** (decided 2026-12-09): the Save draft button and the `save_tables_draft` tool promised something that does not exist; every change to a draft is saved as it is made | All | 4 Table building | — | — | — | — | — | — | — | — | — | FR-024 | Built; to remove (T204) |
| M64 | Preview, then publish the tables; a later publish tells only the people whose seat changed | All | 4 Table building | O | BuildTables | POST `/game-nights/{id}/seating/publish` · org; warnings returned, never blocking: people not seated, tables below minimum, seats that break a hard rule | `publish_tables` | Seating · `IArrangeSeating` (Publish tables) | none | TablesPublished (changed personIds) | SeatingPlan.Published | `tests/Unit/Seating/SeatingPlanTests.cs`, `tests/E2E/SeatingJourneyTests.cs` | FR-024, FR-025 | Built |
| M65 | See where I am sitting, once published, first names, adding surname initials only for collisions (Q24) | All | 4 Table building | L, M | `/n/{Link}/nights/{NightId:guid}` · `GameNightPage.razor` · GN (`PublicTables.razor` · SEAT) | carried in M07; GET `/me/nights/{id}/table` · mem | `where_am_i_sitting` | Seating · `ISeatingQueries` | none | none | SeatingPlan.Published | `tests/E2E/SeatingJourneyTests.cs`, `tests/E2E/PrivacyTests.cs` | FR-026 | Built |
| M66 | Turn placement rules on or off and order them (the organiser's standing list) | All | Placement rules | O | `/organiser/placement-rules` · `Pages/Organiser/PlacementRules.razor` · SEAT | GET · PUT `/seating/placement-rules` `{ rules: [{ name, on }] }` · org | `get_placement_rules`, `set_placement_rules` | Seating · `IManagePlacementRules` | Placement rule list (organiser's standing list) | PlacementRulesChanged | PlacementRuleList | `tests/Unit/Seating/PlacementRuleTests.cs` | FR-043, FR-044 | Built (21c2ecc); decided 2026-12-10 (NM-16): renamed Policies, one shared page grouped by feature, only policies for configured things shown, club and night or series levels (T222) |
| M67 | Change a placement rule's settings (Newcomers off heavy games: the weight limit) | All | Placement rules | O | PlacementRules | PUT `/seating/placement-rules/{name}/settings` `{ weightLimit }` · org | `set_placement_rule_settings` | Seating · `IManagePlacementRules` | Weight limit 3.0 (rule) | PlacementRulesChanged | rule settings | `tests/Unit/Seating/PlacementRuleTests.cs` | FR-044, FR-046 | Built (21c2ecc) |
| M68 | Keep two people apart: add or remove a pair; only organisers ever see the pairs | All | Placement rules: Keep-apart pairs | O | PlacementRules | GET · POST `/seating/placement-rules/KeepApart/pairs` `{ personA, personB }`, DELETE `…/pairs/{pairId}` · org, 409 when it exists or names one person twice | `add_keep_apart_pair`, `remove_keep_apart_pair` | Seating · `IManagePlacementRules` | none | PlacementRulesChanged | KeepApartPair | `tests/Unit/Seating/PlacementRuleTests.cs`; to write: a privacy case that no one else reads a pair (T077) | FR-046 | Built (21c2ecc) |
| M69 | Mark or unmark a member as new, over the automatic flag | All | none (Membership's newcomer mark) | O | PlacementRules | PUT `/members/{personId}/new` `{ isNew }` (`null` returns to automatic) · org | `mark_newcomer` | Membership owns the mark (decided); as built it is set through Seating's `PlacementRulesApplication.cs`: moves in T152 | Newcomer nights (club) | NewcomerMarkChanged | Membership.NewcomerOverride | `tests/Unit/Seating/PlacementRuleTests.cs` | FR-022b | Part (T152) |
| M70 | Change one night's placement rules, or return the night to the standing list | All | Placement rules | O | PlacementRules (night chosen on the page) | GET · PUT · DELETE `/game-nights/{id}/seating/placement-rules` · org | `set_placement_rules`, `clear_night_placement_rules` | Seating · `IManagePlacementRules` | Placement rule list (night) | PlacementRulesChanged | NightPlacementRules | `tests/Unit/Seating/PlacementRuleTests.cs` | FR-043 | Built (21c2ecc) |
| M71 | A person counts as new for their first N game nights | All | none | App | flagged on BuildTables: the Not seated yet list, Voters by game and tables | carried in M54 | carried in `get_build_tables` | Membership · newcomer marks query | Newcomer nights, default 3 (club) | none | Membership.IsNew; counted from the nights signed up for until check-in exists | to write: `tests/Unit/Membership/NewcomerMarkTests.cs` (T152) | FR-022b | Part; organisers are not flagged, as built (decided 2026-12-10, NM-18) |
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
| M82 | See a member's settings | All | none | O | none (removed) | none (removed) | none (removed) | none | none | none | none | `tests/E2E/MembersBoardTests.cs` (no Settings link; the old route and operations answer 404) | FR-027a | Removed 2026-12-10 (NM-35, T243) |
| M83 | Change a member's display name for them | All | none | O | none (removed) | none (removed) | none (removed) | People · `IRenameMember` (no caller left) | none | none | Person.DisplayName | `tests/E2E/MembersBoardTests.cs` | FR-027a | Removed 2026-12-10 (NM-35, T243) |
| M84 | Change which emails a member gets, for them | All | none | O | none (removed) | none (removed) | none (removed) | Notifications · `ISetMemberEmails` (no caller left) | none | none | ChannelPreference | `tests/E2E/MembersBoardTests.cs` | FR-027a | Removed 2026-12-10 (NM-35, T243) |
| M85 | Read the audit trail, filtered by night, person, kind and dates | All | none | O | `/organiser/audit` · `Pages/Organiser/Audit.razor` · MEM | GET `/audit?night=&person=&kind=&from=&to=&page=&pageSize=` · 403 `organisers-only`, 400 `dates-invalid` | `get_audit_log` | Membership · audit trail query | none | handles every auditable event | AuditEntry | `tests/E2E/AuditJourneyTests.cs`, `tests/E2E/AuditTrailCoverageTests.cs` | FR-031, SC-006 | Built |
| M86 | Open the one-time setup link, become the first organiser and enter the club's details | All | none | first organiser | `/setup/{token}` (page address); the first-run page `Pages/Setup/FirstRun.razor` · WEB is not built | GET `/setup/{token}` · refusals redirect to `/notice/already-set-up`, `/notice/club-name-required` | none: there is no account yet | Membership · `ISetUpTheClub` | Club name (club; from configuration as built) | RoleChanged, ClubSettingsChanged | Membership, ClubSettings | `tests/E2E/FirstRunTests.cs` | FR-035, FR-036 | Part: no club details in the flow (T086) |

### 4g. System admin area

R02 phone/desktop design is approved: named add/remove confirmation, atomic last-admin guard and immediate self-removal access revocation (T263). Other changed admin candidate layouts remain pending individually.


Decided: the area is separate from the organiser screens and holds Theme, Email setup, Import,
Export and Backup; Theme and Email setup move into it. Decided 2026-12-10: only system admins use
it (NM-1); the area and the moves of Theme and Email setup are slice 1 (NM-2), and so are Import,
Export and Backup, with restore and the scheduled backup worker, so end-to-end test scenarios can be
run (decided 2026-12-10, NM-26; how often backups run and how long they are kept is a setting the
system admin chooses on the Backups page, S60; SSBG's values are weekly on Tuesday, kept 30 days;
whether those are also the product default is open); its
pages are `/admin/theme`, `/admin/email`, `/admin/people`, `/admin/import`, `/admin/export` and
`/admin/backups`, with an "Admin" link in the header seen only
by system admins; the new tools are `import_club_history`, `export_club_data`, `list_backups`,
`take_backup` and `restore_backup`, with API operations named to match (NM-3); Export is one JSON
file in the shape of the club import file, a restore is confirmed by typing the club's name and
takes a backup first, and backups are kept in blob storage, taken by a scheduled worker (NM-4).
Decided 2026-12-10 (NM-24): a "System admins" page at `/admin/people` names or removes system
admins, picked from the club's members who have an account; a caller who is not a system admin is
refused 403 `not-system-admin`; there is always at least one system admin. The new pages (System
admins, Import, Export, Backups) are built only once Martin has approved their designs.
Decided 2026-12-09 for Import: it shows a preview first and takes a file of up to
20 MB; it never changes club settings; imported people are name-only members, never accounts. The built operations and tools keep their paths and names.

| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M87 | Choose the club's theme | All | none | S | `/admin/theme` · `Pages/Admin/Theme.razor` · WEB | GET `/club/themes`, PUT `/club/theme` `{ theme }` (`neutral` or `ssbg`) · system admins only, 403 `not-system-admin` | `get_club_themes`, `set_club_theme` | Membership · `IChangeClubSettings` | Theme (club) | ClubSettingsChanged | ClubSettings.Theme | `tests/E2E/ThemeJourneyTests.cs`, `tests/E2E/AdminBoardsTests.cs`, `tests/Unit/Membership/ClubThemeContrastTests.cs` | FR-038, FR-051 | Built at `/admin/theme` to board 25 (T192); the contrast check on the page is removed, the automated contrast test stays (decided 2026-12-10, NM-6; T214) |
| M88 | See the club's email setup | All | none | S | `/admin/email` · `Pages/Admin/EmailSetup.razor` · NOT | GET `/club/email` · system admins only, 403 `not-system-admin` | `get_email_setup` | Notifications · `IEmailSetup` | Email setup (club) | none | EmailSetup | `tests/Unit/Notifications/EmailSetupTests.cs` | FR-051a | Built at `/admin/email` to board 26 (T192) |
| M89 | Set the club's mail account and switch email on or off | All | none | S | as M88 | PUT `/club/email` `{ on, host, port, from, userName?, password?, useSsl }` · 400 `email-port`, `email-from`, `email-incomplete`, `email-host` | `set_email_setup` (confirm; never takes the password) | Notifications · `IEmailSetup` | none | EmailSetupChanged (never with the password) | EmailSetup (password encrypted) | `tests/Unit/Notifications/EmailSetupTests.cs` | FR-051a | Built |
| M90 | Send a test email to myself | All | none | S | as M88 | POST `/club/email/test` · 400 `email-off`, `no-email` | `send_test_email` | Notifications · `IEmailSetup` | none | none | none | `tests/Unit/Notifications/EmailSetupTests.cs` | FR-051a | Built |
| M91 | Import the club's history from the club import file | All | none | S | `/admin/import` · `Pages/Admin/Import.razor` · MEM | POST `/api/import?dryRun=` (the file as JSON; a dry run is the "Check what will be imported" step), GET `/api/import/last` · system admin, organiser or not (NM-38 answered 2026-12-11), 403 `not-system-admin` | `import_club_data` (dry run unless `confirm`), `get_last_club_import` | one "Import club history" use case, the same one `Build.ps1` and the seed use; composed over People, GameNights and Seating | none | the events of the use cases it calls; no email is sent for an imported night | Person, GameNight, SeatingPlan.Published | `tests/E2E/ImportJourneyTests.cs`, `tests/E2E/ImportRealFileJourneyTests.cs`, `tests/E2E/ClubImportTests.cs` | FR-052 | Built to board 27 (T193) |
| M92 | Export the whole club's data | All | none | S | `/admin/export` · `Pages/Admin/Export.razor` · MEM | GET `/api/admin/export` (what the file holds), GET `/api/admin/export/club.json` (the file) · system admin, organiser or not (NM-38 answered 2026-12-11), 403 `not-system-admin` | `export_club_data` | one JSON file in the shape of the club import file (NM-4); composed over every module | none | each download audited | every module's data | `tests/E2E/ExportJourneyTests.cs` | FR-053 | Built to board 28 (T194) |
| M93 | See the backups, take one now, restore one; choose how often backups run and how long they are kept (S60) | All | none | S | `/admin/backups` | `ListBackups`, `TakeBackup`, `RestoreBackup`, `GetBackupSchedule`, `SetBackupSchedule` (`/api/admin/backups`, `/api/admin/backups/{id}/restore`, `/api/admin/backups/schedule`) | `list_backups`, `take_backup`, `restore_backup`, `get_backup_schedule`, `set_backup_schedule` | a restore is confirmed by typing the club's name and takes a backup first; a scheduled worker takes backups (NM-4; T213) | none | audited | blobs in the `backups` container | `ManageBackupsTests`, `BackupTests`, `BackupsJourneyTests` | FR-054 | Built 2026-12-10 (T195, T213); schedule and retention are S60, daily and kept 30 days until a system admin chooses |
| M105 | Name or remove a system admin, picked from the club's members who have an account; at least one always remains | All | none | S | `/admin/people` "System admins" · `Pages/Admin/SystemAdmins.razor` · MEM | GET `/api/admin/system-admins`, PUT and DELETE `/api/admin/system-admins/{personId}` · 403 `not-system-admin`, 400 `system-admin-needs-account`, 409 `system-admins-last` | `list_system_admins`, `add_system_admin`, `remove_system_admin` | Membership · system admin role | none | SystemAdminChanged (audited) | Membership.IsSystemAdmin | `tests/Unit/Membership/ManageSystemAdminsTests.cs`, `tests/Unit/Membership/SystemAdminTests.cs`, `tests/E2E/SystemAdminAreaTests.cs` | FR-054a | Built to board 30 (T227) |
| M94 | **Not a moment** (decided 2026-12-09): the BGG token is asked for at deploy and kept in Key Vault (`Bgg--Token`); nobody enters it in the app | All | none | the person who deploys | none | none | none | Library · `src/Library/Reference/Bgg/` reads it from configuration | BGG token (deployment) | none | Key Vault | `tests/Integration/BggAdapterTests.cs` | FR-036 (corrected) | Built; T087 is void |

### 4h. Messages (account and eligible name-only browser delivery)

| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M95 | Email at each phase: "nominations open", "voting open", "voting closes soon" (scheduled close only) | Democracy | Phases | App → M | the email links to the club link opened on the night (M07) | none | none | Notifications · handlers in `Application/NotificationsApplication.cs` | Email on (club); email per kind (member) | handles PhaseOpened, PhaseClosingSoon | Message | `tests/Unit/Notifications/MessageRulesTests.cs` | FR-028 | Built; the three kinds are fixed in Notifications, not declared by Democracy's strategies (T124) |
| M96 | Email for every mode: "tables published", "your seat changed", "night cancelled", "night moved", "role changed" | All | none | App → M | the email links to the night (M07) | none | none | Notifications · as M95, `Application/RoleChangeMessages.cs` | as M95 | handles TablesPublished, SeatChanged, GameNightCancelled, GameNightMoved, RoleChanged | Message | `tests/Unit/Notifications/MessageRulesTests.cs`, `tests/Unit/Notifications/NightChangeNoticeTests.cs`, `tests/Unit/Notifications/RoleChangeMessageTests.cs` | FR-028, FR-042 | Built |

### 4i. Additional journey moments and invariants

Source: `private/spec-check/triage.md`, decided by Martin on 2026-12-09. New moments first, then
what existing rows gain or lose.

**New moments**

| # | Moment | Mode | Stage | Who | Page | API | Tool | Module · use case | Settings read (level) | Events | Data | Tests | FR | State |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| M97 | Sign out; the top bar shows my name | All | none | M, O | top bar of every page · `Shared/MainLayout.razor` · WEB | POST `/auth/sign-out` (page address; `src/Hosts/GameKnights.Api/Auth/SignInEndpoints.cs`) | none: a tool call carries its own token and has no browser session to end | GameKnights.Api · sign-in endpoints | none | none | the sign-in cookie | to write: `tests/E2E/PublicPagesTests.cs` (T198) | FR-005 | Built, untested |
| M98 | A person who is signed in but is not a member is told to open the club's link, which they get from an organiser | All | none | signed in, not a member | `/` · `Pages/Home.razor` · WEB | GET `/me` · 403 `members-only` | none: not a member, so no tool answers | Membership · `IMembershipQueries` | none | none | none | to write: `tests/E2E/PublicPagesTests.cs` (T198) | FR-005, FR-038b | Built, untested |
| M99 | "Welcome, you've joined the club." after joining | All | none | L, M | `/` · `Pages/Home.razor` · WEB | carried by the join (M02, M04) | none: a screen message | Membership · `IJoinTheClub` | none | MemberJoined | none | `tests/E2E/JoinAndMergeJourneyTests.cs` | FR-005 | Built |
| M100 | Install the site on a phone as an app | All | none | anyone | the web app manifest linked from `App.razor` · WEB | none | none: a browser feature | none | Club name, theme (club) | none | none | to write: `tests/E2E/PublicPagesTests.cs` checks the manifest answers (T198) | design: App experience | Built, untested |
| M101 | Change a table's minimum and maximum players (tables need not be full) | All | 4 Table building | O | BuildTables | PUT `/game-nights/{id}/seating/draft/tables/{tableNo}` `{ minPlayers, maxPlayers }` · org; a maximum below the people already seated is refused | `set_table_players` (named 2026-12-10, NM-17; built 2026-12-10: keeps the host, calls the same operation as `set_table`) | Seating · `IArrangeSeating` | none | audited | SeatingPlan.Draft | `tests/Unit/Seating/SeatingPlanTests.cs` (`A_tables_maximum_cannot_drop_below_the_people_already_seated`) | FR-023 | Part: no screen control (T208) |
| M102 | After publishing, see by name everyone who was told, so the rest can be told in WhatsApp | All | 4 Table building | O | BuildTables | carried in the answer to POST `/game-nights/{id}/seating/publish` | carried in `publish_tables` | Seating · `IArrangeSeating`; Notifications | none | TablesPublished | Message | `tests/E2E/SeatingJourneyTests.cs` | FR-025, FR-029 | Built |
| M103 | After moving or cancelling a night, get a text to paste into WhatsApp (name-only members get no email) | All | none | O | `/organiser/nights` · `Nights.razor` · GN | carried in the answers to POST `/game-nights/{id}/move` and `/cancel` | carried in `move_night`, `cancel_night` | GameNights · `IScheduleNights` (`Application/Scheduling.cs`) | Club link (club) | GameNightMoved, GameNightCancelled | none | `tests/Unit/Notifications/NightChangeNoticeTests.cs`, `tests/E2E/SchedulingJourneyTests.cs` | FR-029, FR-010 | Built |
| M104 | Cached BGG details are refreshed in the background once they are 7 days old; a game not on BGG (no BGG id) is skipped (FR-012d, T232) | All | none | App | none | none | none | Library · `IFindAGame` through the one throttled BGG worker | none | GameUpdated | Game | `tests/Unit/Games/GameDetailsTests.cs` | FR-013 | Built |
| M106 | See and change a series' or a night's policies: inherit the club's until changed, turn policies on or off and change their settings (order freezes on opening; explicit organiser night changes allowed, Q01); a night freezes its policies when it opens, and an organiser can still change them (decided by Martin 2026-12-10) (decided 2026-12-10, board 18) | All | Policies | O | P14 (scope: club, series or night) | GET · PUT `/series/{id}/policies`, GET · PUT `/game-nights/{id}/policies` · org | `get_policies`, `set_policies` (scope club, series or night) | Seating · `IManagePlacementRules` | Policy list (club, series, night) | PlacementRulesChanged | series and night policy lists (fields not named) | `tests/Unit/Seating/PlacementRuleTests.cs` (inheritance) | FR-044, FR-044a | Not built (T222) |
| M107 | A host turns table teach on or off for their own table (decided 2026-12-10) | All | Host call | host | P03 ("Host games") | PUT `/game-nights/{id}/nominations/{nid}/table-teach` · mem | `set_table_teach` | not decided | Table teach (club policy) | not decided | not decided | `tests/Unit/Seating/PlacementRuleTests.cs` (the host's override wins for their table only) | FR-046a | Built (T221) |
| M108 | A signed-in member not yet linked to a name-only member opens a night for the first time: "Are you one of these people?" (the club's name-only members, never an account) or "None of these, I'm new"; a pick merges that name-only member into the account by M79's rules and organisers get a notice; either choice ends the step for good and they land on the night as "You"; a signed-in member never sees the "Join the club" name step (decided 2026-12-10) | All | none | M, O | `/n/{Link}/nights/{NightId:guid}` · `GameNightPage.razor` · GN (no board yet; decided 2026-12-11, replacing "a simple list": a short card over the night page with a name search, zero to five relevant suggestions (Q13), a confirm on pick and never the full list; a member whose account is already linked never sees it; as built UX-0003, a bottom sheet on a phone) | GET and POST `/me/claim-name` `{ personId \| none }` · mem; GET `/members/claims`, DELETE `/members/{id}/claim-notice` · org | `claim_name`, `list_name_claims`, `dismiss_name_claim` | People · `IMergePeople` | Notifications: dashboard line until dismissed, email to each organiser (can be turned off) | NameClaimed (audited, the member as actor) | Person, every module's person ids | `tests/E2E/ClaimNameJourneyTests.cs`, `tests/E2E/McpJourneyTests.cs`, `tests/Integration/MergeUndoTests.cs`, `tests/Unit/People/ClaimNameTests.cs` | FR-006a | Built (T234) |
| M109 | An organiser undoes a member's self-merge (decided 2026-12-10) | All | none | O | "Undo merge" on that person's row in Members (board 10) | POST `/members/{id}/undo-merge` · org | `undo_member_merge` | People · `IMergePeople` | none | NameClaimUndone (audited) | every module's person ids; a MergeRecord in each module (full undo: both people come back whole, clashing entries kept, nothing lost; decided by Martin 2026-12-11, "Take recommendations") | `tests/E2E/ClaimNameJourneyTests.cs`, `tests/E2E/McpJourneyTests.cs`, `tests/Integration/MergeUndoTests.cs`, `tests/Unit/People/ClaimNameTests.cs` | FR-006a | Built (T234) |
| M119 | An organiser sees each self-merge as a line on the Dashboard until dismissed, and dismisses it (decided by Martin 2026-12-11, "Take recommendations") | All | none | O | P09 `/organiser` Dashboard (board 8) | GET `/members/claims`, DELETE `/members/{id}/claim-notice` · org | `list_name_claims`, `dismiss_name_claim` | People | none | none | the claim notice (`ClaimNoticeDismissed` on the Account) | `tests/E2E/ClaimNameJourneyTests.cs`, `tests/E2E/McpJourneyTests.cs` | FR-006a | Built (T234) |
| M110 | Set/clear own optional BGG username; required Slice1 capability, not a participation requirement (Q11) | All | none | M | P32 `/me`, board22/R06 | GET/PUT `/api/me/account` | `get_my_account`, `set_my_account` | People; Library consumes BggUsernameChanged | No page-load BGG calls | BggUsernameChanged | Person.BggUsername | T237/T267; owner/privacy/refresh tests | FR-007 | Existing account operation; amended acceptance still to verify |
| M111 | A member or organiser sees past nights, each with its published tables (game, host, players), and searches them by game or person (board 20, approved 2026-12-10) | All | none | M, O | P33 `/past-nights` (decided 2026-12-11; board 20 v2) | GET `/past-nights?q=&year=&page=` · mem | not confirmed (the list); `get_past_night` for one night (M121) | composed screen (T175) | none | none | GameNights' past nights, Seating's final tables | to write (T235) | spec Session 2026-12-09 (history) | Not built (T235; release 1, after this slice) |
| M113 | Test data only (decided by Martin 2026-12-10): seeding a test site from the scenario pre-links each scenario person listed in `private/test-accounts.json` (Key Vault on a deployed test site) by email, or links at once an entry that gives the Auth0 `sub`; on first Auth0 sign-in a verified email links the tester to that person with the listed role and stores the sub, which the link then follows; an unverified email or an unlisted person is never linked; never a real club's accounts | All | none | App (test seeding) | none: test seeding only, with no screen | none: test seeding only, no operation | none: test seeding only, no tool | People · sign-in link; the scenario seed | the test accounts file (private; Key Vault) | not decided | the person/account link's Auth0 subject | to write (T239) | FR-038d | Not built (T239) |
| M112 | Browse the club's Collection, built from members' BGG collections (read by each member's BGG username) and hosts' games not on BGG; each game shows who owns it; on a phone its filters are in a sheet and it also filters by players, playing time and teaching (board S4, T312) (board 21, approved 2026-12-10; owners not yet on the board, needs a board update) | All | none | not decided | P34 (not routed, NM-31) | not confirmed | not confirmed | Library | none | none | Library | to write (T236) | spec Session 2026-12-09 (the library) | Built 2026-12-10 (T236): `/collection`, `GET /api/collection`, `get_collection`; members only; filters in memory; linked under Nights in the header (Me menu on a phone) for members (NM-38 answered 2026-12-11) |
| M114 | A member sees their own BGG "want to play" list, read from BGG by their username (decided 2026-12-10) | All | none | M | P32 `/me` ("My want to play" on board 22 v2, approved 2026-12-10) | not confirmed | not confirmed | Library (as built; design.md agrees since 2026-12-10) | none | not decided | Want to play | `tests/E2E/CollectionJourneyTests.cs` | none | Built 2026-12-10 (T240): `GET /api/me/want-to-play`, `get_my_want_to_play`; stored in Library |
| M115 | When hosting, a host sees for each game how many members want to play it on BGG, and which members; members with no BGG username are not counted (decided 2026-12-10) | All | none | H | P03 (board 7 v2, approved 2026-12-10) | not confirmed | not confirmed | Library (as built; design.md agrees since 2026-12-10) | none | not decided | Want to play | `tests/E2E/CollectionJourneyTests.cs` | FR-012c | Built 2026-12-10 (T241): on `SearchGamesAsync` and `search_games` |
| M116 | A member sets or clears their optional Board Game Arena username on My account, for planning online games (decided 2026-12-10; board 22 v2, approved 2026-12-10) | All | none | M | P32 `/me` | not confirmed | not confirmed | not decided | none | not decided | Person.BgaUsername | to write (T242) | none (NM-36: the field alone) | Not built (T242) |
| M117 | An organiser edits the public welcome page's text (markdown) and its links in Club settings (decided 2026-12-10, FR-001e; decided by Martin 2026-12-10, "accept recommendations") | All | none | O | P15 `/organiser/club` | `GET · PUT /api/club/welcome` (`GetWelcomeAsync`, `SaveWelcomeAsync`) | `get_welcome_content`, `set_welcome_content` | Membership · `IChangeClubSettings` | none | none | WelcomeContent | `tests/Unit/Membership/WelcomeContentTests.cs`; `tests/E2E/WelcomeTests.cs` | FR-001e | Built (T246) |
| M118 | An organiser sets or clears the club's optional "Cost" (shown on the public welcome page as a fact, for example "Free") and "Map link" in Club settings (Decided by Martin 2026-12-11, "Take recommendations") | All | none | O | P15 `/organiser/club` | GET · PUT `/club/defaults` (optional `cost`, `mapLink`; `GET /club/look` returns them for the welcome page) | `get_club_defaults`, `set_club_defaults` (optional `cost`, `mapLink`) | Membership | none | not decided | ClubSettings.Cost, ClubSettings.MapLink | `tests/Unit/Membership/WelcomeContentTests.cs`; `tests/E2E/WelcomeTests.cs` | FR-001e | Built (T247): as built through `GET · PUT /api/club/welcome` and `get_welcome_content` / `set_welcome_content` (`Cost`, `MapLink`, migration `WelcomeCostAndMapLink`), not `/club/defaults` |
| M120 | A member sees their sign-in read-only on My account ("Signed in with Google as {name or email}") and sees and changes their notifications email, where emails go; it defaults to the email from sign-in; with none, no emails, and the page says so (decided by Martin 2026-12-11; Q05/Q06 require pending replacement confirmation and organiser status-only visibility) | All | none | M | P32 `/me` (board 22 v3 approved 2026-12-11) | GET `/me` (gains the sign-in and the notifications email with its state); PUT `/me/notifications-email` `{ email }` · mem; required by Q05, POST `/me/notifications-email/confirm` `{ token }` | `who_am_i` (gains the same fields), `set_notifications_email`; Q05 requires `confirm_notifications_email` and resend/clear states | People | Notifications reads only the notifications email | NotificationsEmailChanged; NotificationsEmailConfirmed (required Q05) | Person.NotificationsEmail, Person.NotificationsEmailConfirmed, separate from the SignInIdentity | to write (T251) | FR-027b | Separate notifications email implemented (T251); provider/subject contract delivery and deployed acceptance must be checked separately; NM-39(a)/(b) closed Q05/Q06; revised states await visual approval/implementation |
| M121 | A member or organiser opens a past night, read only: date with its year, venue and time, a summary, the published tables (each player count includes the host once), the games offered marked ran or no table, who came, previous and next (decided 2026-12-11; boards 33 and 33b approved) | All | none | M, O | P35 `/past-nights/{date}` | GET `/past-nights/{date}` · mem | `get_past_night` | composed screen (T175) | none | none | GameNights' past nights, Seating's final tables | to write (T235) | spec Session 2026-12-11 (past nights) | Not built (T235) |
| M122 | A member sees the club's stats and their own, by year or all time; stored and recomputed on change, never computed on read (decided 2026-12-11; boards 34 and 34b approved) | All | none | M | P36 `/stats` | GET `/stats/club?year=`, GET `/stats/me?year=` · mem | `get_club_stats`, `get_my_stats` | not decided | none | consumes TablesPublished, night imported, merge and undo, GameNightCancelled | the stored stats per year and all time | to write (T249) | spec Session 2026-12-11 (stats) | Not built (T249) |
| M124 | A member sees their own My collection stats, by year or all time: Bring next, played from their collection, in demand, and on their shelf never played here; only to that member (decided 2026-12-11; boards 34 and 34b approved) | All | none | M | P36 `/stats`, My collection tab | GET `/stats/my-collection?year=` · mem | `get_my_collection_stats` | not decided | none | as M122, plus the BGG collection and want-to-play lists read again | the stored My collection stats per member, per year and all time | to write (T253) | spec Q&A "Stats: a My collection tab" | Not built (T253) |
| M123 | Anyone with the club link reads how a night works, and a newcomer sees First steps, both built from the extension points and the night's snapshot (decided 2026-12-11; boards 35 to 36b awaiting approval) | All | none | All | P03 (First steps card), P37 `/n/{link}/nights/{nightId}/how` (Q18; visual approval pending), `/how-it-works` | GET `/nights/{id}/guide`, GET `/club/guide` | `get_night_guide`, `get_club_guide` | Selection (each strategy's guidance, T118) | none | none | none (built from the snapshot) | to write (T250) | spec Session 2026-12-11 (newcomers) | Not built (T250; design-blocked) |
| M125 | An organiser previews every built table building method on Build tables (name, How it works sentence, draft, or why the ballots don't allow it) and may adopt any the ballots allow, offered or not, with the UI label "Use this seating"; previewing changes nothing; Clear and undo apply to the draft (decided 2026-12-11; boards 16 and 16b NEW, approved 2026-12-11) | Democracy | none | O | P15 Build tables, method strip | POST `/game-nights/{id}/seating/proposals`, POST `…/proposals/{pid}/adopt`, GET `…/proposals/{pid}/analyses` · org | `propose_tables`, `adopt_tables_proposal` | Seating (each strategy's description, T118) | TablesBuilt; a switch audited on adopt | none | proposals | to write (T254) | spec Q&A "Can the organiser see table building methods the night does not offer?" | Not built (T254; design approved 2026-12-11) |
| M138 | An organiser builds tables in one workspace, phone first: swaps a table's game, sets a table's teaching and tutorial link, seats people from "Who wants this", and lists and restores earlier builds from History (decided 2026-12-14; boards 16 v3 and 16b v3 approved) | Democracy | none | O | P13 Build tables, card actions and History | swap via `swap_table_game`'s endpoint, PUT `…/seating/draft`, PUT `…/nominations/{nid}/table-teach`, PUT `…/nominations/{nid}/tutorial`, GET `…/seating/builds`, POST `…/seating/builds/{bid}/restore` · org | `swap_table_game`, `seat_person`, `set_table_teach`, `set_tutorial_link`, `restore_tables_build` | Seating (TablesBuild) | TablesBuilt; restore audited | none | ParityTests M138 | to write (T280) | spec Q&A "What is the Build tables page?"; NM-42 | Not built (T280; design approved 2026-12-14) |

**What existing rows gain (decided features)**

| Row | Gains | Task |
|---|---|---|
| M04 | Earlier same-verified-email joining is superseded by FR-027b (approved 2026-12-11): provider and subject identify the account, never email; FR-038d is the explicit test-only prelink exception | T251: remaining automatic email-join code is a delivery gap; not established complete by the notifications-email UI |
| M04 | The Auth0 sign-in page takes the club's colours and logo | Implemented; deployed acceptance and T198 evidence remain separate |
| M07 | The night's page shows how many are coming, against the capacity limit where one is set and alone where there is none ("{n} coming", no bar; decided 2026-12-10) | built |
| M07 | Board 1 as decided 2026-12-10 (FR-055c): layout C's header; one phase pill per phase with its close date and time or "until an organiser closes it"; the club link with a Copy button in the footer; the games search beside the people search; published tables on the board 4 page, linked once published; no "Game nights" list above the night; the help note at the end; one hero line per state (voting closed, tables published, cancelled or moved). `get_night` already carries the phases and tables | T233 |
| M06 | Every scheduled night is listed, tagged "Open now" or "Next night", with its phase, close time and "you're hosting"; an unopened night opens the night's page with "Not open yet — opens {when}" and no actions; `list_upcoming_nights` returns the same fields (FR-055d, decided 2026-12-10)| T230 |
| M10, M11 | The account page is `/me`; Your emails moves to `/me/emails` (API `GET · PUT /me/emails`; tools unchanged), then becomes Notifications at `/me/notifications`, with `/me/emails` redirecting there (decided 2026-12-10, "accept recommendations"); the MCP page is `/me/ai-assistant`, reached only from inside `/me` (decided 2026-12-10) | T218 |
| M66, M70 | The club's Policies page shows the groups that apply (Keep apart always; Newcomers when NewcomerNights is 1 or more; Teaching when any series uses a teaching choice; any policy that is on); "Manage pairs (n)" expands in place; "Save policies" and "Cancel" on the shared save bar (FR-055f), pairs save at once; night policies move to `GET · PUT /game-nights/{id}/policies` (M106) and freeze when the night opens, an organiser can still change them (FR-044a, decided 2026-12-10) | T222 |
| M17 | A host can raise a game's maximum players when its expansions allow more. The range defaults to BGG's and is the host's to set: a range outside BGG's is not refused | T205 |
| M19, M20 | A host can change the teaching choice and the tutorial link after voting closes (the host journey's "Prepare players") | T205 |
| M28, M29 | Each filter choice shows how many games have it | built |
| M30 | A person with an account has a padlock beside their name, to show why their entry cannot be changed through the link. A themed icon, not an emoji | T210 |
| M34 | An organiser can sign someone up past the capacity limit, and at any time | built |
| M35 | The dashboard shows where each phase stands and three counts: people signed up, games offered, people who have picked | built; the label "Registered" is reworded in T197 |
| M38, M39, M43 | Kept as decided: a series has a last night and can be ended; a skipped date can be put back, with its night and sign-ups; a phase can be opened early by hand | built |
| M55 | When a draft is already adopted, running a strategy again keeps the new run as a proposal to compare; only a first build is adopted at once | T208 |
| M57 | The last 6 drafts are kept (S38) | built |
| M62 | Seating a person who has not signed up signs them up in the same step (latecomers) | T208 |
| M65 | The published tables name each table's host | built |
| M79 | On a merge the account's own sign-up, picks and seat win; what was dropped from the name-only member is recorded in the audit trail | T210 |
| M85, M96 | Kept as decided: organisers read the audit trail; a role change by someone else is emailed | built |
| M89 | Email setup has "Use a secure connection (TLS)" and "Remove the saved password" | built |
| M91 | Import shows a preview first and takes a file of up to 20 MB | with T193 |
| M96 | The "tables published" and "your seat changed" emails carry the game's tutorial link | built |
| M71, S37 | Newcomers off heavy games blocks a game at the weight limit and above ("no 3.0+"), not only above it | built; wording corrected in the spec |
| Deployment | Docker runs the containers on Linux, macOS and CI (Windows stays WSL only). Log Analytics and Application Insights stay, with no names in telemetry | built |

**What existing rows lose (decided not to exist)**

| Row | Loses | Task |
|---|---|---|
| M04, M08 | The Suspended membership state and its `suspended` notice: nothing can set it | T207 |
| M04 | A new account whose name is taken is never given a name made from their email: they are asked for a name that is free (FR-001a) | T210 |
| M06, M07, M23, M24, M27 | The club link operations with no night in the address (`GET /n/{link}`, `POST /n/{link}/registrations`, `DELETE /n/{link}/registrations/{personId}`, `GET · PUT /n/{link}/ballots/{personId}`): one club link, every night named. The `/n/{link}/nights/{nightId}/…` operations stay | T204 |
| M13, M54 | The "current night" addresses `GET /host-call` and `GET /seating/current`: with several series there is no single current night. The `/host-call` page itself goes to the current night's page (T231, T230) | T204 |
| M16 | A host's first nomination is no longer marked preferred by itself, and the mark no longer passes on when it is withdrawn: the host chooses | T205 |
| M25 | A ballot with no ranked game is no longer refused | T205 |
| M35 | The "Club look" section on the dashboard: Theme is in the System admin area | T204 (the link), T192 |
| M40 | The one-off night switch "Fit the phases around this date" (`fitPhases`): a night follows its mode's schedule like any other | T204 |
| M44 | Reopening a phase no longer sends the "open" email again | T209 |
| M48 | "Usual night" and "Starts" on the club defaults (S04; restored without built-in values, Martin, 2026-12-10, overriding T206), the built-in Monday, 19:00, 23:00, Europe/London and 15 minutes, and the copy of the club link with its Copy button (the link's one home is Members, M75) | T206 |
| M48, M52 | `ScoringMethod`, "Seating approach" (`AllocatorWithReview`) and "Allocator" (`Manual`) as club settings and extension points: By hand is the table building strategy | T207 |
| M63 | The row itself: Save draft and `save_tables_draft` | T204 |
| M74 | When and how each person signed up, on the print page: paper is for running the night; the audit trail has it | T204 |
| M86 | The club's name set at deploy (`Club__Name`): it is entered in the app at first run | T086 |
| M88 to M90 | Email sent from deployment configuration when the app has no setup: in development only | T209 |
| M91 | "Also apply the file's club settings" on Import; imported people as accounts (the Sheet seed makes `…@example.test` accounts today) | T209, T193 |
| Deployment | Storage for "club images" and the site's right to write blobs (the backups container stays); SQL Server as a second database engine and its baseline-migration logic | T211 |

**Counts**: 104 rows, 102 live moments (M63 is removed; M94 is kept only as a record): 11 getting in, 11 host call,
12 voting, 19 nights and phases, 20 table building, 12 members and the club, 8 system admin (M94 is
kept as a record that the token is the deployment's), 2 messages, 8 added on 2026-12-09. Democracy's own rows are M12 to M26, M28, M29, M32, M33 and M95; the phase rows (M41 to M45, M53) show whatever phases the night's mode has; the rest are for every mode.

### 4j. Planned journey contracts

These moments extend the parity inventory; no code registration is claimed yet. Existing M110/M120/M123 and schedule/policy/admin/export moments retain their IDs with the current required semantics. Phone layouts refer to the same operation, not duplicate use cases.

| Moment | Actor / owner | Screen / candidate | API / MCP | Requirement / task |
|---|---|---|---|---|
| M126 | Organiser / Notifications | Message audience and content preview, P38 `/organiser/messages`, R04 | POST `/api/organiser/messages/preview`; `preview_organiser_message` | FR-028a / T262 |
| M127 | Organiser / Notifications | Explicit reviewed Send, P38/R04 | POST `/api/organiser/messages`; `send_organiser_message` | FR-028a / T262 |
| M128 | Organiser / Notifications | Delivery report, P38/R04 | GET `/api/organiser/messages/{id}`; `get_organiser_message` | FR-028a / T262 |
| M129 | Current eligible attendee / Notifications | Enable this browser and per-kind preferences, P07/night/R05 | `/api/n/{link}/notifications/*`; account equivalents. Device permission/keys have explicit MCP exemption; account preference tools retained | FR-056a / T260 |
| M130 | Current device/owner / Notifications + host composition | Disable subscription/sign-out, R05/navigation | Current-browser revocation plus existing sign-out; account `list_my_notification_devices`, `revoke_my_notification_device`; browser sign-out device-only exemption | FR-055e/056a / T260 |
| M131 | Owner/token holder / People | Confirm pending destination, P32/R06 | POST `/api/me/notifications-email/confirm`; `confirm_notifications_email` | FR-027c / T261 |
| M132 | Owner / People | Resend pending confirmation, P32/R06 | POST `/api/me/notifications-email/resend`; `resend_notifications_email_confirmation` | FR-027c / T261 |
| M133 | System admin / host safe read | P39 `/admin/sign-in`, R16 | GET `/api/admin/sign-in/readiness`; `get_sign_in_readiness` | FR-050a / T266 |
| M134 | Account / authorised registration read | Existing P30 assistant page, R17 | GET `/api/me/assistant-tools`; `list_my_assistant_tools` | FR-050a / T266 |
| M135 | Organiser / Seating | Existing policy pages R09 | Existing scoped policy APIs and `get_policies`/`set_policies` carry target-four settings | FR-046b / T268 (later release, not slice 1) |
| M136 | System admin / presentation | Existing Theme page R14, unsaved current-page preview | No shared write until existing Save; unsaved browser preview has presentation-only exemption | FR-051b / T266 |
| M137 | System admin / Membership recovery | Existing Backup R11 maintenance/admin readiness/status | Existing restore APIs/tools amended; new GET `/api/admin/backups/restores/{restoreId}` and `get_restore_status`; maintenance rendering has operational-display exemption | FR-054b / T264 |

P38 and P39 are proposed new page targets, not implemented routes. Their whole journeys stay approval-gated. Add the moments to the parity test in the implementation commit together with their actual owners/contracts; do not edit parity tests merely to make this documentation pass.

## 5. Pages

Every page uses the shared layout (`src/Hosts/GameKnights.Web/Shared/MainLayout.razor`) and the
theme roles in `src/Hosts/GameKnights.Web/wwwroot/app.css`, follows the design canvas, and carries a
plain-language help block (`tests/Architecture/HelpTests.cs` fails when one is missing). No page is built or added until Martin has approved its design (AGENTS.md).

**The menu as built** (`MainLayout.razor`): the club's name and mark link to `/`. An organiser gets
a row of links: Dashboard, Nights, Build tables, Members, Audit trail, Club settings, Email. A
signed-in member who is not an organiser gets one link, "Dashboard" (to `/organiser`, which they
cannot open: decided 2026-12-09 that it goes, T203). Everyone signed in gets their name and "Sign out"; everyone else gets
"Sign in". **Decided changes**: Email leaves the organiser menu for the System admin area (T192);
an "Admin" link in the header, seen only by system admins, leads to the System admin area (decided
2026-12-10, NM-3). **The navigation is rebuilt** (decided 2026-12-10, NM-10, NM-11): it follows the
design canvas and serves members, organisers and system admins (organisers and system admins may
also be members who take part), as one menu or several. It is not designed yet; a new design must
be approved by Martin before any of it is built (T217). **Approved later on 2026-12-10: layout C**
(`docs/design-canvas/shared/Navigation.dc.html`; docs/archive/design.md, Information architecture), the menu
to build:

- Header: the club's name and mark (to `/`); **Nights** (to `/n/{link}`; for a signed-in member
  the app resolves the one club's current link, nothing stored on the account, FR-055a, T228); **Organise** (organisers only, to `/organiser`); **Admin**
  (system admins only); the person's name as a **Me** menu: My account, Sign out. Not signed in:
  Sign in.
- Organise side menu (in `/organiser/*`): Dashboard, Nights and series, Build tables, Members,
  Policies, Club settings, Audit trail.
- Admin side menu (in `/admin/*`): Theme, Email, Import, Export, Backups, System admins.
- Phone: bottom tabs Nights, Organise (organisers only), Me; Admin is a row under Me for system
  admins.
- The current night first (FR-055b): the club link, Home for a person whose club link is known, and
  Nights show the one active night's page directly, or the nights list when two or more are active.
  Active: from the Host call opening until the night has happened; with none active, the nights
  list with the next scheduled night at the top and a line saying when it opens.
- Organise and Admin items are hidden, not disabled, for people without the role. The Admin
  header link's target page (an `/admin` landing, or the first side-menu page) is open. Correction (2026-12-10): it was never
decided that "Use with your AI assistant" goes in a member's menu. It is in no menu: it is shown
only on the person's own admin page, which has an MCP page telling them how to use it (P30, T218).
As built it is a tile on the home page.

**Design boards** (decided 2026-12-10, NM-20): the design canvas is exported into [docs/design-canvas](../../design-canvas/README.md) with
each board's approval status (T224). Each page row below names its board in "Design board"; the menus follow
[navigation layout C](../../design-canvas/shared/Navigation.dc.html), and the later decisions listed in that README override the boards. A page with no board is not built until Martin approves its design (AGENTS.md).

**On a phone** (as built, `app.css`): one breakpoint at `max-width: 40rem`; below it the content is
one column and the tables of people and games stack. Attendee pages are designed phone-first (the
participant's and host's main device is the phone); Build tables is designed for a laptop and
stays usable on a phone because every drag has a button ("Move to table…"). Game details that show
on hover on a laptop show on focus and from a tap on a phone (FR-013). A print stylesheet leaves
out the top bar and buttons. Forms saved by a button (P12, P14, P15, P20, P21, P29 and the Me pages)
use the shared save bar of [board S1](../../design-canvas/shared/SaveBar.dc.html) (FR-055f, T307) in
place of their own Save buttons. Long lists (Nights and series, P10 and P12; the Audit trail; Collection; Past nights) use the shared compact list of [board S2](../../design-canvas/shared/CompactList.dc.html) (FR-055g, T309). On a phone the Dashboard, Admin pages and Stats follow [board S3](../../design-canvas/shared/OrganiserPhone.dc.html) (FR-055h, T310); its Build tables frame is not approved. On a phone Collection (P34) and Edit picks (P04) put their filters in a sheet ([board S4](../../design-canvas/shared/FilterSheet.dc.html), FR-018a, T312).

| # | Route | Component · project | Who may open it | In the menu | Not in the menu: reached from | On a phone | Moments | Design board |
|---|---|---|---|---|---|---|---|---|
| P01 | `/` | `Pages/Home.razor` · WEB | anyone; shows the public welcome, or "Your pages" tiles when signed in or remembered; for a person whose club link is known, goes to the current night (FR-055b, T230) | the club's name in the top bar | | one column of tiles | M01, M03, M09, M117 | the public welcome: [board 23](../../design-canvas/game-nights/core/Welcome.dc.html), phone [board 23b](../../design-canvas/game-nights/core/WelcomePhone.dc.html), approved 2026-12-10 ("23 - approved (each of the links needs configured. maybe we can save markdown and links?"); its text and links come from the configured welcome content (FR-001e, NM-37), the drawn links standing in for them; its [TBD]s are open (NM-38). Signed in: [board 6](../../design-canvas/game-nights/core/Home.dc.html), approved 2026-12-10, with its "Your pages" section replaced by [board 6b](../../design-canvas/game-nights/core/Home.dc.html)'s fuller one, approved 2026-12-10 (NM-30, answered); board 6b's [TBD]s are open (NM-32). Decided 2026-12-10 ("accept recommendations"): an Admin section shows to system admins; no Notifications tile; statuses simplified (none on Policies or Audit trail; "Your picks" only while voting is open), the Members tile keeping "· n new" |
| P02 | `/n/{Link}`| `Pages/OpenLink/GameNightPage.razor` · GN | anyone with the club link | header "Nights" (layout C; phone: Nights tab), for a signed-in member the app resolves the club's link (T228); every scheduled night listed, tagged "Open now" and "Next night", with phase, close time and "you're hosting"; "Join the club" first only to a browser with no name (FR-055d); shown when two or more nights are active, or none (then the next scheduled night at the top with when it opens), else the one active night (FR-055b, T230) | the link shared in WhatsApp; the cookie from `/` | phone-first; nights as a list; each open night's card has "I'm coming" ([board 17c](../../design-canvas/game-nights/core/NightsListComing.dc.html), T313); "Join the club" is one name field ([board 17d](../../design-canvas/game-nights/core/JoinName.dc.html), T314) | M02, M03, M06 | [board 17](../../design-canvas/game-nights/core/NightsList.dc.html), approved 2026-12-10 (the one active night shows [board 1](../../design-canvas/game-nights/core/NightPage.dc.html)) |
| P03 | `/n/{Link}/nights/{NightId:guid}` (also `/n/{Link}?night=`) | `GameNightPage.razor` · GN | anyone with the club link | no; header "Nights" opens it directly when it is the one active night (FR-055b) | P02; the club link, Home with a known club link, and Nights when it is the one active night (T230); links in emails and the WhatsApp reminder | phone-first, laid out as board 1c (approved 2026-12-16, T305): I'm coming in the hero; on a phone a Games / Who's coming switch, games first, compact game rows with 1st/2nd/3rd, filters in a sheet, one-line people rows that expand; on desktop games and people side by side | M07, M24, M27, M28, M30, M65, M107 | [board 1](../../design-canvas/game-nights/core/NightPage.dc.html) with layout C's header (decided 2026-12-10, FR-055c, T233), laid out as [board 1c](../../design-canvas/game-nights/core/NightPageLayout.dc.html) (approved 2026-12-16, T305); published tables [board 4](../../design-canvas/game-nights/core/Tables.dc.html), their own page linked from the night once published; Planned Q44/R24 amendment: existing night response and `get_night` include optional attendance-gated `estimatedTableSize`, same applicable snapshot configuration/privacy; T267 |
| P04 | `/n/{Link}/nights/{NightId:guid}/picks/{PersonId:guid}` | `Pages/OpenLink/PicksPage.razor` · GN, with `EditPicks.razor` and `TeachAnswers.razor` · RC | anyone with the club link, for a name-only person; the member themself when signed in | no | P03 "Pick your games" | phone-first; 1st, 2nd, 3rd, OK and Not for me are buttons; reorder by buttons; filters behind "Filters · n" and a sheet (board S4, T312) | M23, M25, M26, M29 | [board 2](../../design-canvas/selection/participant-choice/ranked-choice/EditPicks.html); phone [board 3](../../design-canvas/selection/participant-choice/ranked-choice/EditPicks.html); both approved 2026-12-10 |
| P05 | `/n/{Link}/nights/{NightId:guid}/host` | as built `Pages/LinkHostCall.razor` · OHC; goes to the night's page (P03) by T231, where "Host games" opens `NominateGames.razor` · HP in place (FR-012c) | anyone with the club link, for a name-only person | no | P03 "Host games" | phone-first | M12 to M20 | [board 1](../../design-canvas/game-nights/core/NightPage.dc.html) with [board 7](../../design-canvas/selection/game-offering/host-picks/Nominate.dc.html) in place (FR-012c); board 7 approved 2026-12-10: games as the shared game card with full information, no expansions listed (FR-012c) |
| P06 | `/host-call` | as built `Pages/HostCall.razor` · OHC; goes to the current night's page (P03) by T231 (current night first, T230), where "Host games" opens `NominateGames.razor` · HP in place (decided 2026-12-10, FR-012c) | member | no | home tile "Nominate games", as built | phone-first | M12 to M21 | [board 1](../../design-canvas/game-nights/core/NightPage.dc.html) with [board 7](../../design-canvas/selection/game-offering/host-picks/Nominate.dc.html) in place (FR-012c); board 7 approved 2026-12-10: games as the shared game card with full information, no expansions listed (FR-012c) |
| P07 | `/me/notifications` (decided 2026-12-10; `/me/emails` and `/me/channels` redirect there) | `Pages/Me/Channels.razor` · NOT | member | no | inside `/me` (decided 2026-12-10); as built a home tile | one column of switches | M11 | [board 19](../../design-canvas/notifications/core/Notifications.html), Notifications, approved 2026-12-10 ("All approved"); it replaces [board 5](../../design-canvas/notifications/core/Notifications.html) (not approved). The route is `/me/notifications`, and `/me/emails` redirects there (decided by Martin 2026-12-10, "accept recommendations"); its [TBD]s are open (NM-32) |
| P08 | `/me/ai-assistant` | `Pages/Me/AiAssistant.razor` · WEB | member; shown locked with "Login required" to others | no (decided 2026-12-10: in no menu and on no tile; it becomes the MCP page of the person's own account page, P30, T218) | as built a home tile, which goes; then only from the person's own account page | one column | M10 | No board — needs a design approved by Martin before building (going: P30) |
| P09 | `/organiser` | `Pages/Organiser/Dashboard.razor` · WEB | organiser | Organise side menu: Dashboard (header "Organise" opens it) | | one column, the current night's next action (Build tables, Close voting or Publish) and the reminder's Copy button first, the rest below (board S3, T310). No "Club look" section (decided 2026-12-09) | M35 | [board 8](../../design-canvas/game-nights/core/Dashboard.html), approved 2026-12-10 |
| P10 | `/organiser/nights` | `Pages/Organiser/Nights.razor` · GN | organiser | Organise side menu: Nights and series | | phase rows stack; every action is a button | M41 to M47, M50, M72 | [board 14](../../design-canvas/game-nights/core/NightControl.dc.html); phone [board 15](../../design-canvas/game-nights/core/NightControlPhone.dc.html); both approved 2026-12-10 |
| P11 | `/organiser/nights/new` | `Pages/Organiser/OneOffNight.razor` · GN | organiser | no | P10 "Add a one-off night" | form in one column | M40, M49 | [board 13](../../design-canvas/game-nights/core/OneOffNight.dc.html), approved 2026-12-10 |
| P12 | `/organiser/series` | `Pages/Organiser/Series.razor` · GN, with `PhaseScheduleEditor.razor` | organiser | no | P10 and P15 | form in one column | M36 to M39, M49 | [board 12](../../design-canvas/game-nights/core/Series.dc.html), approved 2026-12-10 |
| P13 | `/organiser/build-tables` | `Pages/Organiser/BuildTables.razor` · SEAT, with `MoveTo.razor` | organiser | Organise side menu: Build tables | | phone first: board 16c (approved 2026-12-16, T311): top bar with Tools and Publish, status line, one-line tables, docked tray with best places, ranked "Seat at…", Undo after each move; three columns on a desktop | M34, M54 to M64, M73, M125, M138 | [board 16 v3](../../design-canvas/seating/core/BuildTables.dc.html) and phone [16c](../../design-canvas/seating/core/BuildTablesPhone.dc.html) (approved 2026-12-16; supersedes phone [16b v3](../../design-canvas/seating/core/BuildTablesPhone.dc.html)), one workspace, approved 2026-12-14 (replaces board 16, approved 2026-12-10); its tables view is reused for the published tables (board 4, FR-026) |
| P14 | `/organiser/placement-rules` | `Pages/Organiser/PlacementRules.razor` · SEAT | organiser | Organise side menu: Policies (decided 2026-12-10) | P13 and P15 (proposed by the IA review: Build tables and Series; open); series and night policies by scope (decided 2026-12-10) | list; reorder by buttons; "Save policies" and "Cancel" on the shared save bar (board S1) | M66 to M70, M106 | [board 18](../../design-canvas/seating/core/Policies.html), approved 2026-12-10 |
| P15 | `/organiser/club` | `Pages/Organiser/ClubSettings.razor` · WEB | organiser | Organise side menu: Club settings | | form in one column; Up and Down to order policies; the welcome page's text and links (M117) (decided by Martin 2026-12-10, "accept recommendations") | M48, M49, M117 | [board 11](../../design-canvas/game-nights/core/ClubDefaults.dc.html), approved 2026-12-10 |
| P16 | `/organiser/members` | `Pages/Organiser/Members.razor` · MEM | organiser | Organise side menu: Members | | search first; phone tabs (Name-only first) with row actions in a sheet, 25 a page; desktop both lists side by side, 50 a page (board 10b) | M75 to M81 | [board 10](../../design-canvas/membership/core/Members.dc.html), approved 2026-12-10, laid out as [board 10b](../../design-canvas/membership/core/MembersLayout.dc.html), approved 2026-12-16 (T306) |
| P17 | none (was `/organiser/members/{PersonId:guid}/settings`) | removed | nobody | no | none | none | M82 to M84 (removed) | Withdrawn 2026-12-10 (NM-35): an organiser cannot open or change another member's settings; removed (T243); Members has no Settings link |
| P18 | `/organiser/audit` | `Pages/Organiser/Audit.razor` · MEM | organiser | Organise side menu: Audit trail | | entries stack | M85 | [board 24](../../design-canvas/membership/core/AuditTrail.dc.html), approved 2026-12-10 ("all approved"); its [TBD]s are open (NM-38) |
| P19 | `/organiser/nights/{NightId:guid}/print` | `Pages/Organiser/PrintNight.razor` · SEAT | organiser | no | P10 and P13 "On paper" | prints | M74 | No board — needs a design approved by Martin before building |
| P20 | `/admin/theme` (built 2026-12-10, T192) | `Pages/Admin/Theme.razor` · WEB | system admin only (NM-1; built) | Admin side menu: Theme (layout C) | the "Admin" link in the header (system admins only); as built P09 "Club look", which is removed (4i) | one column; the Admin side menu is an "Admin page" selector (board S3) | M87 | [board 25](../../design-canvas/hosts/core/AdminTheme.dc.html), approved 2026-12-10 ("all approved"); its [TBD]s are open (NM-38) |
| P21 | `/admin/email` (built 2026-12-10, T192) | `Pages/Admin/EmailSetup.razor` · NOT | system admin only (NM-1; built) | Admin side menu: Email (layout C) | the "Admin" link in the header (system admins only) | form in one column; Admin page selector (board S3) | M88 to M90 | [board 26](../../design-canvas/notifications/core/AdminEmail.dc.html), approved 2026-12-10 ("all approved"); its [TBD]s are open (NM-38) |
| P22 | `/notice/{Code}` | `Pages/Notice.razor` · WEB | anyone | no | redirects from `/join/{link}`, `/setup/{token}` and sign-in | centred page | M08 | No board — needs a design approved by Martin before building |
| P23 | `/not-found`, `/{*path:nonfile}` | `Pages/NotFound.razor` · WEB | anyone | no | any address with nothing there (404) | centred page | M08 | No board — needs a design approved by Martin before building |
| P24 | `/error` | `Pages/Error.razor` · WEB | anyone | no | a failure on the server | centred page | M08 | No board — needs a design approved by Martin before building |
| P25 | `/organiser/seating` | `Pages/Organiser/Seating.razor` · SEAT | organiser | no | old links only: it redirects to P13 | redirects | none | [board 9](../../design-canvas/seating/core/BuildTables.dc.html), approved 2026-12-10, replaced by board 16, accepted 2026-12-10 ("accept recommendations") (redirects) |
| P26 | Retired 2026-12-15: "Sign in first" (no route of its own) | `Routes.razor` · WEB | anyone not signed in who opens a page that needs an account | no | any member or organiser page | none: Martin decided 2026-12-15 that the person goes straight to `/sign-in` and back | M08 | No page; nothing to design |
| P27 | `/admin/import` (built 2026-12-10, T193) | `Pages/Admin/Import.razor` · MEM | system admin, organiser or not (NM-38 answered 2026-12-11) | Admin side menu: Import | the System admin area | as board 27; Admin page selector (board S3) | M91 | [board 27](../../design-canvas/membership/core/AdminImport.dc.html), approved 2026-12-10 ("all approved") (the anonymised scenario only); its [TBD]s are open (NM-38) |
| P28 | `/admin/export` (built 2026-12-10, T194) | `Pages/Admin/Export.razor` · MEM | system admin, organiser or not (NM-38 answered 2026-12-11) | Admin side menu: Export | the System admin area | as board 28; Admin page selector (board S3) | M92 | [board 28](../../design-canvas/membership/core/AdminExport.dc.html), approved 2026-12-10 ("all approved"); its [TBD]s are open (NM-38) |
| P29 | `/admin/backups` (decided 2026-12-10; built 2026-12-10, T195) | `Pages/Admin/Backups.razor` · MEM | system admin | Admin side menu: Backups | the System admin area | as board 29; Admin page selector (board S3) | M93 | [board 29](../../design-canvas/membership/core/AdminBackups.dc.html), approved 2026-12-10 ("all approved"); its [TBD]s are open (NM-38) |
| P31 | `/admin/people` "System admins" (built 2026-12-10, T227) | `Pages/Admin/SystemAdmins.razor` · MEM | system admin | Admin side menu: System admins | the System admin area | as board 30; Admin page selector (board S3) | M105 | [board 30](../../design-canvas/membership/core/AdminSystemAdmins.html), approved 2026-12-10 ("all approved"); its [TBD]s are open (NM-38) |
| P30 | The MCP page of the person's own account page (decided 2026-12-10) | `/me/ai-assistant` (today's P08 route) | member | no (layout C: in no menu, on no tile) | a link inside the person's own account page (Me menu: My account); the account page is `/me` (decided 2026-12-10) | as board 31 | M10 | [board 31](../../design-canvas/hosts/core/AiAssistant.dc.html), approved 2026-12-10 ("all approved"); its [TBD]s are open (NM-38) |
| P32 | `/me`, My account (decided 2026-12-10; slice 1) | not named | member | Me menu: My account (layout C) | | one column | M10, M11, M110, M116, M120 | [board 22](../../design-canvas/hosts/core/MyAccount.dc.html), approved 2026-12-10 ("All approved"); [board 22 v3](../../design-canvas/hosts/core/MyAccount.dc.html), approved 2026-12-11; NM-39(a)/(b) closed Q05/Q06; revised states await visual approval/implementation, shows the sign-in read-only and the notifications email (M120, FR-027b): name, email, optional BGG username, links to Notifications (P07) and the MCP page (P30). Settings are the member's own; an organiser cannot open another member's (NM-35). Which emails a member gets is set on Notifications (P07, board 19), linked from here. Board 22 v2, approved 2026-12-10 ("all approved"), adds the BGA username (M116, NM-36) and "My want to play" (M114). Q11: optional own BGG username support is required Slice1 capability; own want-to-play is later and requires one |
| P33 | `/past-nights`, Past nights, club night history (route decided 2026-12-11; release 1, after this slice, spec Session 2026-12-09) | not named | members and organisers | under Nights in the menu (decided by Martin 2026-12-10, "accept recommendations"); a header link on desktop and in the Me menu on a phone (Decided by Martin 2026-12-11, "Take recommendations") | not decided (NM-31) | one column | M111 | [board 20](../../design-canvas/game-nights/core/PastNights.dc.html), approved 2026-12-10 ("All approved"); its [TBD]s are open (NM-32); revised by [board 20 v2](../../design-canvas/game-nights/core/PastNights.dc.html), approved 2026-12-11 (search, year filter, compact rows; every date shows its year) |
| P35 | `/past-nights/{date}`, a past night, read only (decided 2026-12-11) | not named | members and organisers | a row on Past nights (P33); previous and next links | | as board 33; tables stacked on a phone (33b) | M121 | [board 33](../../design-canvas/game-nights/core/PastNight.dc.html), phone [33b](../../design-canvas/game-nights/core/PastNightPhone.dc.html), approved 2026-12-11 |
| P36 | `/stats` (decided 2026-12-11) | not named | members | a header link on desktop; under Me on a phone | | Club and Me tabs, year filter; a My collection tab (approved 2026-12-11); only the active tab is drawn, its first panel open and the rest collapsed (board S3, T310) | M122, M124 | [board 34](../../design-canvas/stats/core/Stats.dc.html), phone [34b](../../design-canvas/stats/core/StatsPhone.dc.html), approved 2026-12-11 |
| P37 | How this night works; `/how-it-works` for the club default (decided 2026-12-11; night guide `/n/{link}/nights/{nightId}/how`, Q18; visual approval pending) | not named | anyone with the club link | the night page and First steps | | as board 36 | M123 | [board 36](../design-canvas/HowItWorks.dc.html), phone [36b](../design-canvas/HowItWorksPhone.dc.html), awaiting approval (redrawn 2026-12-11) |
| P34 | `/collection`, the club library (Decided by Martin 2026-12-11, "Take recommendations"; release 2, spec Session 2026-12-09; built 2026-12-10, T236) | not named | signed-in members only | under Nights in the menu (Decided by Martin 2026-12-11, "Take recommendations") | not decided | one column; filters behind "Filters · n" and a sheet (board S4, T312) | M112 | [board 21](../../design-canvas/library/core/Collection.dc.html), approved 2026-12-10 ("All approved"); v2, with each game's owners and want-to-play counts, approved 2026-12-10 ("all approved"); its [TBD]s are open (NM-32) |

Page addresses with no component: `/sign-in`, `/join/{link}`, `/setup/{token}`, `/attend/remember`,
`/attend/forget`, `/auth/sign-out`, `/mcp` (see `contracts/http-api.md`).

**Pages that do not exist and are not planned**: a separate registration page (signing up is
picking, P04); an "offer to host" page; `/t/{tables}` (the tables are on P03); a first-run page
(T086, when built: `Pages/Setup/FirstRun.razor` · WEB). The System admin area's pages are P20, P21
and P27 to P29 (decided 2026-12-10); no page is built until Martin has approved its design.

**Counts**: 30 pages (26 as built: 25 routes with a component and "Sign in first", retired 2026-12-15 for a redirect to `/sign-in`; P27 to P30 added 2026-12-10): 8 for attendees and
members, 13 for organisers (two of them move to the System admin area), 5 that end a journey or
redirect. Added 2026-12-10 and not built (P27 to P30): the three later System admin pages and the
MCP page. Added 2026-12-10 with their approved boards and not built (P32 to P34): My account
(`/me`, slice 1), Past nights (release 1, after this slice) and Collection (release 2).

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
| S01 | Club name | club | none: entered at first run (decided 2026-12-09: never set at deploy) | Membership | from configuration `Club:Name` and `Club__Name` in `infra/` (T086) |
| S02 | Default venue | club → series → night | none | Membership; GameNights for a series and night | built |
| S03 | Time zone | club | none: asked at first run | Membership | Europe/London built in (T206) |
| S04 | Day, start time, closing time | series; night | none: entered for each series and each one-off night. Not a club setting (decided 2026-12-09: a club can have a Monday night and a Thursday night). The club defaults again hold an optional "Usual night" and "Starts", the starting values for a new series or one-off night (Martin, 2026-12-10, overriding T206) | GameNights | club defaults hold "Usual night", "Starts" and a closing time, with Monday, 19:00 and 23:00 built in (T206) |
| S05 | Capacity limit (people) | club → series → night | none: nobody is refused | Membership; GameNights | built ("attendee limit" on the screens) |
| S06 | Table limit (caps the games that run, never the players at a table) | club → series → night | none | Membership; GameNights | default 12 as built; not on a series or night (T202, T145) |
| S07 | Average table size | club | 4 | Membership | built |
| S08 | Teach allowance, minutes (a gentle hint only; added only when the host is "Willing to teach") | club | none: asked at first run and may be left empty, when no allowance is added (decided 2026-12-10, NM-23; 15 is SSBG's value, not a product default) | Membership | 15 built in (T206) |
| S09 | Newcomer nights | club | 3 | Membership | T152 |
| S10 | Theme | club | neutral | Membership | built |
| S11 | Club link (its version; reset only) | club | version 1 | Membership | built |
| S12 | BGG token | deployment (not a club setting; decided 2026-12-09) | none: asked for at deploy | Key Vault `Bgg--Token` | built |
| S13 | Email setup: on, server, port, from, user name, password (which can be removed), "Use a secure connection (TLS)" | club | off; port 587; secure connection on | Notifications | built; sends from deployment configuration when nothing is set up, outside development too (T209) |
| S14 | Default selection mode | club → series → night | Democracy | Selection | Membership `ClubSettings.SelectionMode`; no series or night choice (T100) |

### 6b. Democracy (mode) and its stage strategies (Selection unless said)

| # | Setting | Level | Default | Owner | As built |
|---|---|---|---|---|---|
| S15 | How Host call closes | mode → series → night | by hand; or scheduled (a weekday and time on a series, a date and time on a one-off night) | Selection | club and series `phaseSchedule` in Membership and GameNights (T102) |
| S16 | How Voting closes | mode → series → night | by hand; or scheduled | Selection | as S15 |
| S17 | "Closes soon" reminders (scheduled closes only): up to 3, each with its own lead time and its channels, browser notification, email or both (decided 2026-12-10, NM-13) | mode | settings, never fixed in code (decided 2026-12-09); default lead times 12 hours, 5 hours and 1 hour before the close (decided 2026-12-10, NM-25); Q02 defaults every reminder to Email+Browser, respecting preferences; browser notifications are slice 1 | Selection | one reminder, 3 hours fixed in `SelectionApplication.cs` (T148, T220) |
| S18 | Host selection: Open host call, strategy id `open-host-call` (as built Volunteer; renamed at every layer 2026-12-10, NM-27, T219) · games each host may run | strategy | 1; the preferred game wins a tie between a host's own nominations | Selection | built as a rule |
| S19 | Game offering: Host picks · games per host | strategy | 3 | Selection | Membership `ClubSettings` (T136) |
| S20 | Host picks · time limit to pick | strategy | none in Democracy | Selection | not applicable until Sortition |
| S21 | Host picks · duplicate nominations allowed | strategy | yes | Selection | built as a rule |
| S22 | Host picks · teaching choice of a new nomination | strategy (per nomination) | "Watch a video" | Selection | built |
| S23 | Participant choice: Ranked choice · maximum ranks | strategy | 3 | Selection | Membership `ClubSettings` (T136) |
| S24 | Ranked choice · minimum ranks | strategy | none: a person may sign up with no picks (decided 2026-12-09; it was 1) | Selection | a ballot with no ranked game is refused (T205) |
| S25 | Ranked choice · OK and no marks | strategy | shown; on a night that starts as STV the no mark is hidden, OK shows (decided 2026-12-14) | Selection | Currently: always shown (T142) |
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
| S34 | Placement rules · which are on, and their order (the standing list) | organiser's standing list | Keep-apart pairs, Newcomers off heavy games, Newcomers at teaching tables: on, in that order. Players who need a teach at teaching tables ("table teach"): on or off by default as the club's policy sets it, and each host may override it for their table (decided 2026-12-10, NM-14; T221). Renamed Policies, club and night or series levels (NM-16; T222) | Seating | built |
| S35 | Placement rules for one night | night | the standing list when the night opens | Seating | built |
| S36 | Keep-apart pairs · the pairs | rule data | none | Seating | built |
| S37 | Newcomers off heavy games · weight limit | rule | BGG weight 3.0; a game at the limit or above is blocked ("no 3.0+") unless the newcomer ranked it; a game with no weight (a game not on BGG given none) is not blocked, and Build tables hints that it has no weight (FR-012d, T232) | Seating | built (blocks at the limit) |
| S38 | Drafts kept to compare | fixed | the last 6 (decided 2026-12-09); every run stays in the audit trail | Seating | built (`Domain/SeatingPlan.cs`) |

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
| S50 | Display name (unique in the club; 1 to 40 characters) | member | as typed or from sign-in | People | the member (an organiser no longer, NM-35) |
| S51 | Email "nominations open" | member | on | Notifications | the member (M11), on Notifications (an organiser no longer, NM-35) |
| S52 | Email "voting open" | member | on | Notifications | as S51 |
| S53 | "Voting closes soon" (email and browser notifications, both slice 1, NM-13, NM-25) | member | on | Notifications | as S51 |
| S54 | Email "tables published" | member | on | Notifications | as S51 |
| S55 | Email "your seat changed" | member | on | Notifications | as S51 |
| S56 | Email "night cancelled", "night moved" | member | on | Notifications | as S51 |
| S57 | Email "role changed" | member | on | Notifications | as S51 |
| S58 | Newcomer mark | member | automatic (S09) | Membership | an organiser marks or unmarks (M69) |
| S59 | Remembered name on this device | device | none | the `club_link` cookie | the person (M03) |
| S60 | How often backups run and how long they are kept (decided 2026-12-10, NM-26) | club | Q04: Weekly Tuesday03:00 club-local, keep30days; frequency/day/local time/retention configurable | not named | a system admin on the Backups page (M93) |

Not settings in slice 1: "Volunteer as Table Host" (Sortition's Raffle, feature 002); the Maybe
answer (after slice 1); the standing open table (feature 002); a member's sign-in and email
address (theirs, never changed for them).

Not settings (decided 2026-12-09, removed from the code by T207): `ScoringMethod`, "Seating
approach" and "Allocator" on the club. Auto-publish is later, not slice 1.

**Counts**: 58 settings: 13 club (S01 to S14 without S12, which is the deployment's), 13 Democracy,
11 table building and placement rules, 11 series and night, 10 member.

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
- `contracts/club-import.md` was unchanged on 2026-12-09 (it belongs to M91); see below for 2026-12-10.

Brought in line with the answers of 2026-12-10 (section 9): http-api.md and mcp-tools.md name the
System admin area's pages, its system-admin-only access and its tools (`import_club_history`,
`export_club_data`, `list_backups`, `take_backup`, `restore_backup`), and the five organiser tools
of NM-17; club-import.md names `/admin/import`, `import_club_history` and Export's use of its
shape; domain-events.md records the "closes soon" reminders, the host's sign-up from a nomination,
the system admin role, Policies and Unpublish tables as later. data-model.md gains a dated note.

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
    HostSelection/OpenHostCall/     + .Razor (HostCall, LinkHostCall); as built Volunteer/ (T219)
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

The current decision index is [reconciliation.md](reconciliation.md#decisions-still-needed-from-martin).
Answered questions below are retained for provenance, not reopened by stale dependency cells.
Board approval does not itself decide an embedded TBD, and source defaults are not product approval.

One line each. Until answered, the cells that name them stay as they are and their tasks are
blocked. NM-1 to NM-27 were answered by Martin on 2026-12-10 (NM-25 and NM-26 in part: the
default channels of the reminders, and whether SSBG's backup schedule is also the product default,
are still open).

| # | Question | Answer | Blocks |
|---|---|---|---|
| NM-1 | System admin area: who may use it, the owner only or every organiser? | Answered 2026-12-10: the owner only (whoever ran first run, plus people they name); a new system admin role (T212). | — |
| NM-2 | System admin area: are the area, Import, Export and Backup slice 1, or later? | Answered 2026-12-10: the area and the moves of Theme and Email setup are slice 1; Import, Export and Backup were first put in a later slice, then moved into slice 1 (NM-26). | — |
| NM-3 | System admin area: addresses, where it is linked from, names of operations and tools. | Answered 2026-12-10: `/admin/theme`, `/admin/email`, `/admin/import`, `/admin/export`, `/admin/backups`; an "Admin" link in the header for system admins only; tools `import_club_history`, `export_club_data`, `list_backups`, `take_backup`, `restore_backup`, API operations named to match. | — |
| NM-4 | Export's format; a safe restore; are backups really taken? | Answered 2026-12-10: one JSON file in the club import file's shape; a restore is confirmed by typing the club's name and takes a backup first; backups in blob storage, taken by a scheduled worker to be built (T213). | — |
| NM-5 | Answered 2026-12-09: the BGG token stays in Key Vault. | — | — |
| NM-6 | Theme page: remove the contrast check that organisers see? | Answered 2026-12-10: removed; the automated contrast test stays (T214). | — |
| NM-7 | Answered 2026-12-09: a sign-up with no picks is allowed. | — | — |
| NM-8 | Can a person add their own name during Host call, and after Voting closes? | Answered 2026-12-10: yes, both; a late sign-up carries no ballot and table building fits them in; sign-up does not close when Voting closes (T215). | — |
| NM-9 | Does nominating a game sign the host up? | Answered 2026-12-10: yes; signed up means on the night's list (counted and seated by table building, on the sign-up list, sent the night's emails); the nominated game counts as one of their picks (T216). | — |
| NM-10 | Organiser menu: which entries, in what order? | Answered in full 2026-12-10: layout C; the Organise side menu is Dashboard, Nights and series, Build tables, Members, Policies, Club settings, Audit trail; the Admin side menu is Theme, Email, Import, Export, Backups, System admins (section 5; T217). | — |
| NM-11 | Members' menu and "Use with your AI assistant". | Answered in full 2026-12-10: layout C approved (`docs/design-canvas/shared/Navigation.dc.html`): header Nights, Organise, Admin, Me; phone tabs Nights, Organise, Me, with Admin under Me; items hidden, not disabled, without the role; Nights opens `/n/{link}`; the app resolves the one club's link for a signed-in member, nothing stored (T228, decided later 2026-12-10). "Use with your AI assistant" is in no menu and on no tile, only a page reached from the person's own account page (T218). | — (the account page is `/me`, decided 2026-12-10) |
| NM-12 | Democracy's host selection strategy: keep "Volunteer" or rename? | Answered 2026-12-10: renamed "Open host call" (T219). | — |
| NM-13 | "Voting closes soon": how long before a scheduled close? | Answered 2026-12-10: up to 3 reminders, each on its own timer, configurable; each by browser notification, email or both (T220). Browser notifications: slice 1 (NM-25). | — |
| NM-14 | Is "Players who need a teach at teaching tables" on by default? | Answered 2026-12-10: the club's policies set "table teach" on or off by default; each host can override it for their table (T221). | — |
| NM-15 | Answered 2026-12-09: SSBG's day, times and teach allowance are not product defaults. | — | — |
| NM-16 | Placement rules: one page per rule or the shared page? | Answered 2026-12-10: renamed Policies; one shared page grouped by feature, only policies for configured things shown; Club policies and Night and series policies that take the club's default; inheritance well tested; FR-044 reworded (T222). | — |
| NM-17 | Names of five organiser tools. | Answered 2026-12-10: `nominate_for_member` (M21), `sign_up_for_member` (M34), `list_strategies` (M49), `change_night` (M50), `set_table_players` (M101) (T223). | — |
| NM-18 | Are organisers flagged as newcomers? | Answered 2026-12-10: no, as built; FR-022b reworded. | — |
| NM-19 | Is "Unpublish tables" in slice 1? | Answered 2026-12-10: later; organisers can still move seats after publishing. | — |
| NM-20 | Where does a builder read the design canvas? | Answered 2026-12-10: export it into the repository with each board's approval status, linked from each page here, kept up to date per page (T224). | Canvas export and individual approval records are in docs/design-canvas/README.md |
| NM-21 | Which strategy contributes the Host call phase? | Answered 2026-12-10: none. Phases belong to the selection mode (as decided 2026-12-09): Democracy declares its phases, Host call then Voting; strategies do not own or contribute phases, they run inside the mode's phases. The flow is unchanged (open the app, click "Host games", then pick games), one engine for all nights. T102 builds the night's phase list from its selection mode. | — |
| NM-22 | May a host change a nomination's player range or expansions after voting closes? | Answered 2026-12-10: an organiser can; the host cannot (T225). | — |
| NM-23 | Is the teach allowance required at first run? | Answered 2026-12-10: it may be left empty (no allowance added) (T086, T206). | — |
| NM-24 | Naming another system admin (NM-1): its page, API operation, MCP tool, and the refusal code for a caller who is not a system admin. | Answered 2026-12-10: a "System admins" page at `/admin/people` (pick from the club's members who have an account, add or remove); PUT and DELETE `/api/admin/system-admins/{personId}`; tools `add_system_admin`, `remove_system_admin`; a caller who is not a system admin is refused 403 `not-system-admin`; there is always at least one system admin; the role lives in Membership and every change is audited (M105, T212, T227). A new page: built only once Martin has approved its design. | Board 30 is approved; page implemented, deployed acceptance still required |
| NM-25 | Q02/Q03/Q37 resolve defaults and accountless browser scope: 720/300/60min, Email+Browser each, eligible name-only participants may enable every browser. Visuals/contract implementation pending. | [Decisions](decisions-2026-12-13.md); [completion plan](completion-plan.md) |
| NM-26 | Q04/Q14/Q15/Q28/Q29 resolve defaults and recovery: weekly Tuesday03:00 club-local/30days; exact-name clickable restore with maintenance/pre-backup/readiness and complete dependency recovery; no automatic broadcast. Configuration remains editable; visuals pending. | [Decisions](decisions-2026-12-13.md); [completion plan](completion-plan.md) |
| NM-27 | "Open host call" (NM-12): are the code names renamed too (the `src/Selection/HostSelection/Volunteer/` folder, its projects, and the `Volunteer` strategy name in the API), or only what people see? | Answered 2026-12-10: everything; once a name is agreed it is used at every layer (screaming architecture: names say the domain purpose in the users' language). The folder becomes `src/Selection/HostSelection/OpenHostCall/`, with its projects and classes; the strategy id is `open-host-call` in the API and MCP; a data migration renames stored nights holding the old name; contracts and READMEs follow (T219). | — |
| NM-28 | A game not on BGG (FR-012d, decided 2026-12-10): what does the host enter for it (name, players, playing time, weight, image, link)? How does it show without BGG data? Is it kept for reuse? How does it count for placement rules that use BGG weight? | Answered 2026-12-10: the host enters a name, minimum and maximum players and playing time, and may give weight, a link and a picture; it shows on the same game card with a "Not on BGG" label in place of the BGG link and rating, and a plain placeholder without a picture; it is saved in the club's games (Library, a Game with no BGG id) so anyone can nominate it again, its host can edit it, and the BGG refresh skips it; a rule that uses weight does not apply without a weight, and Build tables shows the organiser a "no weight" hint (FR-012d). | T232 |
| NM-29 | A member's self-merge (FR-006a, decided 2026-12-10): confirm the names of the operation `POST /api/me/claim-name` `{ personId \| none }` and the tool `claim_name`; name the organiser undo's operation and tool; the events for a self-merge and its undo; where the undo shows; and how organisers get the notice of a self-merge. | Answered 2026-12-10: "NM-29 - accept", as recommended: `POST /api/me/claim-name` `{ personId \| none }` and `claim_name`; "Undo merge" on the person's row in Members (board 10), `POST /api/members/{id}/undo-merge` and `undo_member_merge`; events NameClaimed and NameClaimUndone, audited like the organiser merge; a line on the organiser dashboard until dismissed, plus an email to each organiser through Notifications (they can turn it off). Updated 2026-12-11 (UX-0003): the step is a card over the night (bottom sheet on a phone) with "Type your name" (at most 8 matches) and up to 5 suggestions from the sign-in name, never the whole list, a confirm before claiming; `GET /api/me/claim-name?q=` and `claim_name`'s `query`. Decided by Martin 2026-12-11, "Take recommendations": the Dashboard line is listed by `list_name_claims` and dismissed by `DELETE /api/members/{id}/claim-notice` and `dismiss_name_claim` (M119); undo merge is a full undo, with a MergeRecord kept in each module, so both people come back whole with clashing entries kept and nothing is lost. | T234 |
| NM-30 | Board 6, Home (approved 2026-12-10): Martin asked "why is "your pages" so parse?" What should "Your pages" hold? | Answered 2026-12-10: board 6b's fuller "Your pages", approved ("All approved"), replaces board 6's version of that section (P01). Its [TBD]s are NM-32. | — |
| NM-31 | Q11: optional own BGG username support is mandatory Slice 1 capability; personal want-to-play requires a BGG username and remains later. Past nights/Collection releases and approved navigation remain unchanged. | See [decision ledger](decisions-2026-12-13.md) and [completion plan](completion-plan.md); visual approval and delivery remain separate. |
| NM-32 | Slice 1 decisions closed by Q02/Q11/Q27/Q37/Q42; existing routes/navigation preserved. Later History date/venue filters and Collection card/custom-game filtering remain later-release choices, outside Slice 1 acceptance. | See [decision ledger](decisions-2026-12-13.md) and [completion plan](completion-plan.md); visual approval and delivery remain separate. |
| NM-33 | Can a person claim several name-only entries? (FR-006a, M108). Recommended: yes; tick several at first sign-in, and "That's also me" on `/me` later, each notified and undoable. | Answered 2026-12-10: "No... the organiser can merge them". One claim per person; an organiser merges any other name-only entries of theirs from Members. | T234 |
| NM-34 | Host read-only want-to-play counts remain Slice 1. Q11 defers personal want-to-play to later scope and requires a BGG username for it; do not reinterpret already-built personal UI as required Slice 1 acceptance. | See [decision ledger](decisions-2026-12-13.md) and [completion plan](completion-plan.md); visual approval and delivery remain separate. |
| NM-35 | J17, member settings, is folded into `/me` (board 22; approved 2026-12-10, no separate page). Which emails a member gets (M84) has no place on board 22 itself, only its link to Notifications (P07, board 19); and board 22 does not show how an organiser opens it for another member. Where do these go? | Answered 2026-12-10: "they cant...". An organiser cannot open or change another member's settings. Settings are the member's own, on `/me`; which emails a member gets is set on the Notifications page (board 19), linked from `/me`. FR-027a, M82 to M84, P17 and J17 are withdrawn; the built operations are removed by T243 (done): the Settings link on Members, the page P17 (`/organiser/members/{id}/settings`), its operations `GET /members/{id}/settings`, `PUT /members/{id}/name`, `PUT /members/{id}/emails`, their client methods and the tools `get_member_settings`, `rename_member`, `set_member_email` are removed; Mark new, Make organiser, Step down and the New badges stay. Organisers acting for name-only members (proxy sign-up, merge) stay as they are. | T229 (J17), T243 |
| NM-36 | Members can add a BGA (Board Game Arena) username "for planning online games" (decided 2026-12-10; M116). What does planning online games cover, and which slice is it in? | Answered 2026-12-10: "offline no need to build anything for now". Planning online games happens outside the app; the app only stores the optional BGA username on `/me` and builds nothing else for online games now. T242 is the field alone. | T242 |
| NM-37 | Board 23's links must be configured (Martin 2026-12-10: "each of the links needs configured. maybe we can save markdown and links?"). Decided: a system admin edits the welcome page's text (markdown) and its links (FR-001e, M117). Open: where the editor lives, and whether it needs a board. Superseded and closed 2026-12-10 ("accept recommendations"): organisers edit the welcome text and links in Club settings (P15), not a system admin. | Closed. | T246 |
| NM-38 | Slice 1 behavioural TBDs resolved by Q04/Q10/Q14/Q15/Q19–Q36/Q38–Q44. Responsive visual candidates remain awaiting approval. Later Collection actions and mechanism-filter details remain outside this slice; game-type indexing remains required, not waived. | See [decision ledger](decisions-2026-12-13.md) and [completion plan](completion-plan.md); visual approval and delivery remain separate. |
| NM-39 | Closed: Q05/Q06 confirm replacement notification email before activation, retain previous confirmed until replaced/removed, and expose only contact/delivery status to organisers. Board 22 v3 remains approved historically; revised confirmation states await visual approval. | See [decision ledger](decisions-2026-12-13.md) and [completion plan](completion-plan.md); visual approval and delivery remain separate. |
| NM-40 | Behaviour closed by Q16–Q18: attendance first, technical source tags hidden, actual night close times/manual wording, route `/n/{link}/nights/{nightId}/how`. Guidance boards/revised candidates still require visual approval. | See [decision ledger](decisions-2026-12-13.md) and [completion plan](completion-plan.md); visual approval and delivery remain separate. |
| NM-41 | Q45: development sign-in is not a second production option; feature 002 must supply the second production-capable sign-in and close existing extension gaps. Which later release supplies two options for release-2 seams remains open outside Slice 1. | See [decision ledger](decisions-2026-12-13.md) and [completion plan](completion-plan.md); visual approval and delivery remain separate. |
| NM-42 | Build tables History (T280, data-model TablesBuild). Decided (Martin, 2026-12-14: "Once live at no time through deployments is the history to be lost"): every build is kept forever, never purged or expired, through every deployment. Restore is allowed after publishing and is followed by a re-publish; each restore writes a new build entry. | Decided 2026-12-14. | slice 1 (T280) |

Decided by Martin on 2026-12-10, accepting every recommendation on boards 1, 17 and 18: see the
spec's clarifications (FR-044a, FR-055a, FR-055c, FR-055d) and docs/design-canvas/README.md. Board
18's item 18.8 is settled by the spec: fairness is feature 002's and not built, so it stays hidden.

Answered from the build on 2026-12-10: when the club has no name, the first organiser lands on Club
settings, not `/organiser` (T086); there is no 19:00 start-time fallback in code, and the series
start time is asked at first run (T206).

## Complexity Tracking

No constitution violations to justify.
