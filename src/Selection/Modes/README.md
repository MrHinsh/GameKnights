# Selection: Modes

**Decides:** how a game night's games are chosen, by naming the option for each stage (host selection, game offering, participant choice) and the vote scoring.

**Who chooses:** the club, by name in its settings (`ClubSettings.SelectionMode`, default Democracy). A snapshot per night is still to come (tasks.md T101).

**Interface:** `ISelectionMode` in `GameKnights.Selection.Contracts`.

| Option | How it works |
| --- | --- |
| [Democracy](Democracy/README.md) | Hosts volunteer and pick the games they'll bring, everyone coming ranks the games they want to play, and the votes decide which games run. |