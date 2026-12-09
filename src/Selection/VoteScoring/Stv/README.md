# Selection.VoteScoring: Stv (being moved)

This code is rewritten as the STV table building strategy in `Seating/TableBuilding/Stv/` (task T143 in specs/001-first-slice/tasks.md, feature 002). There, it fills the most-wanted games first and passes their surplus on, and drops the weakest only when no game is full. It needs stack-ranked ballots and warns when players can rank 3 or fewer games.

## How it works today

Each ballot backs its highest choice still in the running; a game is elected once its backers reach its minimum players, and spare or dropped votes pass to the next choice. It elects at most one game per table, and only elected games run.

## Settings

`StvSettings`: none of its own; the night's number of tables limits how many games are elected.

## Front ends

None of its own: the scores show on the organiser's seating page.

## Journey moments

- An organiser reads the scores and rounds on the seating page and decides the games that run.
