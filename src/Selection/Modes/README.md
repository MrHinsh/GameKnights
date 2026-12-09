# Selection: Modes

**Decides:** the whole recipe for a night, by naming the strategy for each stage (host selection, game offering, participant choice, and table building, which Seating owns).

**Who chooses:** the club, by name in its settings (`ClubSettings.SelectionMode`, default Democracy). A snapshot per night is still to come (tasks.md T101).

**Interface:** `ISelectionMode` in `GameKnights.Selection.Contracts`.

| Strategy | How it works |
| --- | --- |
| [Democracy](Democracy/README.md) | Hosts volunteer and pick the games they'll bring, everyone coming ranks the games they want to play, and the organiser builds the tables (By hand by default). |
