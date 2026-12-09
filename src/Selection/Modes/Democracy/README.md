# Selection.Modes: Democracy

## How it works

Hosts volunteer and pick the games they'll bring, everyone coming ranks the games they want to play, and the organiser builds the tables (By hand by default). Voting only collects ballots; the games that run and the seats are decided together at table building.

Phases: Host call, then Voting (contributed by its stages; their timings are still fixed in Selection, tasks.md T102).

## Settings

`DemocracySettings`:

| Setting | Default |
| --- | --- |
| Host selection | Volunteer |
| Game offering | HostPicks |
| Participant choice | RankedChoice |
| Table building | By hand; Borda and STV can also be offered |

Today the code still names a scoring method instead (`ClubSettings.ScoringMethod`, Borda or Stv). Task T136 in specs/001-first-slice/tasks.md turns it into the mode's table building strategies and their default.

## Front ends

None of its own: each stage's strategy brings its screens.

## Journey moments

None of its own: its stages' strategies bring them (Volunteer: offer to host; HostPicks: nominate games; RankedChoice: edit picks).
