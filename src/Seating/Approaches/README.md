# Seating: Approaches (being replaced)

This folder is old code that the table building rework replaces (tasks T130 to T145 in specs/001-first-slice/tasks.md). It is not an extension point in the design.

**What the code does today:** `ISeatingApproach` in `GameKnights.Seating.Contracts` drafts the tables, lets the organiser adjust them and publishes them. The club's settings pick it by name (`ClubSettings.SeatingApproach`, default AllocatorWithReview).

| Folder | Today | Where it goes |
| --- | --- | --- |
| [AllocatorWithReview](AllocatorWithReview/README.md) | The tables are drafted, the organiser adjusts them, and members see them only once the organiser publishes. | Drafting becomes each table building strategy in `Seating/TableBuilding/` (T131 to T134); adjusting, adopting a draft and publishing become shared Build tables steps every strategy uses (T134, T140). |
