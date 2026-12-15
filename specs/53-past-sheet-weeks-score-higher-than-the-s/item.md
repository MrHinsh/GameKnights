---
purpose: Every imported past sheet week scores each game exactly as the sheet's Vote Stats (SC-005), so the golden-master test passes with no skip.
paths:
  - src/Selection/**
  - tests/Integration/GoldenMasterTests.cs
  - tests/Unit/Selection/**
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
1. On main (aba0bc6), `dotnet test tests/Integration --filter FullyQualifiedName~GoldenMaster` → skipped: "109 of 2551 games score more than Vote Stats, only because hosts' default ballots (FR-016a) are counted on past sheet weeks. First: 2025-04-21 Slay the Spire: The Board Game (338960): app 23.5, Vote Stats 20.5; …"
2. In `tests/assets/senario-democracy-01.json`, 40 host-nights across 85 weeks have nominations and no sheet ballot; each gets a default ballot, which adds the extra points.

Reproduced on: locally, worktree at main aba0bc6, by running the golden-master integration test against tests/assets/senario-democracy-01.json (2026-12-15).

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
