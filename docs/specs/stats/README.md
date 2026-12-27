# stats

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Stats/` ([README](../../../src/Stats/README.md)).

## What it owns today

The club's stats and each member's own, for a year or all time, stored as sheets in its own tables. It reads the
history through the other systems' Contracts (nights, published tables, sign-ups, nominations, ballots, game weights,
names and members' collections) and holds no history of its own.

Not here: a published yearly summary, and a true record of who played built from check-in (Feature issues #23 and
#24).

## Behaviour

- **Stored, never computed per visit.** The page and the tools show the stats as last computed.
- **Recomputed in the background.** Tables published or republished, past nights or tables imported, and a night
  cancelled or moved mark that night's year and all time out of date. People merged, or a merge undone, mark every
  period. The stats worker recomputes the marked periods every few seconds. A finished year is recomputed only
  when a change touches it.
- **What counts.** A night counts when it is not cancelled and has published tables. A table's players are its
  host, once, and its seats. So the stats count who was seated, not who turned up.
- **Choices by place.** A choice counts as the place it holds: a 3rd choice alone earns a 3rd's points and is a 3rd in
  got their pick. Someone who said any game made no wish for one, so they are left out of got their pick, most wanted and
  the wish list (#113).
- **Club tab:** most played, most wanted, most nominated, hidden gems, new to the club, got their pick, attendance
  per night, weight trend, top hosts and play streaks.
- **Me tab:** my games, did I get my pick, my nominations, hosted, played with most, new to me, my wish list and
  your weight (the average BGG weight of the tables the member played against the club's; games with no weight
  are left out).
- With #137, not built yet: the Me tab is called "My stats", most nominated "Most offered", and my nominations "My offered games".
- **My collection tab:** from the member's BGG collection in Library. A member with no BGG username sees an empty
  state. It is recomputed when collections are read again.
- **Tabs and tips.** Every tab names a panel on the page; the panels not shown are hidden. On a phone the year comes straight after the title, then the tabs. The attendance tips for the first and last bars open inwards, inside the chart. On a screen 360px wide or narrower the Weight trend months show as single letters (J F M A M J J A S O N D) instead of Jan to Dec. With #45, not built yet: the page loads the tab it shows, and each other tab when it is first chosen for a year.
- **Privacy.** Top hosts lists five only. "Played with most" is only in the member's own sheet and only returned
  to them. No stat lists who sat apart.

## Screens

| Page | Route | Who |
| --- | --- | --- |
| Stats | `/stats` | Club members |

## API and MCP tools

| Moment | API | MCP tool |
| --- | --- | --- |
| The club's stats for a year or all time | `GET /api/stats/club?year=` | `get_club_stats` |
| My own stats | `GET /api/stats/me?year=` | `get_my_stats` |
| My collection stats | `GET /api/stats/my-collection?year=` | `get_my_collection_stats` |

## Related

- Rules: [Privacy and visibility](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (Domain model: Play history, Club night
  history, Yearly summary).

The weight trend shows one bar per month that had nights in the year, not twelve fixed columns; the columns shrink to fit (short month letters at 22.5rem and below), so the chart does not scroll sideways on a 320px phone.
