# GameNights

Game nights, registrations, the reserve list, guests and the open link.

## Projects

- `GameKnights.GameNights`: rules (Domain/), use cases (Application/), data (Data/) and API endpoints (Api/).
- `GameKnights.GameNights.Contracts`: the only code shared across the API: requests, responses, events, queries and extension point interfaces.
- Screens: `GameKnights.GameNights.Razor`: the game night page on the open link (`/n/{link}`).

## API

None of its own yet; its operations are in the cross-capability screens of `GameKnights.Api`.

## Extension points

| Extension point | What it decides |
| --- | --- |
| [Links](Links/README.md) | How signed links are made and read |
