# AllocatorWithReview (Seating › Approaches)

## Why it exists

Organisers must have the final say on who sits where. At SSBG one organiser spent an evening seating about 50 people by hand. AllocatorWithReview gives them a draft to start from and keeps the tables private until they publish.

## What it allows

- Organisers check a draft before anyone sees it.
- Organisers see who is unseated and which tables are short of players.
- Organisers publish, and publish again after changes.
- Attendees are told their table once it is published, and again only if it changes.

## How it works

1. The games that run are chosen.
2. The draft is laid out by the chosen allocator (Manual by default).
3. The organiser adjusts the draft.
4. Before publishing, it warns about anyone unseated and any table short of its minimum. It never blocks.
5. The organiser publishes. The first publish tells everyone seated; later ones tell only those whose table changed.

This code is being replaced by the table building rework (tasks T131 to T134 and T140 in specs/001-first-slice/tasks.md).

---

## Settings

From `AllocatorWithReviewSettings`:

| Setting | What it changes | Default |
| --- | --- | --- |
| `Allocator` | Which allocator lays out the draft; taken from `ClubSettings.Allocator` | Manual |

## Journeys

### Organiser

- Check the draft and its warnings → Build tables (`/organiser/build-tables`).
- Publish or re-publish → Build tables (`/organiser/build-tables`).
- Publish by assistant → MCP (not built).

### Host

- Learn their table → "tables published" email, for members with email turned on.

### Attendee

- See their table → the club link, on the night (`/n/{link}/nights/{nightId}`). Works without an account.
- Be told of a change → "seat changed" email, for members with email turned on.

## Technical

- **Extension point interface:** `ISeatingApproach` in `GameKnights.Seating.Contracts`. `Review` finds unseated people and short tables; `Publish` finds who to tell.
- **Phases:** none.
- **Messages:** none of its own. Notifications sends `TablesPublished` and `SeatChanged`.
- **Data:** none of its own. Tables are Seating's data.
- **Projects:** `GameKnights.Seating.Approaches.AllocatorWithReview` (core). No `.Razor` or `.Mcp` project.
- **Status:** built; being replaced.
