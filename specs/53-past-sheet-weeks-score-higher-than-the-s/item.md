---
purpose: Every imported past sheet week scores each game exactly as the sheet's Vote Stats (SC-005), so the golden-master test passes with no skip.
paths:
  - src/Selection/**
  - tests/Integration/GoldenMasterTests.cs
  - tests/Unit/Selection/**
  - tests/E2E/ImportRealFileJourneyTests.cs
  - tests/E2E/HistoryPastNightsTests.cs
  - tests/E2E/PastNightPageTests.cs
  - tests/E2E/HostAfterVotingTests.cs
  - docs/specs/selection/**
  - docs/specs/rules.md
  - specs/53-*/**
---

# #53 Past sheet weeks score higher than the sheet's Vote Stats (SC-005 not met)

Run: fc0579fe

## Sources read
- docs/specs/rules.md:64: "A host's picks default to their own nominations, preferred game first, until they change them." No scope by night.
- docs/archive/001-first-slice/ (read-only): FR-016a (host default picks), SC-005 (past weeks' points equal Vote Stats at 3/2/1/0.5).
- src/Selection/GameKnights.Selection.Contracts/PastSelection.cs: the import writes past nights "straight as they stood".
- src/GameNights/GameKnights.GameNights/Application/GameNightsApplication.cs:287-293: imported nights are scheduled and closed, never opened, so they have no phases.
- Not read: nkda-speckit's shared lexicon (outside this worktree).

## Scope
- In: Selection's rule for when a host's default ballot counts (`SelectionQueries.CountingAsync`, `GetOfferedGamesAsync`); remove the `Assert.Skip` in the golden-master test; a unit test for the new rule; the rules and Selection behaviour pages.
- Out: the import, export and club-import contract; Seating; live nights and app-run past nights (their defaults still count); any screen, API operation or MCP tool.

## Reproduction

1. Run `dotnet test tests/Integration --filter FullyQualifiedName~GoldenMaster` against `tests/assets/senario-democracy-01.json`.
2. The test skips: 109 of 2551 games score above Vote Stats (e.g. 2025-04-21 Slay the Spire: app 23.5, sheet 20.5). Recorded in item.md as reproduced 2026-12-15 on main aba0bc6; I did not rerun it.
3. Cause check: 40 host-nights across 85 weeks have nominations and no sheet ballot. That is item.md's finding; I did not re-verify the count.

## Principles check
- I. No Harder Than the Sheet: holds (past weeks now match the sheet).
- II. Rules, Not AI: holds.
- III. Organisers Have the Final Say: not affected.
- IV. Keep Data Small, Keep It Fixable: holds (no stored change; fixed on read).
- V. Named After the Club's Work: not affected.
- VI. Help on Every Screen: not affected.
- VII. Login Required Is Shown, Not Hidden: not affected.
- VIII. Open Votes, Private Reasons: not affected.
- IX. Parity: not affected (no screen, operation or tool changes).
- X. Two Working Options at Every Extension Point: not affected.
- XI. One Club per Deployment: not affected.
- XII. Accessible on Phone and Desktop: not affected.
- XIII. No Design, No Page: not affected.
- XIV. The App Carries the Workflow, Not the Conversation: not affected.
- XV. Free and Open Source: not affected.

## Assumptions
- Imported nights never have a Voting phase, and every app-run night that reaches Build tables has one. Validated for imports: GameNightsApplication.cs:287-293 (Schedule + Close, no open). Not validated for every app-run path: checked in the spec.

## Rubber duck
On the sheet, a host who voted for nothing adds no points. The app gives every host with no ballot a default of their own nominations on every night, including weeks the import brought in, so those weeks score higher than the sheet. The fix: Selection adds host defaults only on nights that were opened for voting (have a Voting phase). Imported nights then count only the ballots cast on the sheet. Live nights and app-run past nights are unchanged, so Build tables after voting closes still counts defaults. Gap: the rule text in rules.md has no scope, so it must change, and that is Martin's wording to approve (Q-1).

## Vertical slice
### Step 1: an imported past week shows the sheet's points
- Shows: the points on an imported past night's Build tables / past night view equal the sheet's Vote Stats.
- Screen: not needed: existing screens show the corrected points; no screen changes.
- API: not needed: existing operations return the corrected ballots; no operation changes (parity unaffected).
- MCP: not needed: existing tools return the corrected ballots; no tool changes.
- Data: not needed: defaults are never stored, so no migration; deployed imports are fixed on read. Selection's domain adds host defaults only on a night with a Voting phase; `CountingAsync` and `GetOfferedGamesAsync` pass that fact in.
- Tests: golden master passes with no skip; unit test for no defaults on a never-opened night.
- Docs: rules.md and docs/specs/selection behaviour page.

## Permanent names
None

## Architecture check
- Modular Monolith: stays inside Selection; no cross-module read added. No finding.
- Hexagonal / Clean: rule lives in Selection's domain; the phase fact comes from Selection's own repository. No finding.
- Screaming: no new generic names. No finding.
Open findings: 0

## Decisions
- Way out A (no defaults on nights never opened for voting) over B (import stores empty ballots: invents data, changes export), C (Seating or the test filters: wrong module, or changes app-run nights) and D (import marker: needs a migration). Settled by: Fable assessment, 2026-12-15.

## Questions
- Q-1 Approve this wording for docs/specs/rules.md: "A host's picks default to their own nominations, preferred game first, until they change them. A night brought in by the club import counts only the ballots cast on the sheet; no default is added." answered
  Reviewed: Fable, 2026-12-15
  Answered: approved as written, by Martin, 2026-12-15

## End-to-end scenarios

- `tests/E2E/ImportRealFileJourneyTests.cs` `A_real_clubs_file_previews_imports_and_the_result_is_still_there_after_a_reload`: an imported past week reads back with only its sheet ballots counted.
- `tests/E2E/HistoryPastNightsTests.cs` `The_import_creates_past_nights_with_tables_fills_a_night_without_tables_and_adds_nothing_twice`: imported nights stay past nights with no added default ballots.
- `tests/E2E/PastNightPageTests.cs` `A_past_night_shows_its_tables_with_the_host_counted_once_the_games_offered_who_came_and_the_nights_either_side`: the past-night view's offered games and counts still hold after the change.
- `tests/E2E/HostAfterVotingTests.cs` `After_voting_closes_an_organiser_changes_players_and_expansions_and_the_host_cannot`: an app-run night that was opened for voting still counts host defaults after voting closes.

## Spec

Working spec: `specs/53-past-sheet-weeks-score-higher-than-the-s/assessment.md` (the bug assessment the operator approves).

## Cause

Cause: FR-016a and docs/specs/rules.md:64 give hosts a default ballot on every night, with no scope. Imported nights are scheduled and closed, never opened, so they have no phases (GameNightsApplication.cs:287-293, per item.md). The read path cannot tell "no vote cast on the sheet" from "host has not yet changed their default". Confidence: high.

FR-016a and `docs/specs/rules.md:64` give hosts a default ballot on every night, with no scope. Imported nights are scheduled and closed, never opened, so they have no phases (`GameNightsApplication.cs:287-293`, per item.md). The read path cannot tell "no vote cast on the sheet" from "host has not yet changed their default". Confidence: high.


## Proposed fix

Fix: Preferred (item.md way out A): defaults count only on a night that was opened for voting, meaning it has a Voting phase. CountingAsync and GetOfferedGamesAsync read the night's phases from Selection's own repository (repo.GetPhasesAsync) and pass that fact to WithHostDefaults. When the night has no Voting phase, only cast ballots count. Nothing is stored, so there is no migration and deployed imports are fixed on read. Rules wording is approved (Q-1): add "A night brought in by the club import counts only the ballots cast on the sheet; no default is added."

**Preferred** (item.md way out A): defaults count only on a night that was opened for voting, meaning it has a Voting phase. `CountingAsync` and `GetOfferedGamesAsync` read the night's phases from Selection's own repository (`repo.GetPhasesAsync`) and pass that fact to `WithHostDefaults`. When the night has no Voting phase, only cast ballots count. Nothing is stored, so there is no migration and deployed imports are fixed on read. Rules wording is approved (Q-1): add "A night brought in by the club import counts only the ballots cast on the sheet; no default is added."

**Alternatives** (rejected in item.md):
- B: the import stores empty ballots. Invents data and changes the export.
- C: Seating or the test filters defaults. Wrong module, and it changes app-run nights.
- D: an import marker on the night. Needs a migration.

**Files likely to change**:
- `src/Selection/GameKnights.Selection/Domain/Votes/Ballot.cs`
- `src/Selection/GameKnights.Selection/Application/SelectionApplication.cs`
- `tests/Integration/GoldenMasterTests.cs` (remove the skip)
- `tests/Unit/Selection/**`
- `docs/specs/rules.md` and the Selection behaviour page under `docs/specs/selection/`

**Tests to add or update**:
- Unit: a never-opened night gets no host defaults, and a night with a Voting phase still gets them.
- Golden master passes with no skip.
- Keep or extend the existing tests for app-run nights counting defaults.


Design approved: not needed: no screen changes; existing screens show the corrected points.

## Slice reached
Slice reached: Step 1: an imported past week shows the sheet's points: src/Selection/GameKnights.Selection/Application/SelectionApplication.cs (CountingAsync and GetOfferedGamesAsync add host defaults only on a night opened for voting) and src/Selection/GameKnights.Selection/Domain/Votes/Ballot.cs; proven by tests/Integration/GoldenMasterTests.cs passing with no skip.
- Screen: not needed: existing screens show the corrected points.
- API: not needed: no operation changes.
- MCP: not needed: no tool changes.
- Data: not needed: defaults are never stored; no migration.

## Docs updated
- selection: `docs/specs/selection/behaviour.md`: "A night the club import brought in was never opened"

## Docs reconciled
- docs/specs/: rules.md and selection/behaviour.md changed in this pull request; they now say an imported night counts only the ballots cast on the sheet, no default added. No other page under docs/specs/ states the host-default rule (searched).
- docs/guides/: not needed: no guide describes host default picks (searched).
- src/Selection/README.md: not needed: it does not describe the host-default rule.
- README.md (root): not needed: it does not describe scoring rules.

## Feature check
Run locally on head 35aa939 (this worktree's GameKnights.Host on http://localhost:5183; Build.ps1 -Target Run could not bind, because port 5080 is held by another checkout's host), scenario file imported through Admin › Import, signed in as the sample organiser.
- Build tables, imported past night 2025-04-21, desktop (1366x900): works: Slay the Spire 20.5, Black Orchestra 4.5, Finspan 1, equal to the sheet's Vote Stats (main gave 23.5, 6.5, 2.0). Matches the design canvas (board 16): no layout change. Screenshot: C:\Users\MartinHinshelwoodNKD\.claude\projects\D--source-repos-BoardGameClub--claude-worktrees-silly-hermann-f79975\c9565444-9201-4f59-a9c5-6ebb41a79c05\tool-results\mcp-Claude_Browser-blob-1797350566854-lrngfu.jpg
- Build tables, same night, phone (375x812): works: Slay the Spire 20.5 in Games by points. Matches the design canvas. Screenshot: C:\Users\MartinHinshelwoodNKD\.claude\projects\D--source-repos-BoardGameClub--claude-worktrees-silly-hermann-f79975\c9565444-9201-4f59-a9c5-6ebb41a79c05\tool-results\mcp-Claude_Browser-blob-1797350593656-gm77wp.jpg
- Live nights still count host defaults: covered by E2E HostAfterVotingTests (passed on 35aa939); no screen changed, so no other journey feature is affected.
Confidence: 90%
Reasons:
- The imported week's points equal Vote Stats on the screen at phone and desktop, and the golden master passes over all 2,551 games.
- A live night's defaults are checked only by E2E HostAfterVotingTests, not by hand.

## Output done evidence

# Output Done: #53
- Automated: full suite 1554 (1478 passed, 0 failed, 76 skipped); golden master passes with no skip; Selection unit tests 81/81; E2E 381 (305 passed, 0 failed) on 35aa939, proof recorded.
- Manual: imported 2025-04-21 week scores Slay the Spire 20.5, Black Orchestra 4.5, Finspan 1 on Build tables at desktop and phone, equal to Vote Stats.
- Not checked by hand: a live night's host defaults (covered by E2E HostAfterVotingTests only).
Confidence: 90%
Reasons:
- The imported week's points equal Vote Stats on the screen at phone and desktop, and the golden master passes over all 2,551 games.
- A live night's defaults are checked only by E2E HostAfterVotingTests, not by hand.


