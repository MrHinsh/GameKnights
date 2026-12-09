# Borda (Selection › VoteScoring)

## Why it exists

The club needs a fair, simple way to turn votes into the games that run. SSBG's sheet gave 3, 2 and 1 points for 1st, 2nd and 3rd choice, and half a point for each comment naming a game. Borda does the same sum, so results match the sheet.

## What it allows

- Organisers see each game's points and choose the games that run from them.
- Clubs set their own points for each rank.
- Attendees know that every choice they make counts for something.

## How it works

1. Voting closes.
2. Each ranked game gets points by its place on a ballot: 3, 2 or 1 by default.
3. Each game ticked as OK gets half a point.
4. The game with most points comes first. Ties go to the game with more supporters, then by game id.
5. Selection uses the points to choose the games that run, and the organiser sees them on the seating page.

This code is moving to the Borda table building strategy in `Seating/TableBuilding/Borda/` (task T132 in specs/001-first-slice/tasks.md).

---

## Settings

From `BordaSettings`, filled from the club's settings:

| Setting | What it changes | Default |
| --- | --- | --- |
| `First` | Points for a 1st choice (`ClubSettings.BordaFirst`) | 3 |
| `Second` | Points for a 2nd choice (`ClubSettings.BordaSecond`) | 2 |
| `Third` | Points for a 3rd choice (`ClubSettings.BordaThird`) | 1 |
| `Ok` | Points for a game ticked OK (`ClubSettings.BordaOk`) | 0.5 |

## Journeys

### Organiser

- Read each game's points → Build tables (`/organiser/build-tables`).
- Choose the games that run from the points → Build tables (`/organiser/build-tables`).
- Ask for the points by assistant → MCP (not built).

### Host

- None. Showing hosts the points for their own games is not built yet.

### Attendee

- None. Attendees see only the published tables (on the club link, no account needed).

## Technical

- **Extension point interface:** `IVoteScoringPolicy` in `GameKnights.Selection.Contracts`. Chosen by `ClubSettings.ScoringMethod`.
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own.
- **Projects:** `GameKnights.Selection.VoteScoring.Borda` (core). No `.Razor` or `.Mcp` project.
- **Status:** built; being moved to Seating's table building.
