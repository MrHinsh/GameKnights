# Seating: Allocators

**Decides:** how people are put at tables.

**Who chooses:** the seating approach, from the club's settings (`ClubSettings.Allocator`, default Manual).

**Interface:** `IAllocator` in `GameKnights.Seating.Contracts`.

| Option | How it works |
| --- | --- |
| [Manual](Manual/README.md) | Each game that runs gets a table with its host; the organiser seats, moves and unseats people by hand. |