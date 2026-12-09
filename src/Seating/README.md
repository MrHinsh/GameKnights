# Seating

Tables and seats: the draft plan, the organiser's overrides and the published tables.

## Projects

- `GameKnights.Seating`: rules (Domain/), use cases (Application/), data (Data/) and API endpoints (Api/).
- `GameKnights.Seating.Contracts`: the only code shared across the API: requests, responses, events, queries and slot interfaces.
- Screens: `GameKnights.Seating.Razor`: the organiser's seating page (`/organiser/seating`), its move-to control, and the read-only tables link (`/t/{token}`).

## API

None of its own yet; its operations are in the cross-capability screens of `GameKnights.Api`.

## Slots

Each slot's option is chosen by name from the club's settings and resolved through the slot's `OptionRegistry`; Seating never names an option.

| Slot | What it decides |
| --- | --- |
| [Approaches](Approaches/README.md) | How a night's tables come about and reach the members |
| [Allocators](Allocators/README.md) | How people are put at tables |
| [Analyses](Analyses/README.md) | What is shown beside a draft (none built yet) |