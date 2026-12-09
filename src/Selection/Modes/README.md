# Modes

## Why it exists

Clubs run their nights in different ways: some vote, some draw hosts at random, some let players claim seats. A selection mode is the whole recipe for a night, so a club can switch recipe without code changes.

## What choosing it decides

Which strategy each stage uses: host selection, game offering, participant choice and table building. The club chooses, by name in `ClubSettings.SelectionMode` (default Democracy). Choosing per series or per night is not built yet.

## How the choices differ

Democracy lets hosts volunteer and everyone vote. Sortition draws hosts by raffle and lets players claim seats. Custom is the club's own saved mix of stage strategies.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [Democracy](Democracy/README.md) | Hosts volunteer and pick games, everyone ranks them, and the votes decide which games run. | Built |
| Sortition | Hosts are drawn by raffle, each brings one game, there is no vote, and players claim seats. | Not built |
| Custom | The club's own saved mix of stage strategies. | Not built |
