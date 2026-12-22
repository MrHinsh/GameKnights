# Design analyze: design 13, a choice stays in its cell on Sheet view

The working tree, uncommitted (`docs/specs/lexicon.md` left out, as its change is not part of this design). Checked against `docs/specs` (all systems), `rules.md`, `lexicon.md`, `docs/guides`, `docs/design-canvas`, the root README and the READMEs under `src/`. Approved for Sheet view only; My picks and the Night page do not change.

## Findings

None.

## What agrees

- `docs/specs/rules.md` lines 76-77, `docs/specs/selection/behaviour.md` lines 44-45 and the Sheet view board say the same: a 3rd choice stays 3rd, and clearing a cell moves nothing else. The rule and the board also cover a host withdrawing a game.
- Both spec lines are marked #113, so neither claims that Sheet view is built today.
- `rules.md` "Ranked picks" and the behaviour page's lines on Pick and reordering describe My picks, which does not change.
- `docs/guides` and the root README do not mention Sheet view, so nothing there needs changing until #113 brings it.
- `docs/specs/lexicon.md`, "Ballot" and "Picks", still fit.

## For Martin

1. **What a lone 3rd is worth is not settled in words.** `rules.md` line 119 gives "1 for a 3rd". The #113 worktree keeps the cell on screen, but its `docs/specs/selection/behaviour.md` lines 33-35 say scoring, table building and stats read the picks with the empty places left out. A lone 3rd would then score 3 points and be seated in the 1st-choice round. That does not fit "If you save a game as your 3rd it's your 3rd", but Martin's approval speaks only of the cells. It needs their answer before #113 is finished.
2. **The new rule's wording.** `rules.md` lines 76-77 follow Martin's words; the exact text should be shown to them with the rest.

## Code-side items for the builder

All belong to #113, which builds Sheet view.

1. The #113 worktree already keeps the places (`Ballot.Places`, `RankPlaces.cs`, `SheetView.razor`). `Ballot.Ranks` still drops the empty ones. If a lone 3rd counts as a 3rd, these must read places instead: the points and `PlaceOf` in `SeatingSlots.cs`, `Borda.cs` line 69, `Stv.cs` line 230, `SeatingScreen.cs` lines 206, 254 and 368, and `StatsCalculator.cs` lines 269 and 309.
2. The worktree says My picks closes any gap made on Sheet view when picks are saved there. Martin has said My picks does not change, so this stands; it means a 3rd can move up once the person edits on My picks.
3. When #113 merges, `docs/specs/selection/behaviour.md` will describe the rule twice: lines 44-45 on main and lines 31-36 in the worktree. Keep the worktree's fuller text once.
4. The worktree's `docs/specs/rules.md` does not have the new rule yet; it comes from main.

Open findings: 0
