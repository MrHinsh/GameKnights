# GameKnights: proposed Features from docs/design.md

Source: `docs/design.md` (read in full, 1,368 lines, "Maintained through 14 December 2026").
Status was assessed from `src/` and `tests/` on 2026-12-15; `docs/archive/001-first-slice/tasks.md` checkboxes were not used.
Nothing in the repository was changed. No GitHub issue was created.

How status was judged:

- **Built**: the screens, API operations and MCP tools exist and there are tests for the capability.
- **Partly built**: a usable part exists; what is missing is listed.
- **Not built**: no code found for it (searched `src/` for the names the design uses).

Limits of this assessment: it is a code read, not a run. Tests were located, not executed. Nothing here says a feature
is validated on the deployed site, matches its approved design board, or has passed hosted acceptance. "Not found" means
a search of `src/` (excluding `bin`, `obj`, `Migrations`) found no code for it.

---

## 1. Principles (not features)

These cut across every feature. They are constraints on how features are built, not things to schedule.

| # | Principle | Where in design.md |
| --- | --- | --- |
| P1 | **No harder than the sheet.** Register and vote from one link with just a name; anything extra is optional and never in the way. A change that adds a step to the weekly cycle needs the organisers' agreement. | Principles 1; Organiser requirements |
| P2 | **Rules, not AI.** Registration, voting, host selection and table building are fixed, explainable rules. AI (taste model) is optional, off by default and only orders lists. | Principles 2; Organiser requirements |
| P3 | **Organisers have the final say.** Any registration, pick, host or seat can be changed by an organiser at any time, including after publishing; the app proposes, the organiser decides; every change is audited. | Principles 3; Organiser requirements; Placement rules |
| P4 | **Keep data small, keep it fixable.** Names, plus sign-in identity and a notifications email for account holders; no passwords; every night can run from a CSV or print; open source. | Principles 4; Data protection |
| P5 | **Named after the club's work.** Modules named for what the club does; outside services behind boundaries; one owner per fact. | Principles 5; Domain model |
| P6 | **Help on every screen.** Plain-language help, no technical skill assumed, no account needed to read it. (Enforced today by `tests/Architecture/HelpTests.cs`, `Every_page_has_plain_language_help`.) | Organiser requirements; Sign-in and accessibility |
| P7 | **Login required is shown, not hidden.** Features that need an account are visible but locked and marked; nothing in the weekly cycle is locked. | Game nights (Club link); Roles and governance |
| P8 | **Open votes, private reasons.** Picks are open with first names (surname initial only on a collision); teach answers, keep-apart pairs and seat reasons are restricted. | Privacy defaults; Members, roles and privacy |
| P9 | **Parity: every journey moment is a screen, an API operation and an MCP tool.** (Enforced by `tests/Architecture/ParityTests.cs`.) | Technology choices; System admin area |
| P10 | **Two working strategies at every extension point; chosen by settings, never by code.** | Extension points; Two options at every extension point |
| P11 | **One club per deployment.** No club id anywhere; another club runs its own copy, configured not changed. | Running a deployment; Ownership rules |
| P12 | **Accessible and responsive.** WCAG 2.2 AA; a button for every drag; phone and desktop are the same pages; theme roles only, no page names a colour or font. | Sign-in and accessibility; Layout and club theme |
| P13 | **No design, no page.** No page is built until its board is approved; approvals are reconciled into the design and spec before the next. | Information architecture; Test strategy (approval-to-commit) |
| P14 | **Conversation stays in WhatsApp; no payments, no free-text comments.** The app carries the workflow only. | Purpose and scope; Notifications; Table building; For sale |
| P15 | **Free, open source (MIT), no fees or ads; each club pays its own hosting and uses its own BGG token.** | Running a deployment; Running cost |

---

## 2. Features

29 features (above the 12 to 25 aimed for; F10/F12, F23/F24 and F02/F29 are the natural merges if fewer are wanted). Each names who it is for, its status with evidence, and the design.md sections it draws from.

### F01. Take part with just a name: the club link

One link for the club, shared in WhatsApp. Anyone who opens it sees every upcoming night, types or picks their name once,
and can sign up, host, pick games and see tables without an account. The browser remembers them; "Forget me on this
device" clears it. The bare site address shows only a welcome and how to get the link. Organisers copy the link and
reset it if it leaks. Returning people pick their existing name from a short list of suggestions.

- **For:** participants and hosts without an account; organisers who share the link.
- **Status: Partly built.**
  - Built: club link pages `/n/{Link}`, `/n/{Link}/nights/{NightId}`, picks, host, tables (`src/GameNights/GameKnights.GameNights.Razor/Pages/OpenLink/*`); attendee cookie and forget (`src/Hosts/GameKnights.Api/Auth/AttendeeCookie.cs`); join (`GET /join/{link}`); copy and reset (`Members.razor`, `reset_club_link`); name claim sheet (`ClaimNameSheet.razor`). Tests: `tests/E2E/ClubLinkJourneyTests.cs`, `AttendeeWithoutAccountJourneyTests.cs`, `OpenLinkJourneyTests.cs`, `LateSignUpJourneyTests.cs`, `tests/Unit/Membership/ClubLinkTests.cs`, `tests/Unit/GameNights/OpenLinkTests.cs`.
  - Missing or not found: "Login required" locks appear only on the AI assistant page (`AiAssistant.razor:46`), not on other account-only features; the "zero to five relevant names" claim-suggestion rule was not verified in code.
- **Draws from:** Principles; Product goal and first release (First slice); Organiser requirements; Participant journey (Join); Other journeys (First visit, No account); Glossary (Club link, Name-only member); Game nights, attendance and reserves (Club link); Members, roles and privacy (Name-only identity, Joining); Main paths by persona.

### F02. Accounts, sign-in and My account

Optional accounts that protect a person's own entries. Sign in with Google, Microsoft or an emailed code. My account
shows the sign-in read-only, the person's name, BGG and BGA usernames, and a separate notifications email they control.
A newly signed-in person is asked once whether they are one of the existing name-only members, and an organiser can undo
that. Sign-out clears sign-in and remembered club access on that browser.

- **For:** members who want an account; hosts and organisers (organising needs one).
- **Status: Partly built.**
  - Built: `/sign-in`, Auth0 and development sign-in (`src/People/SignIn/Auth0`, `SignIn/Development`); `/me` (`src/Hosts/GameKnights.Web/Pages/Me/MyAccount.razor`); notifications email (`PUT /notifications-email`, `set_notifications_email`); claim my name (`ClaimNameEndpoints.cs`, `claim_name`, `undo_member_merge`). Tests: `tests/E2E/ClaimNameJourneyTests.cs`, `JoinAndMergeJourneyTests.cs`, `SignOutTests.cs`, `SignedInStateTests.cs`, `MyPagesTests.cs`, `NotificationsEmailTests.cs`, `tests/Unit/People/*`.
  - Missing: confirmation before a replacement notifications email becomes active (`src/People/GameKnights.People/Domain/Person.cs:208` says "no confirmation link yet"); members seeing each other's profiles (BGG and BGA usernames on a table roster were not found); a second production sign-in option (only Auth0 is real).
