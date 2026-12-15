---
purpose: A game night runs from the settings it opened with, and each module owns its own rules and data, so changing club defaults or policy order after a night opens changes nothing on that night and no stored value is lost.
paths:
  - src/Seating/**
  - src/Selection/**
  - src/Notifications/**
  - src/Membership/**
  - src/GameNights/**
  - src/Library/**
  - src/SharedKernel/**
  - src/Hosts/**
  - tests/**
  - docs/specs/**
  - README.md
  - specs/55-architecture-a-night-runs-from-its-own-s/**
---

# #55 Architecture: a night runs from its own snapshot, and each module owns its own rules

Run: 459d782a

Type: Product Backlog Item (architecture; nothing a customer sees changes).

## Sources read
- `docs/specs/lexicon.md`: Strategy (not "plugin"), Extension point, Phase (host call, then voting), Placement rule / Policy, Build, Contracts, Open host call is the built name. The issue says "strategy" and the constitution says "option" and "slot"; the lexicon says Strategy and Extension point.
- `docs/specs/architecture.md`: each capability has its own DbContext and outbox; cross-capability change is a chain of domain events or a composed screen in `GameKnights.Api/Screens/`; Membership owns "club defaults for new nights"; Selection owns the selection mode, phases and ballots; Seating owns table building strategies and placement rules and their data; the extension point table still lists the strategy as "Open host call (code name `Volunteer`)".
- `.specify/memory/constitution.md`: X (a night's settings snapshot names the option for every slot), V (each fact has one owning module), Architecture Rules ("No module calls another module's use case; cross-module change is a chain of domain events or a screen in GameKnights.Api/Screens", "Each use case commits to one module's DbContext, with its outbox; handlers are idempotent", queries go one way).
- `.specify/adopt/001-mapping.md` E1 and the issue body: the source of each bullet (T101, T102, T108, T111, T118, T121, T122, T124, T136, T204, T219, T258, T267, plan NM-27).
- Code (checked against each bullet):
  - `Seating/.../SeatingApplication.cs:221` reads `membership.GetClubSettingsAsync(ct)).TableBuilding` live, and `:36` still says "a snapshot per night is T101". `:514-525` already reads points and max ranks from Selection's night snapshot (`NightSettingsSnapshot`).
  - `Selection/.../Domain/Phases/Phase.cs`, `Selection.Contracts/SelectionContracts.cs:6` (`PhaseKindDto`) and `Notifications/.../Domain/Messages.cs:32` (`PhaseKind`, `MessageRules.ForPhase`) hold the fixed host call / voting pair; `NotificationsApplication.cs:240,252` map one to the other. `Hosts/Api/Screens/DashboardScreen.cs`, `NightControlScreen.cs`, `HostCallScreen.cs`, `ClubImport.cs`, `SampleClub.cs`, `SheetClub.cs` also name `PhaseKindDto`.
  - `Membership.Contracts/MembershipViews.cs:40-50` holds `TableBuilding` and `Points` (Borda weights) in the club settings.
  - `IRegister` (a GameNights use case) is called from `Selection/.../SignUpNominatingHost.cs:15` (a module calling another module's use case), and from `Api/Screens/SeatingScreen.cs`, `ClubImport.cs`, `OrganiserOverrides.cs`, `OpenLinkScreen.cs`, plus `SampleClub.cs` and `SheetClub.cs` in the Host.
  - `Selection/HostSelection/Volunteer/.../Volunteer.cs:17` `Name => "Volunteer"`, `VolunteerSettings`, namespace `...HostSelection.Volunteer`.
  - `GET /api/seating/current` (`SeatingEndpoints.cs:104`, `HttpClubApi.cs:80`) and `GET .../host-call` (`NominationEndpoints.cs:59`, `ClubApi.cs:61`, `HttpClubApi.cs:103`) exist.
  - `Library/.../GamesAdapters.cs:55-57` stores game types as a JSON array column (`_gameTypes`); the filter at `:217-223` scans it.
  - No `tests/Architecture/StrategyTests.cs` yet.

## Scope
- In (the issue's eleven points, in the order that makes each safe):
  1. Seating takes the night's snapshot and stops reading live club settings; table building strategies are resolved by name from it.
  2. The night's policy order and settings are frozen when it opens; rule data (keep-apart pairs, newcomers) is read into each proposal when it is built. Keep the snapshots nights already have.
  3. A night's phase list comes from its selection mode; remove the fixed `PhaseKind` pair in Selection and its copy in Notifications.
  4. Each strategy carries its description (needs, provides, scope) and its messages; Notifications stops holding the fixed message list.
  5. Borda points and the default table building strategy move from Membership's club settings to Seating and Selection, by migration, losing no stored value.
  6. No use case writes another module's data; registration refusals are handled; inbox and effects sit in the owner's transaction (`IRegister` called from `SeatingScreen`, `ClubImport`, `OrganiserOverrides`, and from Selection's `SignUpNominatingHost`).
  7. Rename "Volunteer" to "Open host call" at every layer (folder, projects, classes, id `open-host-call`) with a data migration for stored nights.
  8. Remove `GET /api/host-call` and `GET /api/seating/current` with their client methods; update the parity test and contracts in the same commit.
  9. Store game types so filters use an index.
  10. Tests: `tests/Architecture/StrategyTests.cs` and a test kit every strategy must pass.
  11. Reconcile `docs/specs/` and every affected README.
- Out:
  - New screens, new journey moments, or any change to what a member or organiser sees. No design is needed; every screen must look and behave as it does now.
  - New strategies (Sortition, Raffle, Players claim seats and the other Feature issues #1-#30).
  - Bugs #51-#54 and PBIs #56-#57.
  - Anything that changes a night that already opened, apart from carrying its frozen values across the migrations.
  - Deploying (Martin's step).

## Rubber duck
Today a night keeps some of its settings (Selection's `NightSettingsSnapshot`: mode, points, ranks) but not all. When an organiser builds tables, Seating still asks Membership for the club's current default strategy, so changing the club default after a night opens changes that night. The item makes a night's settings its own: frozen when it opens, every module reading its own part, rule data (pairs, newcomers) read fresh into each proposal when it is built, so a proposal never changes afterwards.

Around that, it removes leftovers: two module-specific copies of "host call / voting" (Selection and Notifications) become one list owned by the selection mode, with messages owned by the strategies; Borda points and the default strategy leave Membership for the modules that use them; one module (Selection) stops calling another's use case (`IRegister`) and the screens that do must go through a domain event or a composed screen with refusals handled; "Volunteer" becomes "Open host call" in names and stored data; two "current night" addresses go; game types become indexable.

Gaps the explanation shows:
1. **Size.** Eleven points across seven modules and four hosts in one item, with two data migrations (settings moves, strategy rename) and a table shape change. The issue's "Done when" is about the snapshot; the rest are leftovers. It may be better as steps that each merge (see Vertical slice) or as separate items. Asked below as Q-1.
2. **Existing nights and the migration order.** "Keep the snapshots nights already have" and "losing no stored value": nights that opened before this item have no frozen policy order or table building strategy. What do they get: the club's value at migration time, or the value they would have used? Q-2.
3. **Where do Borda points and the default strategy live?** The issue says "Seating and Selection". Selection already snapshots points (`BordaFirst..`); the default strategy is a Seating choice. The club's "defaults for new nights" screen (Club settings, composed in `Api/Screens`) and the export/import file (`ClubImport`, `ClubExportScreen`) both carry them today, so the settings API shape, the MCP tool `set_club_defaults` / `get_club_defaults` and the import file shape must stay the same or be versioned. Q-3.
4. **Migration across two DbContexts.** Membership and Seating/Selection are separate DbContexts in one SQLite file. The rule "each use case commits to one module's DbContext" does not forbid a data migration, but there is no precedent in the repo; the copy must run in the order that never loses a value (copy to the new owner first, then drop from Membership in a later migration).
5. **`IRegister` replacement.** The refusals that `IRegister` returns (night closed, attendee limit, duplicate) are shown to people today. A domain event chain cannot return them. For the screens the answer is a composed screen (already the shape of `Api/Screens`); for `SignUpNominatingHost` (an event handler) a refusal has nowhere to go, so the handler must record "could not sign you up" in its own data, or it moves to a composed screen. Q-4.
6. **Phase list from the mode.** `PhaseKindDto` is also in the HTTP contract and the MCP tools (`close_phase`, `open_phase`, `extend_phase`, `reopen_phase`) and in the club import file. Phases must be named by an id string from the mode, so API/MCP/import shapes change or must accept both. Q-5.
7. **Rename "Volunteer".** Stored nights hold `Volunteer`; the rename needs a migration and old import files holding `Volunteer` must still import (Import adds what is missing and never changes).
8. **Two "current night" endpoints** are called by the screens (`HttpClubApi`); the replacement is the existing route with a night id, found through the dashboard's current night. Parity entries and the contracts doc (`docs/archive/...` is archived; the live list is `tests/Architecture/ParityTests.cs`) change in the same commit.
9. **"A strategy not chosen shows nothing"** (test text) needs a precise statement: no screen, tool or message of a strategy not named by the night's snapshot.
10. **Terms.** The issue says "strategy", the constitution says "option" and "slot", the lexicon says Strategy and Extension point. Use the lexicon's terms (Strategy, Extension point) in all new names and docs. Not asked; the lexicon settles it.

## Intent and outcome
- Afterwards, an organiser can change the club's defaults, a policy order or a strategy after a night has opened and the night keeps running exactly as it was set up; a stranger to the code can add a strategy without editing Notifications, Membership or the phase list.
- Hypothesis: freezing the night's settings at opening and giving each rule one owner makes new strategies a folder addition and removes the class of bug where a club-wide change silently alters a running night.
- Signal: (1) a test that opens a night, changes club defaults and policy order, then builds tables, and finds the night unchanged; (2) `StrategyTests` and the strategy test kit pass; (3) a copy of production data migrates with every stored value present (row counts and values compared before and after); (4) no `Volunteer`, `PhaseKind`, `GET /api/host-call` or `GET /api/seating/current` left in `src/`.

## Vertical slice
One customer-visible step cannot be shown, since nothing changes for a person. The order matters (the snapshot must exist before the strategy tests, and the data moves before the old columns go), so these are steps that can merge one at a time:

### Step 1: A night's table building and policy settings are its own
- Shows: change the club default strategy and policy order after a night opens; the night's Build tables page still builds with what it opened with.
- Screen: not needed: no screen changes. The existing Build tables and Club settings pages stay as they are.
- API: Seating reads the night's snapshot, and stops calling `GetClubSettingsAsync`. Existing operations keep their shape.
- MCP: not needed: tools keep their shape (parity test unchanged).
- Data: Seating `NightPlacementRules` (order, settings) and the table building strategy in the night's snapshot, filled for existing nights by migration; rule data read into `SeatingSnapshot.RuleData` per proposal.

### Step 2: The phase list and messages belong to the mode and strategy
- Shows: the Night control and Dashboard phases and the messages members receive read exactly as now.
- Screen: not needed: reads the mode's phase list, same wording.
- API: `PhaseKindDto` becomes a phase id from the mode (or both forms are accepted, per Q-5).
- MCP: not needed: the phase tools accept the same names.
- Data: Selection phases keep their stored values; Notifications drops `PhaseKind` and the fixed message list; strategies declare theirs.

### Step 3: Each module owns its data
- Shows: club defaults and Club settings read as now; registering and seating behave as now.
- Screen: not needed.
- API: Borda points and default strategy leave Membership's club settings (same shapes outward); `IRegister` is no longer called across modules (per Q-4).
- MCP: not needed: `get_club_defaults` and `set_club_defaults` keep their shape.
- Data: migrations copy points and strategy to their owners, then drop the Membership columns; game types become an indexed table; "Volunteer" becomes `open-host-call` in stored nights.

### Step 4: Leftovers removed and enforced
- Shows: nothing changes for a person.
- Screen: not needed.
- API: remove `GET /api/host-call` and `GET /api/seating/current` and their client methods; parity entries and contracts updated in the same commit.
- MCP: not needed: no tool called them (to confirm).
- Data: not needed.
- Tests: `tests/Architecture/StrategyTests.cs` and the strategy test kit; docs and READMEs reconciled.

## Permanent names
- `open-host-call`: the id of the Open host call strategy, stored in nights' snapshots; matches the lexicon's name for it. The code name `Volunteer` goes.
- `src/Selection/HostSelection/OpenHostCall/` and projects `GameKnights.Selection.HostSelection.OpenHostCall` (and `.Razor`/`.Mcp` if any): the folder and package IDs; named for what it is.
- `tests/Architecture/StrategyTests.cs`: names the check of every strategy resolved by name from the night's snapshot.
- New table and column names for the moved settings and the game-types table (Seating `NightPlacementRules.Order` and `.Settings`; `SeatingSnapshot.RuleData`; a game type table in Library): to be named in the spec and approved with it; none is invented here.
- `NightPlacementRules.Order` / `.Settings` and `SeatingSnapshot.RuleData` come from the data model in the archive and are the names to use unless Martin says otherwise.

## Architecture check
- Principle V and Architecture Rule "No module calls another module's use case": `Selection/.../SignUpNominatingHost.cs` calls `IRegister`, a GameNights use case, from an event handler. The same rule is the item's point 6. Settle by a domain event answered by GameNights, with its own refusals recorded by GameNights (Q-4).
- Rule "Each use case commits to one module's DbContext, with its outbox": the Borda points/default-strategy move and the "Volunteer" rename are data migrations across contexts in one SQLite file. A migration is not a use case, but it must copy first and drop later so no value is lost; settle with two migrations in separate steps.
- Rule "Queries go one way" (Membership ← … ← Selection ← Seating ← Notifications): moving defaults from Membership to Seating/Selection keeps the direction; but Club settings (composed in `Api/Screens`) must read Seating and Selection contracts, not the reverse. Membership must not reference Seating or Selection to write them back. Settle by the composed screen.
- Principle X (two working options at every extension point, a night's snapshot names the option for every slot): Host selection has one built strategy (Open host call) and Game offering has one (Host picks), Participant choice has one (Ranked choice), Selection mode has one (Democracy). This item does not add a second, but its test kit would fail them if it asserted two. Settle by making the strategy test kit assert behaviour per strategy and not a count of two.
- Principle IX (Parity): removing two operations needs the parity entries and the MCP side to go in the same commit; the test must pass on every commit (so Step 4 is one commit for both).
- Principle XI: no club id introduced; moves keep one club per deployment. No finding.
- Hexagonal/Screaming: the rename `Volunteer` → `OpenHostCall` makes the folder say what the club does; no finding. `PhaseKind` in Notifications' domain is a copy of another module's concept (Modular Monolith: each fact has one owning module); settle by Selection owning the phase list and Notifications reading it through Selection's Contracts.
- Constitution wording: it says "option" and "slot", the lexicon and architecture page say "strategy" and "extension point". Not a finding for this item; not changed here (rule text changes only with Martin's approved wording).
Open findings: 6

## Questions
- Q-1 One item with four merges, or split? settled: split into work packages, one PR each (one item reaches merged once; copy-then-drop migrations need separate releases). The cut is the WP gate. Reviewed: options review, `.specify/reviews/options-55.md`, 2026-12-15
- Q-2 What do nights opened before this item get? settled: freeze what each night resolves to today by the existing chain (night's own choice, else club's, else ByHand; policy likewise). The last-proposal option fails: proposals store no policy order and it would change the preselected method. Seating takes its own default on `GameNightOpened` (GameNights can no longer read it). Reviewed: options review, 2026-12-15
- Q-3 Do Club settings, `get_club_defaults`/`set_club_defaults` and the import/export file keep their shape? settled: yes, only storage moves; `ClubDefaultsScreen` (composed) validates every value before writing any. Reviewed: options review, 2026-12-15
- Q-4 Replace `IRegister` in `SignUpNominatingHost`? settled: GameNights handles the event and records a refusal in its own transaction, with the event typed where GameNights may reference it (a SharedKernel interface, as `IAuditableEvent`). A GameNights handler of Selection's event breaks query order (`BoundaryTests.cs:199`); a composed screen loses the outbox retry. Reviewed: options review, 2026-12-15
- Q-5 Phase names? settled: keep `HostCall` and `Voting` as strings; the check becomes "is in this night's mode's phase list". Aliases would give one phase two names. The import file carries no phase names. Reviewed: options review, 2026-12-15

## Decisions
- Terms follow the lexicon (Strategy, Extension point, Open host call): the lexicon is the defined vocabulary; settled by `docs/specs/lexicon.md`.
