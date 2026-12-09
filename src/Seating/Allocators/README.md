# Allocators

## Why it exists

Someone has to put people at tables. The organiser may do it by hand, or start from an automatic draft. This slot is being replaced by table building (tasks T130 to T145 in specs/001-first-slice/tasks.md).

## What choosing it decides

How people are put at tables in the draft. The seating approach chooses, by `ClubSettings.Allocator` (default Manual).

## How the choices differ

Manual gives each game a table with its host and leaves the rest to the organiser. Greedy would fill tables automatically.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [Manual](Manual/README.md) | Each game that runs gets a table with its host; the organiser seats everyone else. | Built; becoming By hand |
| Greedy | Fills tables automatically from the votes. | Not built |
