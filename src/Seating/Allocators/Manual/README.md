# Seating.Allocators: Manual (becoming By hand)

This code becomes the By hand table building strategy in `Seating/TableBuilding/ByHand/` (task T133 in specs/001-first-slice/tasks.md). By hand is Democracy's default: the organiser picks the games and seats everyone, and it works with any ballot.

## How it works today

Each game that runs gets a table with its host; the organiser seats, moves and unseats people by hand. A host sits at their own table, a person holds at most one seat, and no table goes over its maximum. When the games that run change, seats at tables whose game and host still run are kept.

The games that run still come from Selection today. After T133, By hand also lets the organiser add a table for an offered game and its host, drop a table and swap a table's game.

## Settings

`ManualSettings`: none.

## Front ends

None of its own: seating by hand uses the shared organiser seating page (`GameKnights.Seating.Razor`, `/organiser/seating`), which becomes the Build tables screen (T140).

## Journey moments

- An organiser seats, moves or unseats a person, or overrides a table's host and player limits.
