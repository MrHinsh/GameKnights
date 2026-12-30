# Stats

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

The club's stats and each member's own (boards 34 and 34b), at `/stats`, `GET /api/stats/club?year=`,
`GET /api/stats/me?year=` and the MCP tools `get_club_stats` and `get_my_stats`; and each member's My collection tab, at `GET /api/stats/my-collection?year=` and the MCP tool `get_my_collection_stats`. The
page loads the tab it shows, and each other tab when it is first chosen for a year.

- **Stored, never computed per visit.** `GameKnights.Stats` reads the history through the other capabilities'
  Contracts (nights, published tables, sign-ups, nominations, ballots, game weights, names), computes the club's and every
  member's stats for each year and for all time (`Domain/StatsCalculator`), and stores them as sheets in its own
  tables (`stats_StatsSheet`).
- **Recomputed in the background.** Tables published or republished, a published seat freed by a withdrawal (`PublishedSeatFreed`), past nights or tables imported, a night
  cancelled, restored or moved mark that night's year and all time out of date (`stats_StaleStats`); people merged or a
  merge undone mark every period. The workers' `StatsWorker` recomputes the marked periods every few seconds; with
  nothing ever computed it computes every period. A finished year is recomputed only when a change touches it.
- **Counts:** a night counts when it is not cancelled and has published tables; a table's players are its host once
  and its seats.
- **Choices by place**: a choice counts as the place it holds, so a 3rd alone earns 1 vote point and is a 3rd in
  "Got their pick". Someone who said any game made no wish for a game: they are left out of "Got their pick", the points and
  the wish list.
- **Privacy:** top hosts lists five only; "Played with most" is only in the member's own sheet and only returned to
  them; no stat lists who sat apart.
- **Your weight** (My stats tab): the average BGG weight of the tables the member played against the club's, the share of
  other members with a lower average, and the monthly averages; games with no weight are left out. Stored in the
  member's sheet.
- **My collection**: from the members' BGG collections in Library (owned and want-to-play), stored per linked
  member per period as sheets of kind `collection`. They are recomputed with their period, and for every period when
  the collections' stamp (one row per linked member, `stats_StatsSource`) changes: a member linked, unlinked, or had
  their collection read again. A member with no BGG username gets the empty state.
