# Design analyze: designs 15 and 16, the Host card's cells and a host's own choices

The working tree, uncommitted (`docs/specs/lexicon.md` left out, as its change is not part of these designs). Checked against `docs/specs` (all systems), `rules.md`, `lexicon.md`, `docs/guides`, `docs/design-canvas`, the root README and the READMEs under `src/`. `design-analyze-15.md` and `design-analyze-16.md` hold the same text.

## Findings

None.

## What agrees

- **Game cells (15).** `docs/specs/rules.md` lines 70-71, `docs/specs/selection/behaviour.md` lines 44-46 and the Sheet view board say the same: a game stays in the cell it was put in, a new one replaces it, and clearing moves nothing else. Both spec lines are marked #113, so neither claims Sheet view is built.
- **A host's own games (16).** `rules.md` ("A host's picks default to their own nominations", preferred first), `selection/behaviour.md` line 48, `docs/guides/hosts.md` line 45, `docs/specs/game-nights/behaviour.md` line 44 and both boards agree.
- **Counts.** `game-nights/behaviour.md` says game cards show how many picked each game. The Night page's note adds that a host's own games count like any others.
- `docs/guides/members.md`, `docs/guides/organisers.md`, `pages.md` and the root README need no change.

## Notes, not counted

- `docs/specs/game-nights/behaviour.md` line 44 now runs past the wrap width of the lines around it.
- What a lone 3rd choice is worth in points and table building is still as recorded in `design-analyze-13.md`: the #113 worktree leaves empty places out of `Ballot.Ranks`. It is outside these two designs.

## Code-side items for the builder

Items 1 to 4 belong to #113, which builds Sheet view.

1. `src/Hosts/GameKnights.Api/Screens/SheetViewScreen.cs` in the #113 worktree lists a host's games with the preferred one first (`OrderByDescending(x => x.Host.Preferred)`) and keeps no cell for a game. Marking a game preferred would move it, and a game put in Game 2 alone would show in Game 1. Each nomination needs its cell stored and returned, through the API and `get_sheet_view`.
2. With all three cells full, choosing a game replaces the one in the tapped cell. The shared finder must not refuse there with "You host 3 of 3", though it still does on Host games.
3. Clear on a Game cell withdraws that nomination, so it is audited as a withdrawal, and other people's cells that held the game empty too.
4. A host's stand-in picks fill from the 1st Choice down, preferred first, whichever Game cells are filled.
5. On main, a host's default ballot already exists (`Ballot.IsDefault`) and `OpenLinkScreen.cs` line 124 passes it to the Night page. Check that the built page shows those picks and counts them, as the board does. `StatsApplication.cs` line 94 and the club export leave default picks out; nothing in these designs changes that.
6. When #113 merges, `docs/specs/selection/behaviour.md` will describe Sheet view's cells twice: lines 44-46 on main and lines 31-36 in the worktree. The worktree's text has no Game cells yet, so add them there and keep one.

Open findings: 0