- **Draws from:** Purpose and scope; Participant journey (Set up profile); Domain model (People); Members, roles and privacy (Sign-in and accessibility, Joining); Navigation (Access and sign-out); Site map (Me); Technology choices (Sign-in).

### F03. Members and roles for organisers

Organisers see everyone in the club, add people who have no account, merge a name-only record into an account, mark
someone as a newcomer, make someone an organiser or step them down, and read the audit trail of who changed what.
Later: suspend or remove a member, mark yourself away, and a member leaving.

- **For:** organisers.
- **Status: Partly built.**
  - Built: `/organiser/members` (`src/Membership/GameKnights.Membership.Razor/Pages/Organiser/Members.razor`), `list_members`, `add_name_only_member`, `merge_name_only_member`, `make_organiser`, `step_down_organiser`, `mark_newcomer`; audit trail `/organiser/audit`, `get_audit_log`; organiser pages check the organiser role (`[Authorize(Roles = "Organiser")]` on every page under `Pages/Organiser`, so the T229 defect in the design reads as fixed, except the legacy `Seating.razor` redirect page). Tests: `tests/E2E/MembersBoardTests.cs`, `OrganiserRoleJourneyTests.cs`, `AuditJourneyTests.cs`, `AuditTrailCoverageTests.cs`, `tests/Api/Membership/*`, `tests/Unit/Membership/RoleChangeTests.cs`, `NewcomerMarkTests.cs`, `tests/Integration/MergeUndoTests.cs`.
  - Missing: suspend, remove, leave the club, mark me away (no code found); the "at least two organisers" rule was not found.
- **Draws from:** Organiser requirements (change anything; settings are the member's own); Organiser journey (Bring members in); Domain model (Membership); Members, roles and privacy (Roles and governance, Audit); Site map (Members, Audit trail).

### F04. Schedule game nights and series

Organisers set up nights that repeat (weekly, every N weeks, or monthly on a weekday) and one-off nights, each with its
venue, times, optional attendee limit and table limit. They skip, move or cancel a date, and end a series with a preview
of what it affects. The next night of a series opens by itself. Members land on the current night first, or a list when
more than one is active. Later: an .ics calendar file per night.

- **For:** organisers (set-up); everyone (the nights list).
- **Status: Partly built.**
  - Built: `/organiser/series`, `/organiser/nights/new`, `/organiser/nights` (`src/GameNights/GameKnights.GameNights.Razor/Pages/Organiser/*`); `create_series`, `edit_series`, `end_series`, `skip_date`, `unskip_date`, `create_one_off_night`, `move_night`, `cancel_night`, `change_night`; nights list and current-night-first (`NightsListPage.razor`). Tests: `tests/E2E/SchedulingJourneyTests.cs`, `NightsAndSeriesBoardTests.cs`, `tests/Api/GameNights/SchedulingTests.cs`, `tests/Unit/GameNights/MonthlySeriesTests.cs`, `SeriesSettingsTests.cs`, `CurrentNightTests.cs`, `TableLimitTests.cs`, `WeeklyCycleTests.cs`.
  - Missing: a screen for changing an open night's venue, closing time or limits (MCP `change_night` only; `src/GameNights/README.md` says it waits on a design); the .ics calendar file (not found); a series' own selection mode and "days ahead" opening.
- **Draws from:** Organiser journey (Set up the club); Game nights, attendance and reserves (intro, Calendar exceptions, One-off game nights); Notifications and scheduling (Recurrence, Calendar); Navigation (current night first); Site map (Nights list, Nights and series); Glossary (Game night, Game night series).

### F05. Run the night's phases (night control)

Each night moves through its phases: the host call, then voting. Each phase stays open until an organiser closes it, or
closes on a schedule the club, series or night sets. Organisers open, close early, extend or reopen a phase from one
timeline, and the dashboard shows where the night stands and the counts.

- **For:** organisers.
- **Status: Built.**
  - Evidence: `Nights.razor` (night control), `PhaseScheduleEditor.razor`, `POST /game-nights/{id}/phases/{kind}/{close|open|reopen|extend}`, tools `get_night_control`, `open_phase`, `close_phase`, `reopen_phase`, `extend_phase`, `get_organiser_dashboard`; `src/Hosts/GameKnights.Web/Pages/Organiser/Dashboard.razor`. Tests: `tests/Unit/Selection/PhaseTests.cs`, `ClosePhasesOnTablesPublishedTests.cs`, `tests/E2E/PublishLocksPhasesTests.cs`, `PublishClosesVotingTests.cs`, `OrganiserBoardsTests.cs`, `tests/Integration/TablesPublishedClosesPhasesTests.cs`, `tests/E2E/WorkersOnSqliteTests.cs`.
  - Not found (small): dashboard alert when nominations are too few; "nudge non-voters".
- **Draws from:** Organiser journey (Watch nominations, Watch votes); Selection modes (Phases, Per game night); Settings (Democracy: phases); Game nights (Phase control, Too few hosts); Notifications and scheduling (Phase timers); Ownership rules (Phases).

### F06. Host a game: nominate and prepare players

Any member, with or without an account, offers up to three games for a night and marks a favourite. They find games by
BGG search or add one that is not on BGG, set their own player range, note expansions, add a tutorial link and say how
the game is learned ("Watch a video", "Willing to teach", "Must watch a video"). An organiser can nominate for someone.
Nominating signs the host up. Hosts see interest in their games as votes come in.

- **For:** hosts; organisers acting for a host.
- **Status: Built** (core). Evidence: `NominateGames.razor` (`src/Selection/GameOffering/HostPicks/...Razor`), `HostCall.razor`, `LinkHostCall.razor`, `NominationEndpoints.cs`, tools `nominate_game`, `nominate_for_member`, `withdraw_nomination`, `mark_preferred_nomination`, `set_nomination_players`, `add_expansion`, `remove_expansion`, `set_tutorial_link`, `set_nomination_teaching`, `set_table_teach`, `edit_game`, `get_my_nominations`. Tests: `tests/E2E/HostCallJourneyTests.cs`, `NominationSignsUpHostTests.cs`, `HostAfterVotingTests.cs`, `tests/Unit/Selection/NominationTests.cs`, `NominationTeachingTests.cs`, `NominationExpansionTests.cs`, `SignUpNominatingHostTests.cs`, `HostDefaultPicksTests.cs`.
  - Not verified or not found: the host's own points and "needs a teach" count on the night page; "happy to play instead"; naming whose copy comes (another member's or a club copy); the playing-time hint with teach allowance shown to hosts (the rule exists: `tests/Unit/Games/PlayingTimeFitTests.cs`).
