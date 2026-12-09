# Selection: VoteScoring

**Decides:** how ballots become the score sheet the games that run are chosen from.

**Who chooses:** the club's scoring method (`ClubSettings.ScoringMethod`: Borda or Stv), through the selection mode.

**Interface:** `IVoteScoringPolicy` in `GameKnights.Selection.Contracts`.

| Option | How it works |
| --- | --- |
| [Borda](Borda/README.md) | Each ranked game gets points by its place on the ballot (3, 2 and 1 by default) and half a point when ticked OK; the most points wins. |
| [Stv](Stv/README.md) | Each ballot backs its highest choice still in the running; a game is elected once its backers reach its minimum players, and spare or dropped votes pass to the next choice. |