# Seating: Allocators (being replaced)

This folder is old code that the table building rework replaces (tasks T130 to T145 in specs/001-first-slice/tasks.md). It is not an extension point in the design.

**What the code does today:** `IAllocator` in `GameKnights.Seating.Contracts` puts people at the tables of the games Selection has chosen. The club's settings pick it by name (`ClubSettings.Allocator`, default Manual).

| Folder | Today | Where it goes |
| --- | --- | --- |
| [Manual](Manual/README.md) | Each game that runs gets a table with its host; the organiser seats, moves and unseats people. | The By hand table building strategy, `Seating/TableBuilding/ByHand/` (T133) |
