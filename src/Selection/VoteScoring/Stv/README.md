# Stv (Selection › VoteScoring)

## Why it exists

Points can favour a game many people like a little over one some people love. STV (single transferable vote) fills games with the people who want them most, then passes spare votes on. It suits clubs that want each table full of people who chose that game.

## What it allows

- Organisers choose games that each have enough keen players to fill a table.
- Attendees whose first choice is full or dropped still count, through their next choice.

## How it works

1. Voting closes.
2. Each ballot backs its highest choice still in the running.
3. A game is elected once its backers reach its minimum players. Spare votes pass to each backer's next choice.
4. If no game is elected in a round, the weakest game is dropped and its votes pass on.
5. It elects at most one game per table of the night. Only elected games run.

This code is being rewritten as the STV table building strategy in `Seating/TableBuilding/Stv/` (task T143 in specs/001-first-slice/tasks.md).

---

## Settings

From `StvSettings`:

| Setting | What it changes | Default |
| --- | --- | --- |
| None | `StvSettings` has no settings; the night's number of tables limits how many games are elected | — |

## Journeys

### Organiser

- Read the results and rounds → Build tables (`/organiser/build-tables`).
- Choose the games that run from them → Build tables (`/organiser/build-tables`).
- Ask for the rounds by assistant → MCP (not built).

### Host

- None.

### Attendee

- None. Attendees see only the published tables (on the club link, no account needed).

## Technical

- **Extension point interface:** `IVoteScoringPolicy` in `GameKnights.Selection.Contracts`. Chosen by `ClubSettings.ScoringMethod`.
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own.
- **Projects:** `GameKnights.Selection.VoteScoring.Stv` (core). No `.Razor` or `.Mcp` project.
- **Status:** built; being rewritten as Seating's STV table building strategy.