- **Draws from:** Host journey; Democracy (Host call); Settings (Host picks, Open host call); Games, library, hover card and ranking (Copies, Player counts and expansions, Fitting the night, Teaching); Glossary (Nomination, Teaching choice); Site map (Host games).

### F07. Pick the games you want to play (voting)

Participants rank the games they most want, best first, and can mark others OK or not for them. The list is reordered by
drag or by Up, Down and Remove buttons, with explicit Save and Cancel. For each game they list they can say "Needs a
teach" or "Knows the game". Everyone sees who picked what, by first name. An organiser can set picks for someone.
Offered games can be searched, filtered and sorted.

- **For:** participants (hosts included); organisers acting by proxy.
- **Status: Built.** Evidence: `EditPicks.razor` (drag grip plus Move up, Move down, Remove, Save picks, Cancel) and `TeachAnswers.razor` (`src/Selection/ParticipantChoice/RankedChoice/...Razor`), `PicksPage.razor`, `GameFilterBar.razor`, `PUT /ballots/{personId}`, tools `set_my_picks`, `get_my_picks`, `set_teach_answers`, `list_offered_games`, `sign_up_for_member`. Tests: `tests/E2E/BallotJourneyTests.cs`, `TeachAnswerJourneyTests.cs`, `NightFinderFiltersJourneyTests.cs`, `SameFirstNameTests.cs`, `tests/Api/Selection/BallotTests.cs`, `TeachAnswerPrivacyTests.cs`, `tests/Unit/Selection/BallotTests.cs`, `BallotTeachTests.cs`, `tests/Unit/Games/OfferedGameFinderTests.cs`.
  - Not found (small): the approved filter-popup dismissal (close 400 ms after the pointer leaves, Escape, outside tap); `GameFilterBar.razor` uses a plain `<details>`. Later-release item: play-data offer beside the teach answer.
- **Draws from:** Participant journey (Explore, Vote); Democracy (Vote); Ranked choice (all of it, including R01); Games, library, hover card and ranking (Game-finder filters, Offered games); Settings (Ranked); Privacy defaults (Votes); Site map (Picks).

### F08. Build tables: the organiser's seating workspace

Once voting closes the organiser opens Build tables. It always shows each game's points, who voted for each game and at
what rank, and who is not seated yet. The organiser builds a draft By hand, with Borda or with STV, can run more than one
and compare, sets how many games run, adds, drops or swaps a game, drags people between tables, previews what members
will see and publishes. Later changes stay a draft until published again. Earlier builds can be restored.

- **For:** organisers.
- **Status: Built** (for Democracy nights). Evidence: `src/Seating/GameKnights.Seating.Razor/Pages/Organiser/BuildTables.razor`; strategies `src/Seating/TableBuilding/{ByHand,Borda,Stv}`; `SeatingEndpoints.cs`; tools `get_build_tables`, `propose_tables`, `adopt_tables_proposal`, `choose_table_building_strategy`, `set_games_to_run`, `set_games_that_run`, `add_table`, `remove_table`, `swap_table_game`, `seat_person`, `seat_first_choices`, `set_table`, `set_table_players`, `set_night_points`, `publish_tables`, `list_tables_builds`, `restore_tables_build`. Tests: `tests/Property/TableBuildingProperties.cs`, `tests/Unit/Seating/StvTableBuildingTests.cs`, `TableBuildingTests.cs`, `BuildTablesUseCaseTests.cs`, `SeatingPlanTests.cs`, `tests/Api/Seating/BuildTablesTests.cs`, `tests/E2E/BuildTablesBoardTests.cs`, `BuildTablesMethodsTests.cs`, `BuildTablesPreviewTests.cs`, `PublishReviewTests.cs`, `TablesBuildHistoryTests.cs`, `LatecomerSeatingTests.cs`, `SeatingJourneyTests.cs`, `tests/Integration/GoldenMasterTests.cs`.
  - Missing (later or dependent items): Players claim seats (see F15); the "other owners" list beside an over-subscribed game (needs the library); auto-publish at a deadline; unpublish as an organiser action was not confirmed; Take turns and Optimiser strategies (later).
- **Draws from:** Organiser journey (Build tables, Publish); Democracy (Build tables); Table building (intro, Points and Voters by game, Other owners, Table rules every draft keeps, By hand, Borda, STV); Settings (Table building rows); Analyses and forecasts (last paragraph); Site map (Build tables).

### F09. Policies: rules about who sits where

Organisers choose rules that apply on top of any way of building tables: keep two people apart, keep newcomers off heavy
games, prefer teaching tables for newcomers and for people who said they need a teach. Each rule is on or off and
ordered, as a standing list for the club, with overrides for a series or one night. The draft shows a warning or hint on
each seat, and the organiser can override any rule. Newcomers are flagged automatically for their first nights or marked
by an organiser. Later: Fairness, Prefer tables of four, Sit-with, Mixing.

- **For:** organisers.
- **Status: Partly built.**
  - Built: four rules in `src/Seating/PlacementRules/{KeepApart,NewcomersOffHeavyGames,NewcomersAtTeachingTables,NeedsATeachAtTeachingTables}`; `/organiser/placement-rules` plus series and night scopes (`PlacementRules.razor`, `PlacementRulesPicker.razor`); tools `get_policies`, `set_policies`, `get_placement_rules`, `set_placement_rules`, `set_placement_rule_settings`, `clear_night_placement_rules`, `add_keep_apart_pair`, `remove_keep_apart_pair`, `mark_newcomer`. Tests: `tests/Unit/Seating/PlacementRuleTests.cs`, `PlacementOverrideTests.cs`, `tests/Api/Seating/PlacementRulesTests.cs`, `tests/E2E/BuildTablesRulesJourneyTests.cs`, `PoliciesBoardTests.cs`, `tests/Unit/Membership/NewcomerMarkTests.cs`.
  - Missing: Fairness (listed as "Not built yet" in `src/Seating/GameKnights.Seating/Application/PlacementRulesApplication.cs:61`); Prefer tables of four (not found; `src/README.md` lists it as remaining); the full scoped-policy layout R09 is not approved; Sit-with and Mixing (later).
- **Draws from:** Organiser requirements (Thoughtful tables); Placement rules (all, including Night policy capture and Prefer tables of four); Extension points (Placement rules row, Scope); Settings (Placement rules rows, Newcomer nights); Members, roles and privacy (Member management, Sit-with requests); Site map (Policies); Remaining decisions (R09).

### F10. See the tables and find your seat

