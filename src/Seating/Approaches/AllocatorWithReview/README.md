# Seating.Approaches: AllocatorWithReview

## How it works

The tables are drafted, the organiser reviews and adjusts them, and members see them only once the organiser publishes. Publishing warns about anyone unseated and any table short of its minimum, and never blocks; the first publish tells everyone seated, later ones only those whose table changed.

## Settings

`AllocatorWithReviewSettings`:

| Setting | Default |
| --- | --- |
| Allocator (`ClubSettings.Allocator`) | Manual |

## Front ends

None of its own: the review and publish controls are on the shared organiser seating page (`GameKnights.Seating.Razor`, `/organiser/seating`), which the design lists among the shared screens.

## Journey moments

- An organiser reviews the draft, with its warnings, and publishes or re-publishes the tables.
- Members see their table once published.
