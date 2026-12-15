# Bug Assessment: Past sheet weeks score higher than the sheet's Vote Stats (SC-005 not met)

- **Slug**: 53-past-sheet-weeks-score-higher-than-the-s
- **Created**: 2026-12-15
- **Source**: GitHub issue #53 (read with `gh issue view 53`; no URL supplied) and `specs/53-past-sheet-weeks-score-higher-than-the-s/item.md`
- **Verdict**: valid
- **Severity**: medium

## Report (summarized)

Golden-master test `Every_past_sheet_weeks_points_match_its_Vote_Stats` skips with "Product bug: N of M games score more than Vote Stats, only because hosts' default ballots (FR-016a) are counted on past sheet weeks." Expected: each game's points on an imported past week equal the sheet's Vote Stats (3, 2, 1, 0.5; SC-005). Actual: imported weeks carry a default ballot for each host who cast none on the sheet, and the points view counts it. Done when the test passes with no skip.

## Symptom

On imported past weeks, a host with nominations and no sheet ballot gets a computed default ballot (their own nominations, preferred first). It adds points the sheet never recorded. Expected: only ballots cast on the sheet count.

## Reproduction

1. Run `dotnet test tests/Integration --filter FullyQualifiedName~GoldenMaster` against `tests/assets/senario-democracy-01.json`.
2. The test skips: 109 of 2551 games score above Vote Stats (e.g. 2025-04-21 Slay the Spire: app 23.5, sheet 20.5). Recorded in item.md as reproduced 2026-12-15 on main aba0bc6; I did not rerun it.
3. Cause check: 40 host-nights across 85 weeks have nominations and no sheet ballot. That is item.md's finding; I did not re-verify the count.

## Suspected Code Paths

- `src/Selection/GameKnights.Selection/Domain/Votes/Ballot.cs:73` `WithHostDefaults` — adds a default for every host with no cast ballot, with no regard to the night's kind.
- `src/Selection/GameKnights.Selection/Application/SelectionApplication.cs:542` `GetOfferedGamesAsync` and `:559` `CountingAsync` — both call `WithHostDefaults` unconditionally. `GetBallotsAsync` and `GetBallotAsync` go through `CountingAsync`, and Seating (`SeatingApplication.cs:511`) reads them to score.
- `src/Hosts/GameKnights.Api/Screens/ClubImport.cs:834` and `RecordPastSelection` (`SelectionApplication.cs:571`) — the import writes only cast ballots, so the data is right. The fault is on read.
- `tests/Integration/GoldenMasterTests.cs:145-150` — the `Assert.Skip` to remove once fixed.

## Root Cause Hypothesis

FR-016a and `docs/specs/rules.md:64` give hosts a default ballot on every night, with no scope. Imported nights are scheduled and closed, never opened, so they have no phases (`GameNightsApplication.cs:287-293`, per item.md). The read path cannot tell "no vote cast on the sheet" from "host has not yet changed their default". Confidence: high.

## Proposed Remediation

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

## Assumptions

- Root cause: host defaults are counted on imported past weeks. Validated: the golden-master test run on main aba0bc6 (2026-12-15) skips with 109 of 2551 games above Vote Stats, each explained only by defaults.
- Every app-run night that can take nominations or ballots has a Voting phase. Validated: `SetUpPhases` (SelectionApplication.cs:147-162) adds a Voting phase on every `GameNightOpened`, the only way a night is opened.
- Imported nights have no phases. Validated: the import schedules and closes nights without opening them (GameNightsApplication.cs:287-293), so `GameNightOpened` never fires for them.

## Risks & Considerations

- A night with a Voting phase that was later reopened or cleared is unaffected, since it still has the phase.
- Stats already excludes defaults (`StatsApplication.cs:94`) and the export drops them (`ClubExportScreen.cs:100`). Both stay correct.
- No screen, API operation or MCP tool changes, so parity is unaffected. Docs changes need the spec reconciliation described in AGENTS.md.

## Open Questions

- None blocking. Q-1 (rules wording) is answered and approved by Martin, 2026-12-15.