When the organiser publishes, everyone sees the tables on the club link: each table's game, host, players by first name,
the teaching choice and the tutorial link. A person can ask "where am I sitting". Organisers copy a tables summary into
WhatsApp, and can export registrations and tables as CSV or print them, so a night can run on paper. Later: why I got
this seat, and a table page showing tablemates' BGG and BGA usernames.

- **For:** participants and hosts; organisers (sharing and paper).
- **Status: Partly built.**
  - Built: `NightTables.razor`, `PublicTables.razor`, `TableCard.razor`; `GET /nights/{id}/table`, `where_am_i_sitting`; exports `GET /registrations.csv`, `GET /tables.csv`, `/organiser/nights/{NightId}/print` (`PrintNight.razor`), `export_registrations_csv`, `export_tables_csv`. Tests: `tests/E2E/SharedTablesViewTests.cs`, `ExportJourneyTests.cs`, `TablePlayersToolTests.cs`, `tests/Unit/Exports/CsvExportTests.cs`, `tests/Unit/People/DisplayNameTests.cs`.
  - Missing: "why I got this seat" (not found); tablemates' profiles and usernames on a table page (not found); the print view has no approved board (design says P19 needs one).
- **Draws from:** Participant journey (Get a table, Prepare); Host journey (Get a table, Prepare players); Product goal (First slice: published tables, exports); Organiser requirements (must not break); Privacy defaults (seat explanations); Notifications (Channels: copyable tables summary); Site map (One night, print).

### F11. Capacity, reserves and changes after publishing

Where a club sets a headcount limit, people past it join a reserve list in order; when a place opens the first reserve is
offered it with a clock-time deadline and one-tap accept. After publishing, a player can cancel in one tap, two players
can swap, or a player can move to an open seat; a host can withdraw and another owner take over; the organiser is warned
when a table drops below its minimum. Clubs can turn on a Maybe answer alongside Going and Can't make it.

- **For:** participants; hosts; organisers (who only see the exceptions).
- **Status: Not built.**
  - What exists: an optional attendee limit, which today refuses the sign-up ("night-full", `src/GameNights/GameKnights.GameNights/Domain/GameNight.cs:86`) instead of adding a reserve; organisers re-seat and republish by hand (F08), and "your seat changed" is sent on a republish.
  - No code found for: reserve list or offers, one-tap accept, day-of cut-off, player swaps or moves, host-withdraw takeover, table-below-minimum alert, Going/Maybe/Can't make it.
- **Draws from:** Participant journey (Change plans); Host journey (Handle changes); Organiser journey (Manage changes); Other journeys (Reserve to seat, Host withdraws); Democracy (After publishing); Game nights (Capacity, Going/Maybe, Reserve list, Day-of cut-off); Settings (Club rows); Ownership rules (Reserves); Glossary (Reserve, Registration).

### F12. On the night: check-in, walk-ins and the open table

On the night the organiser or a host marks who arrived, adds a walk-in by name to an open seat, and sees a live seating
view with open seats. A club can keep a standing "Open table" with no host and no game for drop-ins. Check-in is what
counts as attendance, and repeat no-shows are visible to organisers.

- **For:** organisers and hosts at the venue; walk-in guests.
- **Status: Not built.** No code found for check-in, guests, the live seating view, the standing open table or no-show counts. (`Stats.razor:384` itself lists "check-in on the night" as what true attendance still needs.) Late sign-ups after voting are supported and seated by the organiser (`tests/E2E/LateSignUpJourneyTests.cs`, `LatecomerSeatingTests.cs`).
- **Draws from:** Participant journey (Play); Host journey (Play); Organiser journey (Game night); Other journeys (Walk-in); Game nights (Guests, Standing open table, Check-in, No-shows); Settings (Standing open table); Remaining decisions (standing open table).

### F13. Notifications and reminders

People are told when to act and where they sit: nominations open, voting open, voting closes soon, tables published,
your seat changed, night cancelled or moved. Account holders choose email, browser notifications or both, per message.
Scheduled closes send up to three reminders. Organisers copy a ready-made WhatsApp reminder that carries the club link.
People without an account can turn on browser notifications on each of their devices.

- **For:** everyone; organisers (WhatsApp reminder).
- **Status: Partly built.**
  - Built: email and Web Push channels (`src/Notifications/Channels/{Email,WebPush}`); `/me/notifications` (`Channels.razor`); message kinds in `src/Notifications/GameKnights.Notifications/Domain/Messages.cs` (NominationsOpen, VotingOpen, three VotingClosesSoon, TablesPublished, SeatChanged, NightCancelled, NightMoved, RoleChanged, NameClaimed); WhatsApp reminder (`GET /game-nights/{id}/reminder/whatsapp`, `Dashboard.razor`); tools `get_my_emails`, `set_my_email`, `set_my_browser_notification`. Tests: `tests/Unit/Notifications/*`, `tests/Unit/GameNights/ClosesSoonReminderScheduleTests.cs`, `tests/Integration/BrowserPushStorageTests.cs`, `tests/E2E/NotificationsEmailTests.cs`.
  - Missing: browser notifications for name-only people (only `/me/notifications/browser` exists, which needs an account); the approved default of three reminders at 12h, 5h and 1h (today none is sent unless set, and the schedule editor has no field for them, per `src/GameNights/README.md`); messages for reserves, "not seated yet", "table cancelled" and day-of reminders; revoking only the current browser on sign-out was not verified.
- **Draws from:** Organiser requirements (Reminders that carry the link); Participant journey (Hear about the night); Notifications and scheduling (Reminders, Every enabled browser, Messages, Channels, Channel choices); Extension points (Messages, Notification channels); Site map (Notifications); Navigation (Access and sign-out).

### F14. Organisers message the club

An organiser writes a plain subject and a simple formatted message to all members, everyone attending a chosen night, or
chosen individuals, previews it with reachable and unreachable counts (never addresses), and sends it by email and
browser notification.

- **For:** organisers.
- **Status: Not built.** No code found (no compose, audience or send operation). Its visuals (R04) are not approved.
- **Draws from:** Notifications and scheduling (Organiser messaging); System admin area (Full recovery: "an organiser may explicitly message members afterwards").

### F15. Sortition nights: raffled hosts and players claim seats

A second way to run a night. Members who opt in ("Volunteer as Table Host") are drawn by a weighted raffle whose ticket
counts are visible; each drawn host picks one game within a time limit; players then claim seats themselves until a
cut-off, and anyone left goes to the organiser's unseated list. Includes the organiser-curated game list and nights with
no ballot.

