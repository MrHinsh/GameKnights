# Seating

## Why it exists

Seating about 50 people by hand took an organiser an evening. Seating decides who sits where, gives the organiser a draft to adjust, and tells everyone once tables are published. The organiser always has the final say.

## What it owns

Tables, seats, the draft and the published tables; the organiser's overrides. Table building is being reworked (tasks T130 to T145 in specs/001-first-slice/tasks.md).

Projects: `GameKnights.Seating` (Domain/, Application/, Data/ and Api/), `GameKnights.Seating.Contracts` (requests, responses, events, queries and slot interfaces), and `GameKnights.Seating.Razor` (screens).

## Slots

- [Approaches](Approaches/README.md): how tables are drafted and published (being replaced).
- [Allocators](Allocators/README.md): how people are put at tables (being replaced).
- [Analyses](Analyses/README.md): what is shown beside a draft.

## Shared screens

- Seating (`/organiser/seating`): the organiser's draft, points, seats and Publish. It becomes the Build tables screen.
- Tables: the published tables, on the club link's night page (`/n/{link}/nights/{nightId}`), first names only, no account needed.
