# Selection

Phases, the host call, nominations, votes and vote scoring; decides the games that run.

## Projects

- `GameKnights.Selection`: rules (Domain/), use cases (Application/), data (Data/) and API endpoints (Api/).
- `GameKnights.Selection.Contracts`: the only code shared across the API: requests, responses, events, queries and slot interfaces.
- Screens: `GameKnights.Selection.Razor`: the phase banner.

## API

None of its own yet; its operations are in the cross-capability screens of `GameKnights.Api`.

## Slots

| Slot | What it decides |
| --- | --- |
| [HostSelection](HostSelection/README.md) | Who hosts a table |
