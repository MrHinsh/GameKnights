# stats

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Stats/` ([README](../../../src/Stats/README.md)).

## What it owns

The club's stats and each member's own, for a year or all time, stored as sheets in its own tables. It reads the history
through the other systems' Contracts (nights, published tables, sign-ups, nominations, ballots, game weights, names and
members' collections) and holds no history of its own.

The stats count who was seated, not who turned up: the app has no check-in to build a true record of who played. There
is no published yearly summary.

## Screens

| Page | Route | Who |
| --- | --- | --- |
| Stats | `/stats` | Members with an account |

## API and MCP tools

| Moment | API | MCP tool |
| --- | --- | --- |
| The club's stats for a year or all time | `GET /api/stats/club?year=` | `get_club_stats` |
| My own stats | `GET /api/stats/me?year=` | `get_my_stats` |
| My collection stats | `GET /api/stats/my-collection?year=` | `get_my_collection_stats` |

## Behaviour

### What counts

- **Nights and players.** A night counts when it is not cancelled and has published tables. A table's players are its
  host, once, and its seats.
- **Choices by place.** A choice counts as [the place it holds](../rules.md#voting): a 3rd choice alone earns a 3rd's
  points and is a 3rd in "Got their pick".
- **Any game.** Someone who said any game made no wish for one, so they are left out of "Got their pick", "Most wanted"
  and the wish list.
- **Privacy.** What the stats keep to themselves is in [rules.md](../rules.md#privacy-and-visibility).

### When they are worked out

- **Stored, never computed per visit.** The page and the tools show the stats as last computed.
- **Recomputed in the background.** The stats worker recomputes the periods marked out of date every few seconds. A
  finished year is recomputed only when a change touches it.

| Change | Marks out of date |
| --- | --- |
| Tables published or republished; a published seat freed by a withdrawal (`PublishedSeatFreed`); past nights, their tables, or their nominations and ballots imported; a night cancelled, put back or moved | That night's year (both years, for a move between them), and all time |
| People merged, or a merge undone | Every period |
| Members' collections read again | My collection |

### The page

- **Club tab:** most played, most wanted, most offered, hidden gems, new to the club, got their pick, attendance per
  night, weight trend, top hosts and play streaks.
- **My stats tab:** my games, did I get my pick, my offered games, hosted, played with most, new to me, my wish list and
  your weight. Your weight is the average BGG weight of the tables the member played against the club's; games with no
  weight are left out.
- **My collection tab:** from the member's BGG collection in Library. A member with no BGG username sees an empty state.
- **Loading.** The page loads the tab it shows, and each other tab when it is first chosen for a year. Every tab names a
  panel on the page, and the panels not shown are hidden.
- **On a phone** the year comes straight after the title, then the tabs.
- **Attendance.** The tips for the first and last bars open inwards, inside the chart.
- **Weight trend.** One bar for each month that had nights in the year. The columns shrink to fit, so the chart does not
  scroll sideways on a 320px phone. On a screen 360px wide or narrower the months show as single letters (J F M A M J J
  A S O N D) instead of Jan to Dec.

## Related

- Rules: [Privacy and visibility](../rules.md#privacy-and-visibility).
- Design history: [docs/archive/design.md](../../archive/design.md) (Domain model: Play history, Club night history,
  Yearly summary).
