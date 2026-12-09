# Seating: Approaches

**Decides:** how a night's tables come about and reach the members.

**Who chooses:** the club, by name in its settings (`ClubSettings.SeatingApproach`, default AllocatorWithReview). A snapshot per night is still to come (tasks.md T101).

**Interface:** `ISeatingApproach` in `GameKnights.Seating.Contracts`.

| Option | How it works |
| --- | --- |
| [AllocatorWithReview](AllocatorWithReview/README.md) | The tables are drafted, the organiser reviews and adjusts them, and members see them only once the organiser publishes. |