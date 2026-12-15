# specs/001-first-slice: where every open item goes

Checked 2026-12-15 against `main` at `5ad4e73`. Read-only: nothing in the repository or on GitHub was changed.

## How this was checked, and its limits

- All 75 open tasks (`- [ ]`) in `specs/001-first-slice/tasks.md` were read in full and checked against `src/` and `tests/` by search and by reading the code named.
- Four E2E classes were run from the existing Release build (`tests/E2E/bin/Release/net10.0/E2E.exe`, built 13:09 today, same time as HEAD): `NominationSignsUpHostTests`, `HistoryLeftOutTablesTests`, `ImportJourneyTests`, `PublicPagesTests`. Result: 10 tests, 0 failed, 1 skipped. No other test was run.
- Feature coverage was judged against `.specify/adopt/features-proposal.md` (F-N = issue #N). The GitHub issues themselves were not read; if an issue body differs from the proposal, re-check the "Covered" rows for it.
- Step 3: read in full: spec.md Functional Requirements (FR-001 to FR-062), Success Criteria, plan.md section 9 (NM-1 to NM-42) and 4j (M126 to M137), decisions-2026-12-13.md (Q01 to Q46), completion-plan.md, reconciliation.md, analysis-2026-12-14.md. Read by headings and targeted search only: plan.md sections 4a to 8, data-model.md, contracts/*, research.md, analysis-2026-12-13.md, quickstart.md. The `*.history.md` files and compliance.md were not read. A decided requirement that exists only in those unread parts could have been missed.
- "Bug" rows B1 and B4 are from reading the code, not from reproducing on a running site. B2 and B3 are from skipped tests in the repo that state the defect.

## Counts

| Class | Tasks |
| --- | --- |
| Covered by an existing Feature | 26 |
| Add to a Feature | 14 |
| Bug | 6 (4 issues) |
| Engineering | 18 (3 Product Backlog Items) |
| Done (box is stale) | 11 |
| **Total** | **75** |

New issues proposed: 4 Bugs (B1 to B4), 3 Product Backlog Items (E1 to E3). Features that get one comment each: #1, #2, #3, #4, #8, #9, #13, #16, #18, #23, #26, #28.

---

## 1. One row per open task

| Task | What it asks (short) | Class | Goes to | Evidence |
| --- | --- | --- | --- | --- |
| T022 | Driven ports and fakes | Done | none | `IGameReference` (Library.Contracts/GameReference.cs:10), `INotificationChannel` (Notifications.Contracts/Channels.cs:9), `IIdentifyMembers` (People/Application/Ports.cs:10), `ILiveVotes` (Selection/Application/LiveVotes.cs:12), `tests/Fakes/FakePorts.cs`. `IGameNightLinks` and `ITableLinks` were retired with the single club link. |
| T069 | Time-travel tests for the weekly cycle | Engineering | E2 | `tests/Unit/GameNights/WeeklyCycleTests.cs` exists; no case for a series night carrying its own settings snapshot (no "snapshot" in the file). |
| T073 | Club defaults, series editor, one-off night and mode picker screens | Bug | B1; rest in #16 comment | `OneOffNight.razor` has mode and table-building pickers. `Series.razor:332` builds its request without selection mode, table building or table limit, and `Scheduling.cs:78` then calls `UseStrategies(null, null)`: saving a series on the screen clears them. |
| T078 | axe accessibility checks on every page | Bug | B2 | Test built: `tests/E2E/AccessibilityTests.cs` (public and signed-in pages, phone and desktop). It skips three known product bugs (`KnownProductBugs`, line 116): colour contrast, aria-label mismatch, Stats tabs aria-controls. |
| T079 | Golden master: past sheet weeks match Vote Stats | Bug | B3 | Test built: `tests/Integration/GoldenMasterTests.cs`. It ends in `Assert.Skip("Product bug: ... hosts' default ballots (FR-016a) are counted on past sheet weeks")` (line 149). |
| T085 | One-time setup token on first deploy | Done | none | `Setup-Environment.ps1` makes the token; `src/Hosts/GameKnights.Api/Auth/FirstOrganiserLink.cs` serves `/setup/{token}`; `tests/E2E/FirstRunTests.cs`. Only the file name in the task differs. |
| T086 | First-run setup flow | Done | note in #28 comment | `FirstOrganiserLink.cs`: sign in, become first organiser, land on Club settings when the club has no name (plan.md "Answered from the build 2026-12-10"). BGG token is asked at deploy, not in the app (FR-036, corrected 2026-12-09). No separate first-run page: its design (R22) is not approved. |
| T100 | Selection mode registry, presets, compatibility, unavailable list | Add to Feature | #16 | Democracy only (`src/Selection/Modes/Democracy`). No strategy is listed as "not built yet" in the app (only in READMEs); no ballot-compatibility check found. |
| T101 | Every module reads the night's snapshot, not live club settings | Engineering | E1 (rule text in #9 comment) | Selection snapshots (`SelectionApplication.cs` `NightSettingsSnapshot`). `SeatingApplication.cs:36`: "a snapshot per night is T101". |
| T102 | Night's phase list comes from its mode | Engineering | E1 | Fixed `enum PhaseKind` in `src/Selection/.../Domain/Phases/Phase.cs:5` and a second in `Notifications/Domain/Messages.cs:32`. |
| T103 | Host selection: Raffle listed as unavailable | Covered | #15 (listing rule in #16 comment) | Only `HostSelection/Volunteer`. |
| T104 | Game offering: Curated listed as unavailable | Covered | #15 | Only `GameOffering/HostPicks`. |
| T105 | Participant choice: "None" strategy | Covered | #15 | Only `ParticipantChoice/RankedChoice`. |
| T108 | Seating snapshot; strategies resolved from it; Players claim seats unavailable | Engineering | E1; Players claim seats is #15 | By hand, Borda, STV built; no `SeatingSnapshot` type in `src/`. |
| T109 | Analyses shown beside proposals | Covered | #22 | `src/Seating/Analyses/*` and `/seating/analyses` exist; no reference in `Seating.Razor`. |
| T110 | Host suggestion and ranking seams | Covered | #19, #21 | No `HostSuggestionSource` or `RankingStrategy` in `src/`. |
| T111 | Architecture test: strategies resolved from the snapshot | Engineering | E1 | `tests/Architecture/StrategyTests.cs` does not exist. |
| T112 | Design board for the selection-mode picker | Covered | #16 | No such board; the page waits for it (no design, no page). |
| T129 | Deploy and try | Engineering | E3 | No recorded result. |
| T118 | Strategy descriptions: needs, provides, scope, messages | Engineering | E1 | `OptionDescription(Name, HowItWorks, Phases)` only. |
| T121 | Two strategy checks in the architecture tests | Engineering | E1 | Parity test exists (`tests/Architecture/ParityTests.cs`); the two strategy checks do not. |
| T122 | Test kits every strategy must pass | Engineering | E1 | No kit found in `tests/`. |
| T123 | `New-Extension.ps1`, generated README parts, `docs/extensions.md` | Covered | #28 (Docs target added in comment) | None of the three exists. |
| T124 | Messages owned by the strategies | Engineering | E1 | Fixed list in `Notifications/Domain/Messages.cs`. |
| T082 | Run every quickstart scenario and record it | Engineering | E3 | quickstart.md line 58: "not yet re-run against an implemented candidate". |
| T136 | Move Borda points and default strategy out of Membership | Engineering | E1 | `BordaFirst..BordaOk` still on Membership's `ClubSettings` (`MembershipApplication.cs:40, 104`). |
| T137 | Property tests for Borda order and all strategies | Engineering | E2 | `tests/Property/TableBuildingProperties.cs` has six properties; the task's remaining ones (Borda same result in any ballot or game order; no strategy over a table's maximum) were not confirmed. |
| T147 | Other owners beside an over-subscribed game | Covered | #8 | Not built; named in #8's missing list. |
| T149 | Hosts need no account; actor and channel on the events | Bug | B4 | Club-link nomination works (`nominate_for_member`, club link host call). `GamesOffered` is not an audited event; `NominationWithdrawn.Channel` is always `SignedIn` (`SelectionContracts.cs:169, 183`). |
| T150 | "Login required" locks | Covered | #1 | Only on `AiAssistant.razor:46`; #1 lists this as missing. |
| T165 | Fairness rule | Covered | #9 | Not built. |
| T172 | Play data beside the teach answer | Covered | #7 | Later item, named in #7. |
| T173 | "Volunteer as Table Host" | Covered | #15 | Not built. |
| T183 | Raffle tickets visible | Covered | #15 | Not built. |
| T175 | Club night history, first form | Done | none (#23) | `/past-nights` with search by game, host or player (`PastNights.razor:20-22`), `/past-nights/{Date}`, `list_past_nights`, `get_past_night`; `tests/E2E/HistoryPastNightsTests.cs`, `PastNightPageTests.cs`. |
| T176 | History from Play history | Covered | #23 | Not built. |
| T177 | Library built for a large library | Covered | #18 | Paged collection built; 3,000-game test, hidden collections and sort by ranking are in #18's missing list. |
| T178 | Collection sync within BGG's limits | Add to Feature | #18 | Queued sync with growing retry and a daily re-read is built (`MemberCollectionsApplication.cs:58-145`, `MemberCollection.cs:99`). Not confirmed: progress and failures shown to organisers, and the 2,730-game first-sync test. |
| T179 | Yearly summary | Covered | #24 | Not built. |
| T181 | Standing open table | Covered | #12 | Not built. |
| T182 | Going, Maybe, Can't make it | Covered | #11 | Not built. |
| T187 | Check what BGG's marketplace exposes | Covered | #20 | Not done; #20 names it. |
| T188 | Sale listings | Covered | #20 | Not built. |
| T189 | For sale screen | Covered | #20 | Not built. |
| T190 | Sale listing sources | Covered | #20 | Not built. |
| T193 | One "Import club history" use case for page, API, tool and seed | Done | none (tool name is in #26 comment) | `Admin/Import.razor`, `ClubImport.cs`, `ImportTools.cs`, seed uses the same reader. The "end-to-end test fails" note is stale: `ImportJourneyTests` and `HistoryLeftOutTablesTests` passed today. |
| T198 | E2E for the pages with no journey | Engineering | E2 | `tests/E2E/PublicPagesTests.cs` exists and passes, except one test skipped (line 93) that still expects the retired "Sign in first" page. The app already redirects to sign-in, which is what Martin decided on 2026-12-15 (#2). The test needs rewriting, and `Routes.razor:20` still holds the retired heading. |
| T200 | Signing up and picking are one act | Done | none | `GameNightPage.razor:174-180`: "Pick your games" while voting is open; "I'm coming" only outside voting, which is the late sign-up Martin allowed (NM-8, 2026-12-10). |
| T201 | Organiser signs someone up or sets their picks, on a page | Add to Feature | #8 | Operations and `sign_up_for_member` exist; no "Add someone" or "Change picks" on `BuildTables.razor`. Design R07 not approved. |
| T204 | Remove what was decided not to exist | Engineering | E1 | Done: no-night club link operations, Save draft, Club look, Fit the phases, sign-up times on print (no matches in `src/`). Left: `GET /api/host-call` (`NominationEndpoints.cs:59`, `HttpClubApi.cs:104`) and `GET /api/seating/current` (`SeatingEndpoints.cs:104`, `HttpClubApi.cs:80`). |
| T206 | No built-in club values | Done | none | `Membership.cs:80-85`: `MeetingDay` and `StartTime` optional with no value, `TimeZone = ""`. Usual night and Starts stay on Club settings by Martin's 2026-12-10 override. |
| T207 | Remove scoring method, seating approach, allocator, Suspended | Done | none | Migrations `NoScoringMethod`, `NoSeatingApproachOrAllocator`, `NoSuspendedStatus`; no code references left. `src/Seating/Allocators`, `src/Seating/Approaches` and `src/Selection/VoteScoring` hold no tracked files (build leftovers only). |
| T209 | Messages and import as decided | Done | none | (1) `tests/Unit/Selection/PhaseTests.cs:209` "A reopened phase is not announced again"; (2) `EmailChannel.cs:11`: configuration email is off outside Development; (3) `ClubImport.cs:29` adds people with `IAddNameOnlyMember`. |
| T210 | Names and merges as decided | Add to Feature | #3 | (1) done: `name-taken` refusals in `PeopleApplication.cs`; (2) done: drawn padlock, `GameNightPage.razor:108`. (3) not found: an audit entry saying what a merge dropped from the name-only member. |
| T211 | Deployment as decided | Engineering | E2 | (1) done: SQL Server removed (commit `460626f`); (2) done: no images container in `infra/main.bicep`; (3) open: `tests/Architecture/TelemetryTests.cs` does not exist. |
| T216 | Nominating signs the host up | Done | none | `SignUpNominatingHost.cs`; `NominationSignsUpHostTests` passed today. The "test fails" note is stale. |
| T250 | Newcomer guidance from the extension points | Covered | #25 | Not built; #25 names both guide pages. |
| T253 | Stats: My collection tab | Add to Feature | #23 | Tab built (`Stats.razor`, `get_my_collection_stats`). Two gaps: requests are not counted (needs #19), and "Offer it next week" opens `/host-call` without the game filled in (`Stats.razor:351`). |
| T255 | Restore the local verification baseline | Done | none | Commit `460626f`: SQLite everywhere, integration tests with no containers. The stale history-warning assertion: `HistoryLeftOutTablesTests` passed today. Integration tests were not re-run today. |
| T256 | Identity and preservation defects | Bug | B1; rest in #3 and #4 comments | Done: provider and subject only (commit `63c4f6a`, `Person.JoinByEmail` removed); suggestions capped at five (`ClaimNameMatching.cs:10`). Open: series edit clears overrides (B1); no preview before ending a series (`Scheduling.cs:82`); undo exists for a self-claim only (`NameClaimUndone`), not for an organiser's merge; live site not inspected for accounts joined by email (E3). |
| T257 | Versioned portable export and additive import | Add to Feature | #26 | Done: format version 2, UTC file name, older file accepted, newer refused (commit `559b3e6`, `ClubImport.cs:71`). Open per that commit: custom games, profiles and contacts, night overrides, grouped errors and warnings, preview counts from the same document, tool name `import_club_history`. |
| T258 | Architecture ownership and snapshots | Engineering | E1 (rule text in #9 comment) | No `NightPlacementRules` order or settings snapshot type found; cross-module calls remain (`IRegister` used from `SeatingScreen.cs`, `ClubImport.cs`, `OrganiserOverrides.cs`). |
| T259 | Scheduled reminders complete | Add to Feature | #13 | Up to three reminders per scheduled close exist (`PhaseRuleDto.RemindMinutesBefore`). No 12h/5h/1h default (no 720/300/60 in code), no per-reminder channel. |
| T260 | Browser notifications without an account; sign-out | Add to Feature | #13 | Push endpoints are `/me/notifications/browser` only, which need an account. Sign-out clears the club-access cookie (`SignInEndpoints.cs:59`); no push revocation there. |
| T261 | Confirm a replacement notifications email | Add to Feature | #2 | `Person.cs:208`: "no confirmation link yet". |
| T262 | Organiser messaging | Covered | #14 | No code. |
| T263 | Admin role and audit amendments | Add to Feature | #3 (admin page part is in #26) | Done (commit `68e0981`): origin, restricted Keep-apart entries, last-admin check inside the write. Open per that commit: the Audit and System admins page changes (named confirmations, self-removal returns home, readable labels, before and after). |
| T264 | Full recovery and backup scheduling | Add to Feature | #26 | Done (commit `ab2b66e`): local time and time zone, weekly Tuesday 03:00 default, recorded restore run, maintenance, `get_restore_status`. Open per that commit: time and time-zone fields on the page, app files beyond the database, the external recovery rehearsal (E3). |
| T265 | Guidance | Covered | #25 | Not built. |
| T266 | Theme preview, email errors, sign-in readiness, assistant catalogue | Add to Feature | #26 (theme preview is #25, catalogue is #27) | Theme page has Save and Cancel but picks only change the cards, not the page (`Theme.razor:57-58`). No error categories in the Email channel, no readiness page, no catalogue on `AiAssistant.razor`. |
| T267 | Slice boundary and shared presentation | Add to Feature | #9 and #1 comments; game-type index in E1 | No `EstimatedTableSize` in `src/`. Game types are stored as a JSON array column with no index (`GamesAdapters.cs:55-58`). Phone tabs render only for signed-in people (`MainLayout.razor:88-96`). Second real sign-in is in #2. |
| T268 | "Prefer tables of at least N" policy | Covered | #9 | Not built; #9 covers it. |
| T269 | Responsive and text corrections | Bug | B2 | Defects recorded by the 13 December audit (completion-plan F07, V01 to V11) at an older revision; not re-checked today. The current axe skips confirm the contrast part. |
| T270 | Missing human journeys: proxy, analyses, print | Add to Feature | #8 (proxy); analyses is #22, print is #10 | No proxy controls on Build tables; no analyses screen; print page has no approved board. |
| T271 | Local and hosted acceptance | Engineering | E3 | No recorded acceptance evidence. |

---

## 2. Bugs to open

### B1. Saving a series on the Series screen clears its selection mode, table building and table limit

**Reproduction**

1. As an organiser, set a series' table-building strategy (and selection mode, table limit) through the API or the `edit_series` tool.
2. Open `/organiser/series`, edit that series, change only its name, Save.
3. Read the series again.

**Expected:** the settings not shown on the screen are kept (completion-plan F02; decisions Q21 group, T256).
**Actual (from the code):** they go back to the club's.

**Evidence:** `src/GameNights/GameKnights.GameNights.Razor/Pages/Organiser/Series.razor:332` builds `SeriesRequest` with eleven values and leaves `SelectionMode`, `TableBuilding` and `Tables` empty. `src/GameNights/GameKnights.GameNights/Application/Scheduling.cs:71-78` then runs `s.Edit(request)` and `s.UseStrategies(chosen.Mode, chosen.TableBuilding)` with the empty values. No test covers it. Not reproduced on a running site.

**Also in this bug:** the Series screen has no control for selection mode, table building or table limit, though One-off night has them (`OneOffNight.razor:43`).

### B2. Pages fail WCAG 2.2 AA checks, and phone layouts clip or hide controls

**Reproduction (accessibility):** run `tests/E2E/AccessibilityTests.cs`. Pages whose only violations are the three below are skipped, not failed.

**Evidence:** `tests/E2E/AccessibilityTests.cs:116-121`, `KnownProductBugs`:

- `color-contrast`: text below AA contrast (the shared help note's "Help:", the night eyebrow and date, game facts).
- `label-content-name-mismatch`: buttons whose aria-label does not contain their visible text ("Move up", "Close now", "Open now").
- `aria-valid-attr-value`: Stats tabs name an aria-controls panel that is not in the page.

**Phone and readability defects recorded by the 13 December audit** (completion-plan.md F07, V01 to V11; audit revision `97d33a7`; not re-checked today, so confirm each before fixing):

- Picks on a phone: Remove is clipped and the list covers games; the teaching helper text has about 1:1 contrast in both themes (R01 is the approved fix).
- System admin pages on a phone: email addresses and actions unreadable (R02 is the approved fix).
- Stats: the first tooltip clips at the left edge.
- Notifications: no state for "no email set"; Dashboard lacks its intended action and has copy saying organisers can edit members' settings.
- Policies: no visible links from club to series to night policies.

**Done when:** `KnownProductBugs` is empty and the axe tests pass with no skip; each audit item is fixed or closed as not reproducible, on phone and desktop, in both themes.

### B3. Past sheet weeks score higher than the sheet's Vote Stats (SC-005 not met)

**Reproduction:** run `tests/Integration/GoldenMasterTests.cs` (`Every_past_sheet_weeks_points_match_its_Vote_Stats`). It skips with "Product bug: N of M games score more than Vote Stats, only because hosts' default ballots (FR-016a) are counted on past sheet weeks."

**Expected:** each game's points on an imported past week equal the sheet's Vote Stats at 3, 2, 1 and 0.5 (SC-005).
**Actual:** imported past weeks carry a default ballot for each host who cast none on the sheet, and the points view counts it.

**Evidence:** `tests/Integration/GoldenMasterTests.cs:143-150`; data `tests/assets/senario-democracy-01.json`.

**Done when:** the test passes with no skip.

### B4. The audit trail misses nominations made through the club link and mislabels withdrawals

**Reproduction**

1. Open the club link as a person with no account, add a name, click Host games and nominate a game.
2. Withdraw that nomination through the club link.
3. As an organiser open `/organiser/audit`.

**Expected:** both changes are listed with the actor, the channel "club link" and the time (FR-031; SC-006: 100% of club-link changes are in the audit trail).
**Actual (from the code):** the nomination has no entry of its own; the withdrawal is listed as made signed in.

**Evidence:** `src/Selection/GameKnights.Selection.Contracts/SelectionContracts.cs:169`: `GamesOffered` is a plain event, not an audited one (only the organiser's proxy, `NominatedForMember`, is audited). Line 181-183: `NominationWithdrawn.Channel => Channel.SignedIn`, whoever did it. No nomination or withdrawal case in `tests/E2E/AuditTrailCoverageTests.cs`. Not reproduced on a running site.

---

## 3. Product Backlog Items to open

### E1. Architecture: a night runs from its own snapshot, and each module owns its own rules

Not user-facing on its own; it makes the rules in #9 and #16 true and removes leftovers.

- Seating takes the night's snapshot and stops reading live club settings; table-building strategies are resolved by name from it (T101, T108; `SeatingApplication.cs:36`).
- The night's policy order and settings are frozen when it opens; rule data (pairs, newcomers) is read into each proposal when it is built (T258; data-model `NightPlacementRules.Order`, `.Settings`, `SeatingSnapshot.RuleData`). Keep the snapshots nights already have.
- The night's phase list comes from its selection mode; remove the fixed `PhaseKind` pair in Selection and its copy in Notifications (T102).
- Each strategy carries its description (needs, provides, scope) and its messages; Notifications stops holding the fixed message list (T118, T124).
- Borda points and the default table-building strategy move from Membership's club settings to Seating and Selection, by migration, losing no stored value (T136).
- No use case writes another module's data; registration refusals are handled; inbox and effects sit in the owner's transaction (T258; `IRegister` called from `SeatingScreen.cs`, `ClubImport.cs`, `OrganiserOverrides.cs`).
- Rename the strategy "Volunteer" to "Open host call" at every layer: folder `src/Selection/HostSelection/OpenHostCall/`, projects, classes, id `open-host-call`, and a data migration for stored nights (plan NM-27; T219 is ticked but `Volunteer.cs:17` still returns "Volunteer").
- Remove the two "current night" addresses that were decided out: `GET /api/host-call` and `GET /api/seating/current`, with their client methods; update the parity test and contracts in the same commit (T204).
- Store game types so filters use an index (completion-plan F06; T267; today a JSON array column, `GamesAdapters.cs:55-58`).
- Tests: `tests/Architecture/StrategyTests.cs` (every strategy resolved through its registry from the snapshot; no shared screen names a strategy; a strategy not chosen shows nothing) and a test kit every strategy must pass (settings defaults, snapshot round trip, seats never over a game's maximum) (T111, T121, T122).

Done when: changing club defaults or policy order after a night opens changes nothing on that night; the architecture tests above pass; no stored value is lost by any migration.

### E2. Close the known gaps in the automated tests

- `tests/E2E/PublicPagesTests.cs:93`: replace the skipped "Sign in first" test with one that a signed-out visitor to an organiser page lands on `/sign-in` and is returned after signing in (decision of 2026-12-15, #2); remove the retired heading from `Routes.razor:20` (T198).
- `tests/Unit/GameNights/WeeklyCycleTests.cs`: two series each create their next night with their own settings snapshot (T069).
- `tests/Property/`: Borda builds the same tables whatever order ballots or games arrive in; no strategy seats anyone twice or goes over a table's maximum (T137).
- `tests/Architecture/TelemetryTests.cs`: no name or other personal data goes into telemetry (T211).
- Library: a 3,000-game page-of-50 test under one second, and a 2,730-game first collection sync against recorded BGG responses (T177, T178; also listed under #18).

### E3. Slice 1 acceptance evidence, local then hosted

Nothing here is recorded yet (T082, T129, T271; completion-plan P7 to P10).

- Record every quickstart scenario with revision, configuration and result (`specs/001-first-slice/quickstart.md`; keep this file or move its scenarios before archiving).
- T077 privacy matrix; T078 axe, keyboard and contrast with no skips (after B2); T079 exact sheet replay (after B3); T081 about 50 voters in the ten minutes before voting closes with pages under one second (`tests/Perf/VoteCloseSpike.cs` exists; no recorded run).
- Go-live rehearsal with the approved private file (`tools/club-import/Test-GoLive.ps1`, `tests/E2E/GoLiveImportTests.cs`), a migrated copy of the database, restart and recovery.
- Rehearse recovery of the outside dependencies (Key Vault, sign-in, keys, storage) (T264, Q28).
- Inspect the live site for accounts that were joined by email before 14 December and agree what to do, changing nothing automatically (T256).
- Phone and desktop, both themes, larger text, keyboard and touch, real print or PDF pagination.
- Every in-scope journey used by hand on the deployed site with real data, on a phone and a desktop (SC-008).
- The success criteria, unchanged, so they are not lost with the spec:
  - SC-001: a first-time participant with no account registers and votes from the club link in under 60 seconds on a phone.
  - SC-002: the organiser publishes tables for about 50 people in under 20 minutes, against their own timed sheet baseline.
  - SC-003: at least 80% register and vote in the app for two consecutive parallel-run weeks.
  - SC-004: every parallel-run week completes nominate, vote, build, publish with no sheet fallback.
  - SC-005: each game's points on past sheet weeks match Vote Stats exactly.
  - SC-006: 100% of club-link changes, proxy actions and organiser overrides are in the audit trail.
  - SC-007: members rate the app at least as easy as the sheet in the monthly three-question poll.
  - SC-008: as above.

---

## 4. Comments to add to Features (one per Feature)

### #1 Take part with just a name: the club link

Add:

> On a phone, the bottom tabs stay hidden for a visitor until they have arrived through the club link or signed in. After that they show only the places that person may open; showing a tab never gives access (decided 13 December 2026, Q32).
>
> Status today: the tabs show only to signed-in people, so someone using the club link without an account has no tabs.

### #2 Accounts, sign-in and My account

Add:

> Changing the notifications email (decided 13 December 2026, Q05 and Q06):
> - A new address must be confirmed from a link sent to it before any email goes there.
> - The old confirmed address keeps working until the new one is confirmed, unless the member removes it. A member can clear the address to stop emails at once.
> - The address a person first signs in with counts as confirmed when the sign-in provider says it is verified. An address that came in through an import is not confirmed.
> - If the club has no mail account set up, the new address stays "waiting"; it never becomes active silently.
> - The member can ask for the link again. Each link works once and stops working if the address is changed or cleared.
> - Organisers see only whether a person can be emailed, never the address.
> - To decide before building: how long a link lasts and how often it can be re-sent (proposal C01, not approved). Design R06 not approved.
>
> Signing in never joins two accounts because they share an email (built 14 December). Still to do: look at the live site for accounts joined that way earlier and agree what to do.

### #3 Members and roles for organisers

Add:

> - When an organiser merges a name-only person into an account and the account already has its own sign-up, picks or seat for a night, the audit trail says what was dropped from the name-only person.
> - An organiser can undo any merge, not only one a member made themselves, and both people come back whole with nothing lost (decided 11 December 2026). Today only a member's own claim can be undone.
> - The audit trail reads in plain words: who, when, what it was about and where it came from (screen, API or assistant). Each entry opens to show what it was before and after, with private values hidden. Keep-apart entries say only "pair added" or "pair removed"; only organisers can open the names (decided 13 December 2026, Q34 to Q36). The data is stored; the page does not show it this way yet. Design R13 not approved.
> - Correction to the status above: the "at least two organisers" rule is built (`Membership.cs:52-59`, refusals `organisers-last` and `organisers-minimum`).

### #4 Schedule game nights and series

Add:

> - Before a series is ended, the organiser sees which nights it affects: future nights with nobody signed up will be cancelled; nights with sign-ups are kept for the organiser to handle (decided 13 December 2026, Q21). The cancelling and keeping are built; the preview is not.
> - The Series screen shows and keeps each series' way of running nights, table-building method and table limit, as One-off night already does. (Today saving on that screen clears them: see the bug "Saving a series on the Series screen clears its selection mode, table building and table limit".)

### #8 Build tables: the organiser's seating workspace

Add:

> On Build tables an organiser can add someone to the night and change someone's picks for them: "Add someone" on the Not seated list and "Change picks" in Voters by game. Each is marked as done by the organiser and recorded in the audit trail. The operations and the assistant tool for signing someone up exist; the screen does not. Design R07 not approved.

### #9 Policies: rules about who sits where

Add:

> - When a night opens it keeps the policy order and policy settings it had then. Changing the club's order or settings later does not change that night. An organiser can still change that one night on purpose (decided 13 December 2026, Q01). People data the policies read (pairs, who is new) is taken fresh each time tables are built.
> - The night page header shows an estimate of table size only when enough people have signed up for it to mean something. It is labelled as an estimate and never promises seats (decided 13 December 2026, Q44). The same figure is given by the night's API read and the `get_night` tool. Not built.

### #13 Notifications and reminders

Add:

> - Reminders before a scheduled close default to 12 hours, 5 hours and 1 hour, each by email and browser notification, respecting each person's choices. A phase the organiser closes by hand sends no reminders. Each reminder can be set to email, browser or both, for the club, a series or a night (decided 13 December 2026, Q02). Design R10 not approved.
> - A person without an account picks their existing name through the club link on each browser, then turns notifications on for that browser, and can turn them off again. No pairing code, no account. Every browser they turned on gets the night's messages (Q03, Q37). Design R05 not approved.
> - Signing out turns off notifications for that browser only. If another person then uses the same browser, the first person's messages stop there (Q22, Q23). Signing out already clears the remembered club access; it does not yet turn off that browser's notifications.
> - An account holder can list the browsers they turned on and turn any of them off, on the screen and through the assistant (`list_my_notification_devices`, `revoke_my_notification_device`).

### #16 Choose how a night works: modes, presets and settings

Add:

> - Ways of running a night that are not built yet (Sortition, Raffle, Curated list, No vote, Players claim seats) are listed wherever a choice is made, marked as not available yet, so organisers can see what is coming (FR-039). Today they appear only in the READMEs.
> - A table-building method is offered only when the night's ballots suit it; the others say why they are not offered.
> - Choosing the mode needs a design: there is no approved board for the mode picker on Club settings, Series or One-off night.

### #18 Member collections and the club library

Add:

> - A member sees how far their collection sync has got and any failure; organisers see failures too. (The queued sync with retry and the daily re-read are built; this visibility was not confirmed.)
> - Proof for a large library: a page of 50 with filters answers in under a second with 3,000 games, and a first sync of about 2,730 games completes within BGG's limits.

### #23 Past nights, play history and stats

Add:

> My collection tab on Stats (built, kept by Martin's decision of 14 December 2026) has two gaps:
> - "In demand" counts votes and want-to-play but not game requests; it gains them when game requests (#19) exist.
> - "Offer it next week" should open Host games with that game already filled in. Today it opens the page empty.

### #26 System admin area: admins, email, import, export, backup and restore

Add:

> Export and import (decided 13 December 2026, Q10, Q25 to Q27, Q30, Q40 to Q42). Built so far: a format version, the date-and-time file name, older files still import, newer ones are refused.
> - The export also carries games that are not on BGG, member profiles, notification addresses and choices, and each series' and night's own settings. It leaves out sign-in links, browser notification subscriptions and secrets.
> - The Export page shows counts by section and what is included and left out, taken from the very file that is downloaded.
> - Import only adds what is missing. It keeps existing values and club settings, and reports clashes. It never creates accounts or roles; imported addresses wait for confirmation. It makes no claim that a file is anonymous.
> - Errors and warnings are grouped by section and record, with an explanation. Errors stop the import; warnings say what was skipped or kept. The screen, the API and the assistant give the same result.
> - The assistant tool is named `import_club_history`; `import_club_data` stays as an old name for now. Design R12 not approved.
>
> Backups and restore (Q04, Q14, Q15, Q28, Q29). Built so far: weekly Tuesday 03:00 club time kept 30 days by default, a backup taken first, the site paused during a restore, a restore record that can be read afterwards.
> - The Backups page lets the admin set the time of day and time zone. Design R11 not approved.
> - A backup covers everything the app owns, files as well as the database.
> - After a restore the admin gets a report; members are not messaged automatically.
>
> System admins page (Q19, Q20; design R02 approved 14 December 2026): adding and removing each ask for confirmation naming the person; an admin who removes themselves loses the Admin area at once and returns to the ordinary home. The last-admin rule is built; the page changes are not.
>
> Email setup (Q43): when a test send or save fails, the page says which field or what kind of problem (cannot connect, sign-in refused), never the password or a raw error.
>
> Sign-in (Q12): a page at `/admin/sign-in` shows whether each sign-in option is ready and how to set it up. Sign-in is configured at deployment; the page never shows or edits credentials. Design R16 not approved.

### #28 Deploy and run your own club's copy

Add:

> - First run today: the setup link signs the person in, makes them first organiser and system admin, and lands them on Club settings to enter the club's details. The BoardGameGeek token is asked for at deployment, not in the app. A dedicated first-run screen has no approved design (R22).
> - For contributors, alongside `docs/extensions.md` and `tools/New-Extension.ps1`: `./Build.ps1 -Target Docs` generates the README parts for each strategy, with a test that fails when one is missing or out of date.

---

## 5. Step 3: decided but unbuilt, and where each is held

Everything found is covered by a Feature, by a comment above, or by B1 to B4 and E1 to E3. The ones that were not already in an open task:

| Decision | Source | Built? | Held in |
| --- | --- | --- | --- |
| Rename "Volunteer" to "Open host call" at every layer, with a data migration | plan NM-27 (T219 ticked) | No: `Volunteer.cs:17`, folder `HostSelection/Volunteer` | E1 |
| Signed-out visitors on account pages go to `/sign-in` and back | spec FR-038a, 2026-12-15 | Redirect happens; retired heading and stale skipped test remain | #2, E2 |
| Phone tabs hidden until club-link access | Q32, FR-055e | Partly | #1 comment |
| Devices list and revoke for account holders | plan 4j M130 | No | #13 comment |
| Sign-in readiness page `/admin/sign-in` | plan 4j M133 | No | #26 comment |
| Assistant tool catalogue (`list_my_assistant_tools`) | plan 4j M134, Q39 | No | #27 (already says "not verified"; it is not built: nothing on `AiAssistant.razor`) |
| Theme preview on the current page before Save | Q33, FR-051b | No: choosing only changes the cards | #25 (already listed) |
| Unpublish tables | plan NM-19: later | No | #8 (already listed) |
| Filter popups close 400 ms after the pointer leaves | FR-018a, R01 | No | #7 (already listed) |
| Message limits, link expiry, preview lifetime | analysis A12, proposal C01 | Not decided | To decide inside #14 and #2 before building |
| Success criteria SC-001 to SC-008 | spec | No evidence yet | E3 |

Checked and found built, so nothing to carry: keep at least two organisers (FR-042); every table-building run audited with its strategy and seed (FR-019a, `TablesBuilt`); "no weight" hint on Build tables (FR-012d); a host sees points for their own games (FR-016c); STV nights hide the "no" mark (FR-016b); undo and redo on Build tables (FR-022c); footer with "Powered by BGG" (FR-055); claim suggestions capped at five (Q13); sign-out clears remembered club access (Q22); export file name in UTC with a format version (Q30).

### Design candidates awaiting approval

The review register lives in `docs/design-canvas/review-2026-12-13/` (not in the folder being archived). As the tasks cite them: R01 picks (#7, approved), R02 system admins (#26, approved), R03 dashboard and analyses (#5, #22), R04 messaging (#14), R05 notification devices (#13), R06 email confirmation (#2), R07 proxy actions (#8), R08 guidance (#25), R09 scoped policies (#9), R10 reminders (#13), R11 recovery (#26), R12 import and export (#26), R13 audit (#3), R14 to R17 theme, email errors, sign-in readiness, assistant (#25, #26, #27), R18 print (#10), R19 Stats tooltip (#23), R20 arrival and home (#25), R21 and R22 notices and first setup (#28), R23 claim (#2), R24 night header and name entry (#1). This mapping is read from the task wording, not from the register itself; check it against the register before relying on it.

### Before archiving

- `quickstart.md` holds the acceptance scenarios E3 refers to.
- `decisions-2026-12-13.md` (Q01 to Q46) and plan.md section 9 (NM-1 to NM-42) are the only place each decision is recorded with its date and Martin's words. The comments above carry the unbuilt ones; the built ones live only there and in the code.
- `contracts/*` and `data-model.md` name the planned fields and operations for T257 to T264 (for example `PhaseReminder.MinutesBefore`, `OrganiserMessage.*`, `NotificationEmailConfirmation.TokenHash`, `/api/organiser/messages`). The comments above describe the behaviour, not these names.
