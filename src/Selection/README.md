# Selection

Phases, the host call, nominations, votes and vote scoring; decides the games that run.

## Projects

- `GameKnights.Selection`: rules (Domain/), use cases (Application/), data (Data/) and API endpoints (Api/).
- `GameKnights.Selection.Contracts`: the only code shared across the API: requests, responses, events, queries and slot interfaces.
- Screens: `GameKnights.Selection.Razor`: the phase banner.

## API

None of its own yet; its operations are in the cross-capability screens of `GameKnights.Api`.

## Slots

Each slot's option is chosen by name from the club's settings and resolved through the slot's `OptionRegistry`; Selection never names an option.

| Slot | What it decides |
| --- | --- |
| [Modes](Modes/README.md) | The preset naming each stage's option |
| [HostSelection](HostSelection/README.md) | Who hosts a table |
| [GameOffering](GameOffering/README.md) | Which games are offered, and the rules for offering them |
| [ParticipantChoice](ParticipantChoice/README.md) | How participants say what they want to play |
| [VoteScoring](VoteScoring/README.md) | How ballots become the score sheet |