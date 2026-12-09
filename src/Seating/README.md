# Seating

Table building: the games that run and who sits where, decided together; the draft plan, the organiser's overrides and the published tables.

## Projects

- `GameKnights.Seating`: rules (Domain/), use cases (Application/), data (Data/) and API endpoints (Api/).
- `GameKnights.Seating.Contracts`: the only code shared across the API: requests, responses, events, queries and extension point interfaces.
- Screens: `GameKnights.Seating.Razor`: the organiser's seating page (`/organiser/seating`, to become the Build tables screen, tasks.md T140), its move-to control, and the read-only tables link (`/t/{token}`).

## API

None of its own yet; its operations are in the cross-capability screens of `GameKnights.Api`.

## Extension points

Each extension point's strategy is chosen by name from settings and resolved through its `OptionRegistry`; Seating never names a strategy.

| Extension point | What it decides |
| --- | --- |
| Table building | The games that run and who sits where. Strategies: By hand (Democracy's default), Borda, STV, Players claim seats. Each game's points and Voters by game are always shown on the Build tables screen, whichever strategy runs. |
| [Analyses](Analyses/README.md) | Reports shown beside a draft to help build tables (none built yet) |

Table building is being reworked (tasks T130 to T145 in specs/001-first-slice/tasks.md). Its strategies will live in `TableBuilding/ByHand/`, `TableBuilding/Borda/`, `TableBuilding/Stv/` and `TableBuilding/PlayersClaimSeats/`; those folders do not exist yet. Until then the code is in [Approaches](Approaches/README.md), [Allocators](Allocators/README.md) and Selection's [VoteScoring](../Selection/VoteScoring/README.md).
