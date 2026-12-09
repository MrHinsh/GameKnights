# Selection.Modes: Democracy

## How it works

Hosts volunteer and pick the games they'll bring, everyone coming ranks the games they want to play, and the votes decide which games run.

Phases: Host call, then Voting (contributed by its stages; their timings are still fixed in Selection, tasks.md T102).

## Settings

`DemocracySettings`:

| Setting | Default |
| --- | --- |
| Host selection | Volunteer |
| Game offering | HostPicks |
| Participant choice | RankedChoice |
| Vote scoring | Borda; the club's scoring method (`ClubSettings.ScoringMethod`) chooses Borda or Stv |

## Front ends

None of its own: each stage's option brings its screens.

## Journey moments

None of its own: its stages' options bring them (Volunteer: offer to host; HostPicks: nominate games; RankedChoice: edit picks).
