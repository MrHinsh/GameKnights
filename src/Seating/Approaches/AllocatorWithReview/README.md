# Seating.Approaches: AllocatorWithReview (being replaced)

This code is replaced by the table building rework (tasks T131 to T134 and T140 in specs/001-first-slice/tasks.md). Drafting moves into each table building strategy in `Seating/TableBuilding/`; reviewing, adopting a draft and publishing become shared steps on the Build tables screen, whichever strategy runs. The organiser always has the final say and publishes.

## How it works today

The tables are drafted, the organiser adjusts them, and members see them only once the organiser publishes. Publishing warns about anyone unseated and any table short of its minimum, and never blocks; the first publish tells everyone seated, later ones only those whose table changed.

## Settings

`AllocatorWithReviewSettings`:

| Setting | Default |
| --- | --- |
| `ClubSettings.Allocator` | Manual |

## Front ends

None of its own: the adjust and publish controls are on the shared organiser seating page (`GameKnights.Seating.Razor`, `/organiser/seating`), which becomes the Build tables screen (T140).

## Journey moments

- An organiser checks the draft, with its warnings, and publishes or re-publishes the tables.
- Members see their table once published.