- **For:** clubs that choose it; SSBG's second weekly night.
- **Status: Not built.** Only Democracy's strategies exist: `src/Selection/Modes/Democracy`, `HostSelection/Volunteer` (Open host call), `GameOffering/HostPicks`, `ParticipantChoice/RankedChoice`. No Raffle, Curated, NoChoice, Sortition or PlayersClaimSeats folder; no claim-a-seat code.
- **Draws from:** Sortition (all, including Raffle tickets are visible); Players claim seats; Other journeys (A Sortition week); Settings (Raffle, Players claim seats rows); Glossary (Volunteer as Table Host); Privacy defaults (Raffle tickets); Two options at every extension point; Remaining decisions (raffle tickets).

### F16. Choose how a night works: modes, presets and settings

The club sets a default way of running nights, and each series or night can choose another. A mode is four choices (who
hosts, which games are offered, how people choose, how tables are built), each with its own settings such as points per
rank or the maximum ranks. Unworkable combinations are refused. A night's settings are fixed when it opens. Later: a
club's own Custom combination and more presets (Electoral College, Rota, Auction, Take turns, Matchmaking, Open tables).

- **For:** organisers; other clubs adopting the app.
- **Status: Partly built.**
  - Built: one mode (Democracy) with its strategies and settings; club defaults (`/organiser/club`, `get_club_defaults`, `set_club_defaults`); per-night table building strategy and points (`choose_table_building_strategy`, `set_night_points`); strategy descriptions (`GET /selection/strategies`, `list_strategies`); night settings snapshot. Tests: `tests/Unit/Selection/NightSettingsSnapshotTests.cs`, `tests/Integration/NightSettingsOnceTests.cs`, `tests/Unit/GameNights/NightStrategyChoiceTests.cs`, `tests/Architecture/OptionTests.cs`.
  - Missing: any second mode or a mode choice per series or night; Custom mode; the compatibility check across stages was not verified; generated settings screens (later).
- **Draws from:** Selection modes (intro, how the stages fit together, Democracy summary, Settings, Possible presets); Extension points (intro, table, Scope); Two options at every extension point; Running a deployment (Club settings); Site map (Club settings).

### F17. Games and BoardGameGeek lookup

Every game is found by name or BGG link and shown with its picture, players, time, weight, type, mechanics and
description, cached so pages never wait on BGG. Games not on BGG can be added by a host. Playing time is checked against
the venue's closing time. All BGG calls go through one throttled queue.

- **For:** everyone who looks at a game; hosts searching.
- **Status: Built.** Evidence: `src/Library/GameKnights.Library` (games cache, `Game.cs` stale after 7 days, lease in `GamesApplication.cs`), `src/Library/Reference/{Bgg,Recorded}`, `GameCard.razor`, `GameFinder.razor`, `GET /games/search`, `search_games`, `edit_game`. Tests: `tests/Integration/BggAdapterTests.cs`, `BggGameDetailsTests.cs`, `GameTypeStorageTests.cs`, `tests/Unit/Games/*`, `tests/E2E/GameTypeJourneyTests.cs`.
  - Open in the design: a second game reference source (only BGG is real; the recorded stub is for tests).
- **Draws from:** Current system (features to keep: BGG lookup); Games, library, hover card and ranking (intro, BGG integration, Personal BGG scope); Extension points (Game reference); Running cost (BGG licence); Risks (BGG).

### F18. Member collections and the club library

Members who add a BGG username have their owned and want-to-play games synced. The club's Collection page lists every
game members own, a page at a time, with search, filters and who owns each. Members without BGG can build a collection in
the app. The club's own copies can be added, borrowed and returned. Members choose whether their collection is shown.

- **For:** members; hosts deciding what to bring; organisers (club copies).
- **Status: Partly built.**
  - Built: BGG collection sync (`MemberCollectionsApplication.cs`, `POST /me/bgg-collection/sync`, `sync_my_bgg_collection`); `/collection` paged with owners (`src/Library/GameKnights.Library.Razor/Pages/Collection.razor`, `get_collection`); My want to play (`MyWantToPlay.razor`, `get_my_want_to_play`); owned and want-to-play counts on the host's search (`ClubInterestLines.razor`). Tests: `tests/E2E/CollectionJourneyTests.cs`, `CollectionMultiFilterJourneyTests.cs`, `tests/Integration/CollectionQueryTests.cs`, `MemberCollectionStorageTests.cs`, `tests/Unit/Games/MemberCollectionSyncTests.cs`, `WantToPlayUsernameTests.cs`.
  - Missing: collections built in the app; hiding a collection; club copies and loans; sorting by the viewer's ranking; marking want-to-play in the app; the 3,000-game performance test (`tests/Perf` holds only `VoteCloseSpike.cs`).
