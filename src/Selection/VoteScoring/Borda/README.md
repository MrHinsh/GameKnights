# Selection.VoteScoring: Borda

## How it works

Each ranked game gets points by its place on the ballot (3, 2 and 1 by default) and half a point when ticked OK; the most points wins. Ties go to the game with more supporters, then by game id.

## Settings

`BordaSettings`, from the club's settings:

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
