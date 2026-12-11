# Stats

The club's stats and each member's own (boards 34 and 34b, T249), at `/stats`, `GET /api/stats/club?year=`,
`GET /api/stats/me?year=` and the MCP tools `get_club_stats` and `get_my_stats`.

- **Stored, never computed per visit.** `GameKnights.Stats` reads the history through the other capabilities'
  Contracts (nights, published tables, sign-ups, offers, ballots, game weights, names), computes the club's and every
  member's stats for each year and for all time (`Domain/StatsCalculator`), and stores them as sheets in its own
  tables (`stats_StatsSheet`).
- **Recomputed in the background.** Tables published or republished, past nights or tables imported, a night
  cancelled, restored or moved mark that night's year and all time out of date (`stats_StaleStats`); people merged or a
  merge undone mark every period. The workers' `StatsWorker` recomputes the marked periods every few seconds; with
  nothing ever computed it computes every period. A finished year is recomputed only when a change touches it.
- **Counts:** a night counts when it is not cancelled and has published tables; a table's players are its host once
  and its seats.
- **Privacy:** top hosts lists five only; "Played with most" is only in the member's own sheet and only returned to
  them; no stat lists who sat apart.
