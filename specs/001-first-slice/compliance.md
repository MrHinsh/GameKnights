# First slice: what is built against the spec

> Historical audit, not the current delivery baseline. Its dated results are preserved; later
> approvals and implementations supersede status claims below. See [reconciliation.md](reconciliation.md)
> and the current journey acceptance evidence. No results here establish a pass for the current revision.

Audit date: 2026-12-09. Read-only check of the working tree against `specs/001-first-slice/spec.md`
(working-tree version, which holds uncommitted 2026-12-09 decisions; HEAD's spec is 130 lines
shorter and lacks most of the 2026-12-09 sessions) and the "First slice (proposed)" paragraph of
`docs/archive/design.md` (working tree; HEAD still says "Open link ... invite link" and "one weekly game
night"). Ticks in `tasks.md` were not trusted: every status below comes from the code.

Status meanings: **Built** = code, a test that proves it, and reachable on a screen and through the
API. **Partial** = some of that is missing (named). **Not built**. **Contradicts** = the code does
something the spec now rules out. **Deferred** = the spec itself puts it in a later release.

## Build and tests

- `dotnet build GameKnights.slnx`: succeeded, 0 warnings, 0 errors.
- `dotnet test GameKnights.slnx`: 234 passed, 0 failed (Unit, Architecture, Property, Integration,
  E2E). Exit code 8 because Perf ran zero tests (known).

## Summary

Functional requirements (66):

| Status | Count |
| --- | --- |
| Built | 14 |
| Partial | 24 |
| Not built | 19 |
| Contradicts | 7 |
| Deferred by the spec | 2 |

User story scenarios (46): Built 18, Partial 8, Not built 15, Contradicts 5.
Success criteria (7): none can be shown met yet; SC-001 has an automated stand-in.

The club link side (join, register, vote, nominate without an account, cookie, reset, organiser
roles, merge) is in good shape. The organiser side of the weekly cycle is not: game nights can only
come from the seed data, phases close at times fixed in code, and table building is still the old
"score the votes, then pick the games" model rather than By hand and Borda as table building
strategies.

### Top blockers for running a real SSBG Monday night end to end

1. **Closed (a408d79, 94597c4).** **No way to create a game night or series in the app** (FR-008, FR-009). `ScheduleGameNight`
   exists (`GameNightsApplication.cs:62`) but only `SampleClub.cs` and `SheetClub.cs` call it; there
   is no endpoint, screen or series entity, and no next night opens on its own.
2. **Closed (a408d79, 94597c4).** **Phases close at hard-coded times and the organiser cannot close, extend or reopen them from a
   screen** (FR-009, FR-010). `PhaseTiming` closes the host call 5 days and voting 4 days before the
   night (`Phase.cs:148-178`); the spec forbids any coded close time and makes manual close the
   default. `ControlPhases` (`SelectionApplication.cs:349-379`) has no API route or button.
3. **Closed (a408d79).** **Registration is refused at a capacity nobody set** (FR-011). Capacity defaults to tables x
   average table size (`GameNightsApplication.cs:72`) and `GameNight.Register` refuses with "Sorry,
   this game night is full" (`GameNight.cs:65-68`). SSBG would turn people away.
4. **Mostly closed (43eab9c): draft comparison, per-night games and points still open.** **Build tables is not the screen the spec describes** (FR-019, FR-021, FR-022, FR-041). One
   button "Decide the games that run" scores votes with the club's Borda or STV and caps the games at
   the venue's tables (`Seating.razor:33`, `GamesThatRunTests.No_more_games_than_tables_best_scored_first`).
   The organiser cannot pick games By hand, set the number of games, open Voters by game, or get a
   Borda seating draft in rounds. Seating itself (drag, buttons, publish, republish) works.
5. **Closed (07a603c).** **No paper fallback** (FR-030): no CSV or printable export of registrations or tables.
6. **Deployment and first run are unproven** (FR-034 to FR-036): setup link route exists, but there
   is no in-app club details step, the BGG token is not stored encrypted, and no first-deploy test.
7. Lesser, but in the slice: host default picks, "no" marks, tutorial link, teaching choice, teach
   answers, newcomer flag, the four placement rules, help on every screen, search and filters.

## Club link and identity

| Req | What it says (short) | Status | Evidence (file:line, test) | Missing |
| --- | --- | --- | --- | --- |
| FR-001 | One club link: full attendee system, every upcoming night, no account | Built | `OpenLinkEndpoints.cs:23-84`, `GameNightPage.razor:1-2`; E2E `The_one_club_link_lists_every_night_and_a_newcomer_registers_for_two_votes_on_one_and_nominates_on_another` | - |
| FR-001c | Cookie bound to link version; bare address shows "get the link" | Built | `AttendeeCookie.cs:45,96-108`, `Home.razor`; E2E `With_no_cookie_and_no_link_the_home_page_says_to_get_the_link_and_shows_no_nights`, `Resetting_the_club_link_stops_the_old_link_and_the_cookie_it_set` | - |
| FR-001b | Account-only features shown locked, "Login required" | Partial | `GameNightPage.razor:228-236` (three fixed tiles) | No shared component (T150), not on other screens, no test |
| FR-001a | Duplicate name needs initial or nickname | Built | `DisplayNameTests.A_name_already_used_is_refused_and_asks_for_an_initial`, `Adding_an_initial_makes_the_name_distinct` | - |
| FR-002 | Register in no more steps than the sheet | Built | E2E `A_newcomer_adds_their_name_and_picks_in_under_60_seconds_and_everyone_sees_them_live` | - |
| FR-003 | Account holders' entries changed only by them or an organiser | Built | `OpenLinkTests.An_account_holder_is_refused_on_the_club_link` | - |
| FR-004 | Organisers see, copy and reset the link | Built | `MemberEndpoints.cs:25-27`, `Members.razor`; `ClubLinkTests.Resetting_makes_the_old_link_stop_working_and_is_audited`, E2E `An_organiser_sees_the_club_link_and_resets_it` | - |
| FR-005 | Email code, Google, Microsoft; no passwords | Partial | `Auth0SignIn.cs:76-102` (Auth0 hosted login), `Auth0.ps1` | Methods depend on tenant set-up; no test that email code works; only development sign-in is exercised |
| FR-006 | Link is invite; "Sign in instead"; organiser adds name-only, proxies, merges | Partial | `/join/{link}` `MemberEndpoints.cs:44`; `OrganiserOverrides.cs:26-46`; E2E `A_new_person_joins_through_the_club_link_and_an_organiser_merges_a_name_only_member_into_them` | No organiser proxy nomination for another member (`NominationEndpoints.cs` nominates as the caller only) |
| FR-007 | Store only name, or name and email | Partial | `Person.cs` | No test |

## Game night and phases

| Req | What it says (short) | Status | Evidence | Missing |
| --- | --- | --- | --- | --- |
| FR-008 | Club defaults, any number of series, one-off nights | Built (a408d79, 94597c4) | Series, one-off nights, club defaults: API, screens /organiser/series, /organiser/nights/new, /organiser/club, MCP `SchedulingTools`, `ClubDefaultsTools`; `SchedulingJourneyTests`, `SeriesJourneyTests` | Series repeat weekly only; board 11 mode, table building, points and placement sections |
| FR-009 | Next night opens itself; close by organiser (default) or schedule; no coded close time | Built (a408d79) | `PhaseTiming` removed; phases close by hand unless scheduled; next night of a series opens itself; time-travel tests | - |
| FR-010 | Close, extend, reopen; skip, cancel, move | Built (94597c4; 547651a: a reopened phase is not announced again) | Night control screen, `/api/game-nights/{id}/phases/{kind}/...`, MCP phase tools; `SchedulingJourneyTests`, `PhaseTests.A_reopened_phase_is_not_announced_again` | No notices to people when a night is cancelled or moved (T072); unskip does not restore a cancelled night |
| FR-011 | No capacity by default; refuse only at a set limit | Built (a408d79) | Capacity is optional (`int?`); no refusal without a limit | Optional club attendee limit setting (T145) |

## Nominations

| Req | What it says (short) | Status | Evidence | Missing |
| --- | --- | --- | --- | --- |
| FR-012 | Up to N, by name or BGG link, preferred; name-only via link; organiser proxy | Partial (208edf6: no game is preferred until the host marks one; `NominationTests.No_game_is_preferred_until_the_host_says_so_and_at_most_one_is`) | `OpenLinkEndpoints.cs:66-84`, `LinkHostCall.razor`, `GamesApplication.cs:41` (BGG link); `NominationTests.A_host_may_nominate_up_to_the_limit_and_no_more`, `The_limit_is_the_clubs_setting`; E2E `A_host_nominates_up_to_the_limit_and_sees_BGG_details` | Organiser nominating for another member, marked as proxy; T149 not ticked though largely built |
| FR-012a | Tutorial link per game, on page and table | Not built | no `Tutorial` anywhere in `src/` | T151 |
| FR-012b | Teaching choice per nomination | Not built | no `Willing to teach` in `src/` | T166 |
| FR-013 | Image, players, best, time, weight, rating, BGG link; mechanisms and description on hover | Partial | `GameCard.razor:9-33`; `BggAdapterTests.A_game_has_players_best_count_time_weight_rating_and_image` | Mechanisms and description not cached or shown (T096) |
| FR-014 | Gentle hint past closing time; teach allowance only for "Willing to teach" | Contradicts | Spec: allowance "added only when the host is 'Willing to teach'". Code adds it always: `Game.cs:56-61`; test `PlayingTimeFitTests.Fits_when_playing_time_and_teaching_fit_before_closing`; shown as a warning `GameCard.razor:28` | Teaching choice, hint wording (T167) |
| FR-015 | Withdraw or swap until voting closes; votes move to next choice | Built | `SelectionApplication.cs:257-275`; `NominationTests.Withdrawing_a_game_moves_lower_votes_up`, `BallotTests.Withdrawn_games_drop_out_so_later_choices_move_up` | Swap is withdraw then nominate |

## Voting

| Req | What it says (short) | Status | Evidence | Missing |
| --- | --- | --- | --- | --- |
| FR-016 | Rank up to K, OK or no, by drag and buttons | Partial | `EditPicks.razor:26-31`; `BallotTests.No_more_than_the_rank_limit`, `A_game_has_only_one_state` | Screen saves `BallotInput(Picks, Ok, [])`: no "no" marks; no drag ranking (T094) |
| FR-016d | Optional "Needs a teach" / "Knows the game" per listed game | Not built | none | T169, T170 |
| FR-016e | Play data offer | Deferred | spec: later releases | - |
| FR-016a | Host picks default to own nominations | Not built | none | T097 |
| FR-016c | Host sees points for own games only | Not built | none | T146 |
| FR-016b | Voting only collects ballots; Selection chooses no games | Contradicts | Spec: "Seating owns the games that run, and Selection publishes no chosen games." Code: `Scorer` and `ChooseGamesThatRun` in Selection `SelectionApplication.cs:413-458`, publishing `GamesChosen` `SelectionContracts.cs:135` | T135 |
| FR-017 | Change votes until voting closes | Built | `SelectionApplication.cs:181`; `BallotTests.A_ballot_can_be_changed_again` | No test of the closed refusal |
| FR-018 | Everyone's picks, per-game rankers, live; own row first; searchable; hosts marked | Partial | `GameNightPage.razor:160-177`, `GameCard.razor:25`, `LiveRankedCounts.cs`; `PublishRankedCountsTests.Saving_votes_publishes_counts_only_for_every_offered_game` | Rows sorted by first name (`GameNightPage.razor:160`), not own row first; no search; hosts not marked (T098) |
| FR-018a | Search, filter, sort offered games | Not built | none | T095 |

## Table building

| Req | What it says (short) | Status | Evidence | Missing |
| --- | --- | --- | --- | --- |
| FR-019 | Night offers strategies; Democracy default By hand, Borda and STV offered (STV in slice 1, decided) | Built (43eab9c, 1220743) | `src/Seating/TableBuilding/` By hand, Borda, STV; Build tables strategy picker; MCP `choose_table_building_strategy`, `propose_tables`; `TableBuildingTests`, `StvTableBuildingTests`, `SeatingJourneyTests` | Strategy default per club on /organiser/club (board 11) |
| FR-019a | Every strategy gives an adjustable draft; run several and compare; audited with seed | Not built | no `TablesBuilt`, no drafts | T134 |
| FR-019b | STV quota = host's max players, whole people, seeded draw | Built (43eab9c) | TableBuilding STV: quota max players, whole-person surplus, seed recorded in TablesBuilt audit; `StvTableBuildingTests` | Old `Selection/VoteScoring/Stv` project still registered, unused |
| FR-020 | Same result whatever ballot order; seeded draws | Partial | `tests/Property/ScoringProperties.cs` (scoring only) | Table building order-independence (T137) |
| FR-021 | Games and seats decided together; organiser sets number of games; table limit optional | Contradicts | Spec: "Neither the number of hosts nor the venue's number of tables fixes it." Code: `GamesThatRunTests.No_more_games_than_tables_best_scored_first`, `night.Tables` passed in `SelectionApplication.cs:446-448`. One game per host is right: `A_host_runs_only_their_preferred_game_when_both_qualify` | T145 |
| FR-021a | Points per rank: club default, night customisable, snapshotted | Partial | `BordaTests.The_club_can_change_the_weights` | Per-night change and snapshot (T136) |

## Seating and publishing

| Req | What it says (short) | Status | Evidence | Missing |
| --- | --- | --- | --- | --- |
| FR-022 | Build tables screen: games, unseated, points, Voters by game, number of games, teach, rule warnings | Partial | `Seating.razor:30-73`, `SeatingEndpoints.cs:21-36` | Voters by game, number of games, teaching, rule warnings, unsatisfied list (T140) |
| FR-022a | Other owners beside oversubscribed game | Deferred | spec: with the library | - |
| FR-022b | Newcomer flag, automatic and organiser-set | Not built | no `Newcomer` in `src/` | T152 |
| FR-023 | Drag and buttons; host at own game; no table over max | Built | `Seating.razor:57-96`, `MoveTo.razor`; `SeatingPlanTests.Each_host_sits_at_their_own_table`, `No_table_takes_more_than_its_maximum` | - |
| FR-024 | Draft until Publish; preview; republish tells only changed | Built | `Seating.razor:100-141`; `SeatingPlanTests.Tables_stay_a_draft_until_published`, `Changes_after_publishing_stay_a_draft_and_republishing_tells_only_people_whose_seat_changed`; E2E `Seat_publish_and_republish_tells_only_people_whose_seat_changed` | - |
| FR-025 | Warn about unseated, below minimum, hard-rule breaks; never block | Partial | `SeatingPlanTests.Publishing_warns_about_unseated_people_and_tables_below_minimum_but_still_publishes` | Hard-rule warnings |
| FR-026 | Published tables read-only, first names, no sign-in | Partial | `GameNightPage.razor:129-139`; E2E `A_tampered_club_link_shows_no_tables` | Spec still says "signed, expiring" link; design now puts tables on the club link, which does not expire. Spec text to reconcile |
| FR-027 | Organisers change any registration, vote, host or seat any time | Partial | `OrganiserOverrides.cs`, `SeatingEndpoints.cs:38-41`; `SeatingPlanTests.An_organiser_can_change_a_tables_host_and_limits` | No screen for registration or vote overrides; no test for `OrganiserOverrides` |
| FR-027a | Organisers cannot open or change another member's settings (withdrawn 2026-12-10, NM-35; removal T243, earlier build T154) | Built (removed) | `tests/E2E/MembersBoardTests.cs` | T243 |
| FR-027b | Sign-in is the Auth0 identity, shown read-only; emails go to a separate notifications email the member changes, defaulting to the sign-in email (decided 2026-12-11; NM-39 open) | Not built | none | T251 |

## Placement rules

| Req | What it says (short) | Status | Evidence | Missing |
| --- | --- | --- | --- | --- |
| FR-043 | Placement rules extension point; organiser on/off and order | Not built | no `PlacementRule` in `src/` | T157, T158 |
| FR-044 | Each rule: kind, check, own data and admin page | Not built | none | T157 |
| FR-045 | Strategies apply rules; unsatisfied listed | Not built | none | T159 |
| FR-045a | Organiser overrides any rule, audited | Not built | none | T160 |
| FR-046 | Keep-apart pairs, Newcomers off heavy games, Newcomers at teaching tables | Not built | none | T161-T163 |
| FR-046a | Players who need a teach at teaching tables | Not built | none | T171 |

## Reminders and export

| Req | What it says (short) | Status | Evidence | Missing |
| --- | --- | --- | --- | --- |
| FR-028 | Emails per phase with direct link; members turn types off | Built | `Messages.cs:6-116`, `NotificationsApplication.cs:44-144`, `EmailChannel.cs`, `Channels.razor`; `MessageRulesTests.A_member_who_turned_a_message_off_does_not_get_it`, `The_first_publish_tells_people_tables_are_published_and_later_ones_that_their_seat_changed` | "Closes soon" is always sent because every close is scheduled today (see FR-009) |
| FR-029 | WhatsApp reminder with club link and deadline | Partial | `DashboardScreen.cs:84`, `DashboardEndpoints.cs:15`, `Dashboard.razor:49-53` | No test |
| FR-030 | CSV and printable export | Built (07a603c; 1a27661: the printed sheet has names and picks only, the CSV keeps sign-up time and channel) | `Csv.cs`, `ExportsScreen.cs`, `/exports/registrations.csv`, `/exports/tables.csv`, `PrintNight.razor`, MCP `export_*_csv`; `CsvExportTests`, `ExportJourneyTests` | - |

## Deployment, settings and seams

| Req | What it says (short) | Status | Evidence | Missing |
| --- | --- | --- | --- | --- |
| FR-034 | One command creates Azure and deploys; answers saved | Partial | `Setup-Environment.ps1`, `infra/main.bicep`, `Build.ps1` | Not verified; T080, T083, T084 unticked |
| FR-035 | One-time setup link, first organiser, then dead | Partial | `/setup/{token}` `FirstOrganiserLink.cs:20-45` | Club details step in the app; no test (T086, T088) |
| FR-036 | All settings in the app; BGG token encrypted | Partial | Theme only, `MembershipApi.cs:25` | Venue, time zone, series, BGG token screens; encryption (T087) |
| FR-037 | Host player range and expansions | Built (6697f29: BGG's range is the default, not a limit; removing an expansion keeps the range) | `NominationExpansionTests`, `NominationTests.Players_default_to_the_BGG_range`, `A_host_may_offer_more_or_fewer_players_than_BGG_says`; `GameCard.razor:10` | Whether a host may change range or expansions after voting closes: open (B23) |
| FR-038 | Shared layout, two themes, organiser chooses | Partial | `Dashboard.razor:70-83`, `MembershipApi.cs:22-25` | No contrast check (T099); no test |
| FR-039 | Any selection mode per series and night, snapshotted | Partial | `Modes/Democracy/Democracy.cs:14` | Per series and night choice, snapshot (T100, T101) |
| FR-040 | Every extension point resolved by name from the night's snapshot | Partial | `OptionTests.Capabilities_resolve_options_only_through_their_slot_registries` | Resolved from club settings, not the night's snapshot; no table building, placement rule, host suggestion, ranking or analysis seams (T108-T111) |
| FR-041 | Run any strategy, compare with analyses, adopt | Not built | none | T109, T134 |
| FR-042 | Make organiser, step down, keep two | Built | `MemberEndpoints.cs:36-39`, `Members.razor`; `RoleChangeTests` (6), E2E `An_organiser_makes_a_member_an_organiser_who_can_then_open_the_dashboard` | - |

## Audit, privacy, accessibility, help

| Req | What it says (short) | Status | Evidence | Missing |
| --- | --- | --- | --- | --- |
| FR-031 | Every link change, proxy, override, phase and settings change audited | Partial | `IAuditableEvent` on registration, nomination, vote, seat, link, role, settings events; `WriteAuditTrail` `MembershipApplication.cs:210`; `ClubLinkTests...is_audited`, `RoleChangeTests...audited` | No test that link votes, proxies or seat overrides reach the trail | Audit viewer built (25e3582): `/organiser/audit`, `GET /api/audit`, MCP `get_audit_log`; no test yet that club-link votes, proxy changes and seat overrides reach it. |
| FR-032 | Votes open; link can change any name-only person's picks, never an account holder's | Built | `GameCard.razor:25`; `OpenLinkTests.An_account_holder_is_refused_on_the_club_link` | - |
| FR-033 | WCAG 2.2 AA; button for every drag | Partial | `MoveTo.razor` | No accessibility checks (T078) |
| FR-033a | Plain-language help on every screen | Not built | no help area | T153 |

## User story scenarios

| Req | Status | Evidence / missing |
| --- | --- | --- |
| US1-1 register by name | Built | E2E `A_newcomer_adds_their_name_and_picks_in_under_60_seconds_and_everyone_sees_them_live` |
| US1-2 pick name from list | Built | `GameNightPage.razor:438`; E2E `The_one_club_link_lists_every_night...` |
| US1-3 rank, OK or no | Partial | No "no" marks on screen |
| US1-4 link changes audited "open link" | Partial | Channel recorded (`SelectionApplication.cs:166-171`); no test of the audit entry |
| US1-5 account holder's entries refused | Built | `OpenLinkTests.An_account_holder_is_refused_on_the_club_link` |
| US1-6 refused after voting closes | Partial | `SelectionApplication.cs:181`; no test |
| US1-7 teach answer | Not built | - |
| US2-1 open Build tables, nothing chosen, points, Voters by game | Not built | Screen has scores only, no Voters by game |
| US2-2 Borda points and draft in rounds | Contradicts | Points right (`BordaTests.Ranks_score_3_2_1_and_OK_half_and_unmarked_nothing`); no seating draft in rounds, games capped by tables |
| US2-3 By hand: pick a game and host | Not built | - |
| US2-4 seat from unseated, host at own, max kept | Built | `SeatingPlanTests` |
| US2-5 warn but publish | Built | `SeatingPlanTests.Publishing_warns...` |
| US2-6 draft unseen until Publish | Built | `SeatingPlanTests.Tables_stay_a_draft_until_published` |
| US2-7 republish tells only changed | Built | E2E `Seat_publish_and_republish_tells_only_people_whose_seat_changed` |
| US2-8 tables on link, first names | Built | `GameNightPage.razor:129-139`; E2E `Seat_publish_and_republish...` |
| US2-9 compare drafts, adopt | Not built | - |
| US2-10 STV warning on 3 ranks | Built | STV warns when a night allows 3 ranks or fewer (43eab9c) |
| US2-11 to US2-14 placement rules | Not built (4) | - |
| US3-1 nominate by name or link, details, hover | Partial | No mechanisms or description |
| US3-2 fourth refused | Built | `NominationTests.A_host_may_nominate_up_to_the_limit_and_no_more` |
| US3-3 one game per host, preferred wins | Built | `GamesThatRunTests.A_host_runs_only_their_preferred_game_when_both_qualify` (lives in Selection, to move) |
| US3-4 withdrawn game's votes move | Built | `NominationTests.Withdrawing_a_game_moves_lower_votes_up` |
| US3-5 gentle time hint | Contradicts | Warning with allowance always added |
| US3-6 nominate via link, audited "open link" | Partial | Built and E2E-tested; no audit test |
| US3-7 organiser proxy nomination | Not built | - |
| US3-8 "Login required" | Partial | Club link page only |
| US3-9 tutorial link | Not built | - |
| US3-10 teaching choice | Not built | - |
| US4-1 join by name, see every night | Built | E2E `A_new_person_opens_the_club_link_joins_with_just_a_name_and_lands_on_the_nights` |
| US4-2 sign in with emailed code | Partial | Delegated to Auth0; untested |
| US4-3 merge | Built | `MergeTests` (8); E2E `A_new_person_joins_through_the_club_link_and_an_organiser_merges...` |
| US4-4 reset link | Built | E2E `Resetting_the_club_link_stops_the_old_link_and_the_cookie_it_set` |
| US4-5 make organiser | Built | E2E `An_organiser_makes_a_member_an_organiser_who_can_then_open_the_dashboard` |
| US4-6 keep two organisers | Built | `RoleChangeTests.With_two_organisers_neither_can_step_down` |
| US5-1 phase emails with link | Built | `MessageRulesTests.Each_phase_message_has_its_kind` |
| US5-2 copy WhatsApp reminder | Partial | Built; no test |
| US5-3 message type off | Built | `MessageRulesTests.A_member_who_turned_a_message_off_does_not_get_it` |
| US6-1 next night opens per series | Not built | - |
| US6-2 scheduled close within a minute; manual close default | Contradicts | Minute worker closes on coded times (`AdvanceDuePhases` `SelectionApplication.cs:385`, E2E `The_minute_worker_can_run_a_tick`); no manual-close default |
| US6-3 skip, cancel, move notify | Not built | Events only |
| US6-4 no capacity by default | Built | See FR-011 |
| US7-1 export registrations | Built | See FR-030 |
| US7-2 export tables | Built | See FR-030 |

## Success criteria

| Req | Status | Evidence / missing |
| --- | --- | --- |
| SC-001 register and vote under 60 s on a phone | Partial | Automated stand-in E2E `A_newcomer_adds_their_name_and_picks_in_under_60_seconds...`; no phone timing |
| SC-002 tables for 50 in under 20 minutes | Not shown | Needs By hand and Borda drafts first |
| SC-003 80% use the app two weeks running | Not shown | Parallel run not started |
| SC-004 whole cycle with no sheet fallback | Not shown | Blocked by the top blockers |
| SC-005 points match Vote Stats | Partial | `BordaTests` match the values; golden master against past weeks not built (T079) |
| SC-006 100% of link, proxy, override changes audited | Partial | See FR-031 |
| SC-007 rated as easy as the sheet | Not shown | Poll not in the app |

## Edge cases

| Case | Status | Evidence / missing |
| --- | --- | --- |
| Same name twice | Built | `DisplayNameTests` |
| Host's game doesn't run, seated by own votes | Partial | Host goes to unseated list; no Borda seating by votes |
| Two hosts, same game | Built (old model) | `GamesThatRunTests.Two_hosts_of_the_same_game_both_run_when_support_covers_both_tables` |
| Registered, never voted: unseated | Built | Everyone not seated is on the unseated list (`SeatingPlanTests.Seating_a_person_takes_them_off_the_unseated_list`) |
| BGG slow or down | Partial | `BggAdapterTests.A_failing_BGG_surfaces_as_an_http_error_so_callers_can_say_try_again`; no test that cached games still nominate |
| Organiser change after deadline or publish | Partial | Seats yes (`SeatingPlanTests.Changes_after_publishing...`); phases lock after publish (`Phase.cs:136`) |
| Link leaks, reset | Built | `ClubLinkTests.Resetting_makes_the_old_link_stop_working_and_is_audited` |
| Too few nominations alert | Not built | - |
| More hosts than tables | Contradicts | Games capped by tables, organiser cannot change it |
| Building a second time is another draft | Not built | Re-choosing replaces tables (`SeatingPlanTests.Choosing_the_games_again_keeps_seats_at_tables_that_still_run`) |
| STV drop-outs | Deferred | Feature 002 (STV itself is in slice 1) |
| Host never opens vote screen: defaults stand | Not built | No host defaults |
| Filters match nothing | Not built | No filters |
| Fewer than two organisers | Built | `RoleChangeTests` |
| Newcomer false positive | Not built | No newcomer flag |
| Placement rule cases (4) | Not built | No placement rules |
| Teach answer cases (3) | Not built | No teach answers |

## Tasks ticked but not built, or built differently

- **T019** (capacity on GameNight): reworked in a408d79; capacity is optional, no refusal without a limit (FR-011).
- **T020** (phase deadlines on GameNightOpened): reworked in a408d79; no coded close times (FR-009).
- **T038, T042** (old STV in Selection): replaced by TableBuilding STV in 43eab9c (T143); the old project remains registered but unused.
- **T042, T043** (vote scoring and "choose the games that run" in Selection): built; contradicts FR-016b and FR-021 (rework T132, T135 open).
- **T048** (organiser seating screen with scores): built as the old screen; FR-022 needs T140.
- **T052** (playing-time fit warning): built with the allowance always added; now contradicts FR-014 (T167 open).
- **T060** (Auth0 email OTP, Google, Microsoft): code is there; the sign-in methods themselves are tenant set-up and untested.
- **T061** ("invite links"): superseded; the club link is the invite link (T174), which is built.
- **T067** (WhatsApp reminder): built, but no test.
- **T092/T093** (themes): built; contrast check (T099) is not.

## Built but not ticked

- **T149** (hosts need no account): club link host call and nominations are built and E2E-tested (`LinkHostCall.razor`, `OpenLinkEndpoints.cs:66-84`); organiser proxy nomination is the gap.
- **T071** (advance due phases, minute worker): `AdvanceDuePhases` and the worker exist and run (`The_minute_worker_can_run_a_tick`), but on coded times.
- **T072** (close, extend, reopen): domain and use case built (`SelectionApplication.cs:349-379`); no route or screen.
- **T085** (setup link): `/setup/{token}` built in `FirstOrganiserLink.cs`, token from Key Vault via `Setup-Environment.ps1`.
- **T080, T083, T084** (Bicep, setup and deploy targets): `infra/main.bicep`, `infra/vault.bicep`, `Setup-Environment.ps1` exist; not verified here.
- **T150** ("Login required"): partly, three locked tiles on the club link page only.

## Built beyond the spec, removed or changed (club-import, 2026-12-09)

From the triage of what was built that the spec does not ask for. Each change has its tests.

- Import (P13): never applies the file's club settings; the preview and the 20 MB limit stay (99f6093). The page marks itself live only once its file box is wired (0b9930d).
- Build tables (P22, A8): no Save draft button or `save_tables_draft` tool; every change is already saved (8dbcf04).
- Phases (B20): a reopened phase sends no second open or closed message (547651a).
- Nominations (B25): no game is preferred until the host marks one (208edf6). Player range (B23): BGG's range is a default, not a limit (6697f29).
- Membership (B5): the Suspended state nothing could set is gone, with migration `NoSuspendedStatus` (7e7dba8).
- Ballots (B21): a ballot with no ranked game is accepted (8023b60).
- Seating (B29): seating someone who hasn't signed up signs them up, by proxy (a7dad08; `LatecomerSeatingTests`).
- Print the night (P24): no sign-up time or channel on paper (1a27661).
- Infra (I12): the site no longer gets the right to write blobs (1c0b9a1).
- Architecture: `ArchitectureStyleTests` proves Screaming Architecture, Hexagonal cores and Modular Monolith references; a breach fails the build (d424f42).
- Not changed, waiting on Martin: A6/A7 (current-night addresses: Build tables and Nominate games need a way to choose the night), B9 (built-in defaults: needs first-run questions), I13 (SQL Server beside SQLite).
## Changed 2026-12-10 (Phase 20, part A)

| Item | Status | Where | Tests |
| --- | --- | --- | --- |
| FR-050 system admin role (T212) | Partial: first run gives it; a club set up before gets it for its earliest-joined organiser; `GET /api/me` and `who_am_i` say so. Naming another system admin is not built (NM-24) | `Domain/Membership.cs` (`IsSystemAdmin`), `SetUpTheClub`, migrations `SystemAdminAndOptionalTeachAllowance`, `FirstRunPersonIsSystemAdmin`, `Api/Auth/SignInEndpoints.cs` (`SystemAdmin` role claim) | `tests/Unit/Membership/SystemAdminTests.cs`, `tests/Integration/MembershipMigrationTests.cs`, `tests/E2E/FirstRunTests.cs` |
| T191, T192 System admin area: Theme and Email setup at `/admin/theme`, `/admin/email`, system admins only; Admin link in the header; Email not in the organiser menu | Built | `Pages/Admin/Theme.razor`, `Notifications.Razor/Pages/Admin/EmailSetup.razor`, `MainLayout.razor`, `MembershipApi.cs`, `EmailSetupScreen.cs` (`not-system-admin`, provisional until NM-24) | `tests/E2E/SystemAdminAreaTests.cs`, `tests/E2E/ThemeJourneyTests.cs`, `tests/Architecture/ParityTests.cs` |
| T214 no contrast check on the Theme page | Built (the page already showed none) | `Pages/Admin/Theme.razor` | `tests/E2E/ThemeJourneyTests.cs`, `tests/Unit/Membership/ClubThemeContrastTests.cs` |
| NM-23 teach allowance empty at first run | Built | `ClubSettings.TeachAllowanceMinutes` nullable; empty counts as no allowance | `tests/Unit/Membership/SystemAdminTests.cs` |
| Q3 first organiser lands on Club settings with no club name | Built | `Api/Auth/FirstOrganiserLink.cs` | `tests/E2E/FirstRunTests.cs` |
| Q4 no 19:00 series start fallback | Built | `Series.razor` asks for the start time | `tests/E2E/SchedulingJourneyTests.cs` |
| NM-11 no "Use with your AI assistant" tile or menu entry | Built (removed); the page stays unlinked until T218 | `Pages/Home.razor` | `tests/E2E/PublicPagesTests.cs` |
| `change_night` (NM-17, M50) | Not built: its operation `PUT /api/game-nights/{id}/settings` and its screen are T144, not built; parity needs all three in one commit | none | none |
