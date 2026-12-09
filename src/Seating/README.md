# Seating

Tables and seats: the draft plan, the organiser's overrides and the published tables.

## Projects

- `GameKnights.Seating`: rules (Domain/), use cases (Application/), data (Data/) and API endpoints (Api/).
- `GameKnights.Seating.Contracts`: the only code shared across the API: requests, responses, events, queries and slot interfaces.
- Screens: `GameKnights.Seating.Razor`: the organiser's seating page (`/organiser/seating`), its move-to control, and the read-only tables link (`/t/{token}`).

## API

None of its own yet; its operations are in the cross-capability screens of `GameKnights.Api`.

## Slots

None yet.
