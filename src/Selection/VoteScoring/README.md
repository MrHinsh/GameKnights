# VoteScoring

## Why it exists

Votes must become a decision about which games run. Clubs may prefer different counting rules. In the design, this moves to Seating's table building, where the games and seats are decided together (tasks T132, T135 and T143 in specs/001-first-slice/tasks.md).

## What choosing it decides

How ballots become scores, which Selection uses today to choose the games that run. The club chooses, by `ClubSettings.ScoringMethod`.

## How the choices differ

Borda adds up points by rank, as the sheet did. STV fills games with the people who want them most and passes spare votes on.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [Borda](Borda/README.md) | Points by place on the ballot (3, 2 and 1 by default) and half a point when ticked OK. | Built; superseded by the Borda table building strategy (src/Seating/TableBuilding/Borda) |
| [Stv](Stv/README.md) | Each ballot backs its highest choice still running; a game is elected once its backers reach its minimum players. | Built; superseded by the STV table building strategy (src/Seating/TableBuilding/Stv) |
