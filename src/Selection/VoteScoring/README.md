# Selection: VoteScoring (being moved)

This folder is old code. In the design Selection scores nothing: voting only collects ballots, and Seating decides the games that run at table building. The code here moves to Seating's table building strategies (tasks in specs/001-first-slice/tasks.md); the `Seating/TableBuilding/` folders do not exist yet.

**What the code does today:** `IVoteScoringPolicy` in `GameKnights.Selection.Contracts` turns ballots into a score sheet, and Selection chooses the games that run from it. The club's `ClubSettings.ScoringMethod` (Borda or Stv) picks one.

| Folder | Today | Where it goes |
| --- | --- | --- |
| [Borda](Borda/README.md) | Points by place on the ballot (3, 2 and 1 by default) and half a point when ticked OK; the most points wins. | The Borda table building strategy, `Seating/TableBuilding/Borda/` (T132) |
| [Stv](Stv/README.md) | Each ballot backs its highest choice still in the running; a game is elected once its backers reach its minimum players. | The STV table building strategy, `Seating/TableBuilding/Stv/` (T143, feature 002) |

T135 then removes scoring and the games that run from Selection, and T136 moves the Borda weights and `ScoringMethod` out of the club's settings.
