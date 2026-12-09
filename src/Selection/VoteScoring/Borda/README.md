# Selection.VoteScoring: Borda (being moved)

This code moves to the Borda table building strategy in `Seating/TableBuilding/Borda/` (task T132 in specs/001-first-slice/tasks.md). There, points by rank decide the games, then players are seated 1st choices first, then 2nd, and so on. It needs stack-ranked ballots. Each game's points are shown on the Build tables screen under every strategy (T146).

## How it works today

Each ranked game gets points by its place on the ballot (3, 2 and 1 by default) and half a point when ticked OK; the most points wins. Ties go to the game with more supporters, then by game id. Selection uses the scores to choose the games that run.

## Settings

`BordaSettings`, from the club's settings (they become Seating's settings in T136):

| Setting | Default |
| --- | --- |
| 1st choice (`ClubSettings.BordaFirst`) | 3 |
| 2nd choice (`ClubSettings.BordaSecond`) | 2 |
| 3rd choice (`ClubSettings.BordaThird`) | 1 |
| Ticked OK (`ClubSettings.BordaOk`) | 0.5 |

## Front ends

None of its own: the scores show on the organiser's seating page.

## Journey moments

- An organiser reads the scores on the seating page and decides the games that run.
