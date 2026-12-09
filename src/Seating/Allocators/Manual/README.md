# Seating.Allocators: Manual

## How it works

Each game that runs gets a table with its host; the organiser seats, moves and unseats people by hand. A host sits at their own table, a person holds at most one seat, and no table goes over its maximum. When the games that run change, seats at tables whose game and host still run are kept.

## Settings

`ManualSettings`: none.

## Front ends

None of its own: seating by hand uses the shared organiser seating page (`GameKnights.Seating.Razor`, `/organiser/seating`).

## Journey moments

- An organiser seats, moves or unseats a person, or overrides a table's host and player limits.
