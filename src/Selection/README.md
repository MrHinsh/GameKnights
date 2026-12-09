# Selection

Phases, the host call, nominations and ballots. Voting only collects ballots: Selection scores nothing and does not decide the games that run. Seating does that at table building.

## Projects

- `GameKnights.Selection`: rules (Domain/), use cases (Application/), data (Data/) and API endpoints (Api/).
- `GameKnights.Selection.Contracts`: the only code shared across the API: requests, responses, events, queries and extension point interfaces.
- Screens: `GameKnights.Selection.Razor`: the phase banner.

## API

None of its own yet; its operations are in the cross-capability screens of `GameKnights.Api`.

## Extension points

Each extension point's strategy is chosen by name from settings and resolved through its `OptionRegistry`; Selection never names a strategy.

| Extension point | What it decides |
| --- | --- |
| [Modes](Modes/README.md) | The preset naming each stage's strategy |
| [HostSelection](HostSelection/README.md) | Who hosts a table |
| [GameOffering](GameOffering/README.md) | Which games are offered, and the rules for offering them |
| [ParticipantChoice](ParticipantChoice/README.md) | How participants say what they want to play |

[VoteScoring](VoteScoring/README.md) still holds scoring code (Borda and STV) and Selection still chooses the games that run; both move to Seating's table building (tasks T132, T135 and T143 in specs/001-first-slice/tasks.md).
