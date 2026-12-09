# Selection

## Why it exists

Before tables can be built, the club needs hosts, games on offer and everyone's wishes. Selection runs those steps in order and keeps the ballots. In the design it scores nothing: the games that run are decided at table building, in Seating.

## What it owns

Selection modes, phases (host call and voting), hosts, nominations and ballots. Today it also scores votes and chooses the games that run, until that moves to Seating.

Projects: `GameKnights.Selection` (Domain/, Application/, Data/ and Api/), `GameKnights.Selection.Contracts` (requests, responses, events, queries and extension point interfaces), and `GameKnights.Selection.Razor` (screens).

## Extension points

- [Modes](Modes/README.md): the whole recipe for a night.
- [HostSelection](HostSelection/README.md): who hosts.
- [GameOffering](GameOffering/README.md): which games are offered.
- [ParticipantChoice](ParticipantChoice/README.md): how attendees say what they want.
- [VoteScoring](VoteScoring/README.md): how ballots become scores (moving to Seating).
- Host suggestions: games suggested to a host (not built).

## Shared screens

- The phase banner (`GameKnights.Selection.Razor`), shown on the night's pages.