- **Draws from:** Purpose and scope; Host journey (Get ready); Club library and game requests (Library, Browsing, Built for a large library, Sync and BGG's rate limits, Want to play); Copies, game details and members without BGG (Club copies and loans, No BGG account); Club page (Library); Extension points (Collection import); Risks (large library).

### F19. Game requests and host suggestions

A participant asks for a game to be brought, and others add "me too". Owners are told, and can take up the request by
nominating it. When offering games, a host sees suggestions with a reason: games people asked for, and their most
popular games. Later sources: shelf of shame, fits tonight, not seen lately, right size, newcomer-friendly, new on the
shelf.

- **For:** participants (asking); hosts (deciding).
- **Status: Not built.** No request or host-suggestion code found. The nearest thing built is the want-to-play and owned counts on the host's search (F18).
- **Draws from:** Host journey (Sense demand); Participant journey (Explore: requests a game); Club library and game requests (Requests, Routing, Signals); Host suggestions; Extension points (Host suggestions row); Two options at every extension point.

### F20. For sale

A list of games members want to sell: the game, a price or "offers", its condition, a short note and the seller's first
name. Anyone with the club link can list. Listings expire unless renewed. Buyers and sellers deal directly outside the
app. For members with a BGG username, their BGG marketplace listings are linked or shown.

- **For:** members.
- **Status: Not built.** No code found. What BGG's marketplace allows is still to check (design: task T187).
- **Draws from:** Purpose and scope; For sale (decided 2026-12-09); Extension points (Sale listing sources); Glossary (Sale listing); Privacy defaults (Sale listings); Remaining decisions (For sale).

### F21. Ratings, notes, the hover card and a personal ranking

One compact card per game: the BGG summary, what the people at the table rated it and their shared notes, and the
viewer's predicted score with a reason. Members rate games and write private notes in the app, and each picks the rule
that orders offered games for them (BGG community, My ratings, Similar to my favourites; later Friends' ratings, Not
played yet and the optional taste model).

- **For:** participants judging unfamiliar games.
- **Status: Not built.** The game card shows BGG mechanics and description on hover, focus or tap (`GameCard.razor`, `GameNightPage.razor:254`), which is F17. No ratings, notes, ranking strategies or predicted score found; no Tastes module exists in `src/`.
- **Draws from:** Purpose and scope; Participant journey (Explore, After); Hover card; Ranking algorithms; Extension points (Ranking algorithms row); Domain model (Tastes); Privacy defaults (Ratings, Notes).

### F22. Table analyses and forecasts

Views of how the night is shaping up: demand against seats for each game, and a forecast of the tables from the votes so
far. Organisers use them to compare drafts; the club decides which ones participants see, and by default participants
see a forecast only after voting closes. Later: choice satisfaction, at risk, mixing, fairness over time, what-if.

- **For:** organisers; hosts and participants where the club allows.
- **Status: Partly built.**
  - Built: `src/Seating/Analyses/{DemandVsSeats,ForecastTables}`, `GET /seating/analyses`, `get_table_analyses`. Test: `tests/Unit/Seating/TableAnalysisTests.cs`.
  - Missing: any screen for them (no reference in `BuildTables.razor`; `src/README.md` says "API and MCP only, the screen waits for its board"); the club's choice of what participants see.
- **Draws from:** Analyses and forecasts; Extension points (Table analyses row); Settings (forecast visible during voting).

### F23. Past nights, play history and stats

Members look back at every past night: its tables, each table's game, host and players. Stats show the club's year and
each member's own: attendance, popular games, who they played with, their average weight, and their collection. Later,
with check-in: a true record of who played what, which hosts and members can correct, plays logged outside club nights,
and the play counts that feed mixing and "not played yet".

- **For:** members; organisers reviewing the club.
- **Status: Partly built.**
  - Built: `/past-nights`, `/past-nights/{Date}` (`PastNights.razor`, `PastNight.razor`, `list_past_nights`, `get_past_night`); `/stats` (`src/Stats`, `get_club_stats`, `get_my_stats`, `get_my_collection_stats`). Tests: `tests/E2E/HistoryPastNightsTests.cs`, `PastNightPageTests.cs`, `HistoryLeftOutTablesTests.cs`, `StatsPageTests.cs`, `tests/Unit/Stats/StatsCalculatorTests.cs`, `StatsWeightAndCollectionTests.cs`.
  - Missing: the Play history record itself (built from check-in, with corrections, second games, merged tables and self-logged plays); search of past nights by game or person was not verified; rating a game after the night.
- **Draws from:** Organiser journey (Review); Participant journey (After); Host journey (After); Domain model (Play history, Club night history); Club page (Past nights); Site map (Past nights, Stats); Privacy defaults (Play history, Club night history); Current system (yearly stats).

### F24. Yearly summary ("Wrapped")

Once a year the app prepares a look back for the club and one for each member, from what it already holds. An organiser
reviews the club's, gives it a title such as "SSBG Wrapped 2026" and publishes it; it can be shared into WhatsApp. A
member's own is private unless they share it. Which figures it shows is not decided.

- **For:** organisers (publishing); members (their own).
- **Status: Not built.** `/stats` has a year filter (F23) but there is no prepared, titled, published or shareable summary.
- **Draws from:** Domain model (Yearly summary); Glossary (Yearly summary); Privacy defaults (Yearly summary); Remaining decisions (which stats; assumptions to confirm).

### F25. The club's home page, welcome and look

A public welcome that says what the club is and how to join, with text and links organisers edit; a signed-in home; a
"how it works" guide for the club and for each night, built from the plain-language sentence of each choice the night
uses; and the club's theme (logo, colours, fonts) chosen from the themes the app ships. Later: a banner image, an about
section with venue and map, and editing a theme.

- **For:** visitors and new members; organisers and system admins who set it up.
- **Status: Partly built.**
  - Built: `/` (`src/Hosts/GameKnights.Web/Pages/Home.razor`); welcome content with markdown, links, cost and map link (`GET`/`PUT /club/welcome`, `get_welcome_content`, `set_welcome_content`); theme choice `/admin/theme` (`get_club_themes`, `set_club_theme`); notice, not-found and error pages. Tests: `tests/E2E/WelcomeTests.cs`, `PublicPagesTests.cs`, `ThemeJourneyTests.cs`, `tests/Unit/Membership/WelcomeContentTests.cs`, `ClubThemeContrastTests.cs`.
  - Missing: the night guide `/n/{link}/nights/{nightId}/how` and the club guide `/how-it-works` (no such routes found; R08 not approved); a banner image; previewing a theme in this browser before Save was not verified; theme editing (later).
- **Draws from:** Club page (intro and bullets); Layout and club theme; Game nights (Newcomer guidance, public home page text); Other journeys (First visit); System admin area (Theme, Settings and assistant access); Sign-in and accessibility (When something can't go ahead); Site map (Home, System).

### F26. System admin area: admins, email, import, export, backup and restore

A separate area for the people who own the deployment. They name and remove system admins, set up the club's own mail
account and send a test, import the club's history (for example the old sheet), download a portable copy of the club's
data, and see, take, schedule and restore backups, confirming a restore by typing the club's name.

- **For:** system admins (the owner and people they name).
- **Status: Partly built.**
  - Built: `/admin/people`, `/admin/email`, `/admin/import`, `/admin/export`, `/admin/backups`, `/admin/theme`; tools `list_system_admins`, `add_system_admin`, `remove_system_admin`, `get_email_setup`, `set_email_setup`, `send_test_email`, `import_club_data`, `get_last_club_import`, `export_club_data`, `list_backups`, `take_backup`, `restore_backup`, `get_restore_status`, `get_backup_schedule`, `set_backup_schedule`; last-admin rule (`SystemAdmins.cs:40`, "system-admins-last"); restore needs the club's name (`Backups.cs:61`); writes blocked during restore (`MaintenanceWrites`); default schedule weekly Tuesday, 30 days (`BackupContracts.cs:44`). Tests: `tests/E2E/SystemAdminAreaTests.cs`, `AdminBoardsTests.cs`, `BackupsJourneyTests.cs`, `ImportJourneyTests.cs`, `ImportRealFileJourneyTests.cs`, `ClubExportRoundTripTests.cs`, `ImportExportAccessTests.cs`, `tests/Api/Club/BackupRestoreTests.cs`, `ClubImportTests.cs`, `tests/Integration/BackupTests.cs`, `tests/Unit/Membership/ManageSystemAdminsTests.cs`, `ManageBackupsTests.cs`.
  - Missing or not verified: the canonical tool name `import_club_history` (only `import_club_data` exists); the approved R02 behaviour (named confirmations, self-removal returning the caller to the ordinary home) was not verified; whether backups cover everything "Full recovery" lists (identities, browser subscriptions, outbox and inbox, audit); an `/admin` landing page (open decision).
- **Draws from:** System admin area (all); Navigation (Admin menu); Site map (Admin); Remaining decisions (`/admin` landing page).

### F27. Use the club with your AI assistant

Anyone with an account can connect an AI assistant and do through it what they can do on the screens: see nights, sign
up, nominate, pick games, find their seat; organisers and system admins get their tools too. A page in My account gives
the connection steps and a catalogue of what the assistant can do.

- **For:** account holders, organisers and system admins who use an AI assistant.
- **Status: Built.** Evidence: `src/Hosts/GameKnights.Mcp`, a `.Mcp` project per capability (about 120 tools, listed by `[McpServerTool(Name = ...)]`), `/me/ai-assistant` (`AiAssistant.razor`, with the "Login required" lock). Tests: `tests/E2E/McpJourneyTests.cs`, `McpDiscoveryTests.cs`, `tests/Architecture/ParityTests.cs`.
  - Not verified: the expandable, searchable catalogue generated from the registered tools and the caller's rights.
- **Draws from:** Members, roles and privacy (MCP for account holders, MCP setup on the screens); System admin area (Settings and assistant access); Navigation ("Use with your AI assistant"); Site map (P08).

### F28. Deploy and run your own club's copy

Another club stands up its own copy with one command, opens a one-time setup link to become the first organiser, and
enters the club's name, venue, time zone and defaults in the app. Each deployment has its own sign-in tenant, mail
account and BGG token. Includes what a running club needs: monitoring, backups storage, a privacy notice, a status page
and a support route.

- **For:** self-hosting clubs; the first-run organiser.
- **Status: Partly built.**
  - Built: `Build.ps1`, `Setup-Environment.ps1`, `infra/main.bicep`, `infra/vault.bicep`, `infra/Auth0.ps1`, `infra/environments`; the setup link (`GET /setup/{token}`, `FirstOrganiserLink.cs`); club settings in the app (`ClubSettings.razor`); `docs/environment-setup.md`. Tests: `tests/E2E/FirstRunTests.cs`, `GoLiveImportTests.cs`, `SheetSeedTests.cs`, `tests/Integration/StartingUpTests.cs`, `tests/Unit/Membership/ClubTimeZoneTests.cs`.
  - Missing or not found: a privacy notice page; a status page and support route; `docs/extensions.md` and `tools/New-Extension.ps1` (the contributor guide and scaffold the design names; `tools/` holds only `club-import`); a deploy guide for other clubs beyond `environment-setup.md`. The deploy scripts themselves were not exercised.
- **Draws from:** Purpose and scope (open source); Running a deployment (table); Organiser journey (Set up the club); Main paths (First-run organiser); Technology choices (Deploying a club, Contributing strategies); Other journeys (Moving from the sheet); Releases (5. Open source); Usability study (R4).

### F29. Privacy choices and data rights

Members control who sees their usernames, ratings, notes, collection and play history. A member can leave the club or
delete their account, which removes their data and shows them as "former member" in others' history. Organisers handle
export and deletion requests from a screen, and accounts unused for two years are flagged for deletion.

- **For:** members; organisers as the club's data controller.
- **Status: Partly built.**
  - Built (the visibility rules that exist today): first-name display with surname initial on collision, teach answers private, keep-apart pairs organiser-only, organisers see notification status not addresses. Tests: `tests/E2E/PrivacyTests.cs`, `tests/Integration/PrivacyTests.cs`, `tests/Unit/Scenarios/ScenarioPrivacyTests.cs`, `tests/Api/Selection/TeachAnswerPrivacyTests.cs`, `tests/E2E/SameFirstNameTests.cs`.
  - Missing: per-member privacy settings; delete my account and the PersonDeleted handling; leave the club; a member's data export and the organiser's data-request screen; the inactive-account flag (no code found for any of these).
- **Draws from:** Organiser requirements (not burdened with data); Privacy defaults (table); Data protection (all); Running a deployment (Data protection); Other journeys (Leaving); Settings (Account retention); Releases (2: privacy settings).

---

## 3. Coverage: every design.md heading

"Architecture / built-product spec" means content that describes how the product is or must be built, not a capability to schedule.

| design.md heading (line) | Goes to |
| --- | --- |
| Board Game Night App — Design (1), preamble | Architecture / built-product spec (document status: which design revisions are approved) |
| Purpose and scope (7) | F01–F29 (the in-scope list is the feature index: club page F25; people and roles F02, F03; nights F04, F11; selection modes F16, F15; games F17; library F18; requests F19; for sale F20; host suggestions F19; hover card and ranking F21; table building and analyses F08, F22; play history F23; notifications F13). Out-of-scope list (payments, venue booking, play logging to BGG): Principles P14. "Installs on phones, native apps later": see Unsure 1 |
| Principles (33) | Principles P1–P5 |
| Product goal and first release (43) | Architecture / built-product spec (goal, measures, adoption, riskiest assumptions: product context, not features). First slice and Not yet lists: F01, F02, F04–F10, F13 (first slice); F15, F11, F09 Fairness (second slice); F16, F19, F21, F22 (not yet). See Unsure 2 |
| Organiser requirements (79) | Principles P1, P2, P3, P4, P6, P8; F01, F13 (reminders), F09 (thoughtful tables), F10 (exports), F07 (people see what others want) |
| Personas (98) | Architecture / built-product spec (who the features are for; used in each feature's "For") |
| Member journeys (113) | Features, per moment (rows below) |
| Participant journey (117) | F01 (Join), F02 (profile), F13 (hear), F07, F17, F19, F21 (explore, vote), F10 (get a table, prepare), F11 (change plans), F12 (play), F23 (after) |
| Host journey (134) | F06 (nominate, prepare players), F18 (get ready), F19 (sense demand), F10 (get a table), F11 (handle changes), F12 (play), F23 (after) |
| Organiser journey (150) | F28, F04, F16 (set up), F03, F01 (bring members in), F05 (watch), F08 (build, publish), F11 (manage changes), F12 (game night), F23, F24 (review) |
| Other journeys (166) | F01, F25 (First visit), F11 (Reserve to seat, Host withdraws), F12 (Walk-in), F28 (Moving from the sheet), F03 (Covering a week, No account), F15 (A Sortition week), F29 (Leaving) |
| Current system (180) | Architecture / built-product spec (the sheet being replaced). Its "features the app must keep" map to F17, F08, F11, F23, F24, F18, F06 |
| Domain model and boundaries (202) | Architecture / built-product spec; Principle P5. Club night history: F23. Yearly summary: F24 |
| Glossary (270) | Architecture / built-product spec (vocabulary) |
| Use cases (323) | Architecture / built-product spec |
| Extension points (327) | Principle P10; Architecture / built-product spec (strategy parts, scope, driven ports). The table's rows map to F15, F16 (host selection, game offering, participant choice, modes), F08 (table building), F09 (placement rules), F19 (host suggestions), F21 (ranking), F22 (analyses), F13 (channels), F17 (game reference), F18 (collection import), F20 (sale listing sources) |
| Two options at every extension point (393) | Principle P10; gaps closed by F15, F16, F19, F21, F18, F20, F17 (second game reference), F02 (second sign-in) |
| Running a deployment (418) | F28; Principles P11, P15; F29 (data protection row); F16 (club settings row) |
| System admin area (433) | F26; F25 (Theme); F27 (assistant access); F14 (message after a restore) |
| Selection modes (480) | F16; F05 (Phases); F08 (Per game night: table building strategies) |
| Democracy (501) | F06 (Host call), F07 (Vote), F08 (Build tables), F11 (After publishing), F04 (Register) |
| Sortition (521) | F15 |
| Ranked choice (539) | F07 |
| Host suggestions (554) | F19 |
| Settings (569) | F16 (the settings model), with rows owned by F05, F06, F07, F08, F09, F11, F12, F15, F22, F29 |
| Possible presets (608) | F16 (later presets) |
| Games, library, hover card and ranking (620) | F17 (BGG integration, game details), F07 (game-finder filters, offered games), F18 (library, sync, want to play, copies, no BGG account), F19 (requests), F20 (For sale), F06 (copies, player counts, fitting the night, teaching), F21 (hover card, ranking algorithms) |
| Table building (721) | F08; Principle P14 (no free-text comments); F09 (placement rules replace per-strategy rules) |
| By hand (758) | F08 |
| Borda (762) | F08 |
| STV (771) | F08 |
| Players claim seats (782) | F15 |
| Placement rules (786) | F09 |
| Analyses and forecasts (840) | F22; F08 (what the Build tables screen keeps from the sheet's Admin tab) |
| Information architecture (858) | Architecture / built-product spec; Principle P13 |
| Navigation: layout C (867) | Architecture / built-product spec (menus and routes). Behaviour inside it: F02 (sign-out), F04 (current night first), F13 (browser subscription revoked on sign-out), F27 (assistant page reachable only from My account) |
| Site map (899) | Architecture / built-product spec (page inventory); each row belongs to the feature that owns the page. The organiser-role defect noted there: F03 (appears fixed in code) |
| Main paths by persona (931) | Architecture / built-product spec; F01, F28 (first-run organiser) |
| Club page (955) | F25; F18 (Library view); F23 (Past nights view) |
| Layout and club theme (971) | F25 (theme choice); Principle P12 (theme roles); Architecture / built-product spec (roles table, theme folder, status colours) |
| Game nights, attendance and reserves (1001) | F04 (series end, per-night values, calendar exceptions, one-off nights), F01 (club link), F25 (newcomer guidance, public home page), F11 (capacity, Going/Maybe, reserve list, day-of cut-off), F12 (guests, standing open table, check-in, no-shows), F05 (too few hosts, phase control) |
| Members, roles and privacy (1039) | F03 (roles, member management, audit), F01 (joining, name-only identity), F02 (sign-in, notifications email), F27 (MCP), F29 (privacy defaults, data protection), F09 (keep-apart, sit-with), F25 (when something can't go ahead); Principles P6, P7, P8, P12 |
| Notifications and scheduling (1098) | F13; F14 (organiser messaging); F04 (recurrence, calendar); F05 (phase timers) |
| Technology choices (1116) | Architecture / built-product spec; Principle P9. Deploying a club and Contributing strategies: F28 |
| Test strategy (1250) | Architecture / built-product spec; Principle P13 (approval-to-commit workflow, definition of done) |
| Usability study plan (1281) | Architecture / built-product spec (validation plan, not a capability). See Unsure 3 |
| Running cost (1296) | Architecture / built-product spec; Principle P15 (BGG licence, free and open source) |
| Difficulty, releases and risks (1323) | Architecture / built-product spec (release grouping is ignored on purpose; slices are decided later). Each item named in the releases is covered by a feature above. "Later" items: see Unsure 4. Risks: mitigations sit in F17, F18, F10 (seat explanation), F15 (ticket counts) |
| Remaining decisions (1348) | Open decisions attached to features: F11 and F29 (confirm proposed rules, retention), F28 (storage alert), F17 (second game reference), Principles P2 (ratification wording), F24 (yearly summary), F23 and F18 (club night history, library measures), F12 (standing open table), F15 (raffle tickets), F20 (For sale and BGG), F26 (`/admin` landing page), F03 (organiser role checks), F04 (series under Nights), F09 (R09), F25 (home page tiles), Architecture (module name Seating or Tables; pending visuals R03–R24, C01) |

---

## 4. Content I was unsure how to place

1. **Installable phone app and native apps.** "One responsive app that installs on phones, with native iOS and Android apps later" (Purpose and scope; Technology choices; Notifications Channels; Releases 4). A web manifest and a push service worker exist (`App.razor:11`, `wwwroot/push.js`), so the installable part looks present. I treated responsive and installable as Principle P12 and did not make "native apps" a feature. It could be a small feature of its own ("Install the app on your phone", with the install prompt iPhone push needs).
2. **Product goal, measures and adoption plan.** The measures (share voting in the app, organiser's time to publish, share seated at a top 3) and the parallel run are not features, but "share seated at a top 3" and "swaps after publishing" need the app to report them. I left them as context; a "measure the outcome" feature may be wanted.
3. **Usability study plan and golden-master replay of past sheet weeks.** Validation work, placed under architecture. `tests/Integration/GoldenMasterTests.cs` exists.
4. **"Later" one-liners with no home:** special game nights (trips, conventions) with no selection mode, placed under F04 only by association; an offline table list for poor signal at the venue, nearest F10; what-if previews, placed in F22.
5. **Night settings change and proxy sign-up have tools but no screen** (`change_night`, `sign_up_for_member`; `src/GameNights/README.md` says both wait on designs). I counted them inside F04 and F07, not as separate features.
6. **Organiser dashboard.** No feature of its own: its content is split across F05 (where the night stands), F13 (WhatsApp reminder) and F02 (names claimed).
7. **Help on every screen** is listed as a principle as instructed, but the two guide pages (night guide `/how`, club guide `/how-it-works`) are concrete pages; I put them in F25.
8. **Co-organisers and handover** ("at least two organisers", mark away, auto-publish when no one acts) is split between F03 and F08; it could be one small feature.
9. **Module layout differs from the design:** `src/` has no Games, Tastes or PlayHistory capability (Games lives in Library) and has a Stats capability the design's module table does not list. This is architecture, not a feature, but the design's "ten modules" no longer describes the code.

Also seen, unrelated to the task and left untouched: an untracked file `System.Collections.Specialized.OrderedDictionary` (178 KB, created 14/12/2026 18:06) in the repository root, which looks like accidental output from a script.
