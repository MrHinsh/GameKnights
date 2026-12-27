# shared-kernel

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/SharedKernel/` ([README](../../../src/SharedKernel/README.md)).

## What it owns today

The few things every system needs in the same form:

- Ids (person, game, game night).
- `Result` and refusals: a refusal has a `code` and a plain-language message, and maps to an HTTP status.
- `ApiResult` and its HTTP mapping, used by both front ends.
- The current member port: who is making the request.
- Domain events and the outbox: each system saves its events in the same transaction as its change, and the
  outbox dispatcher delivers them to other systems' handlers.
- Turns: a change that must be decided on what is stored now takes a turn (`OutboxDbContextBase.InTurnAsync`), one writer
  at a time, and is saved whole or not at all (#113).
- `RequestReads` (with #45, not built yet) holds the rows an API request has read, by query and by id, so the same request
  doesn't read them twice. A read for many ids asks the database only for those not held. Each capability's repositories
  read their own rows through it. Any save, and the start of any turn, each time it runs, in any capability, empties it.
- `HeldRow`: a capability's one settings row, kept once it is read, an added row not yet saved included. While another
  capability holds the turn, a saved row is read again.
- The live-updates port, by which live counts reach open pages. With #45, not built yet: it sends a message to everyone
  watching (`PublishAsync`: listeners outside the app and open pages) or to pages inside the app alone
  (`PublishToPagesAsync`). Listeners outside the app get ranked counts only, because anyone can listen.
- `IUpgradeStep`: a capability's fill of values older data lacks, run by the host once per start after the
  database is made and before seeding; it fills only empty values, so running it again changes nothing.
- `IMessagesPeople`: marks a handler whose effect leaves the app (email, push, posts). A restore keeps the backup's
  pending events for every other handler and records each handler marked so as having handled them (#120).

It references nothing else in the app, and every Contracts project references only it and other capabilities' Contracts. It has no screens, API
operations or MCP tools.

## Extension points

| Point | Built | Folder |
| --- | --- | --- |
| Live updates | SignalR | `src/SharedKernel/LiveUpdates/` |

## Related

- [Architecture](../architecture.md): Data, and Boundaries the tests enforce.

Paging (Paging.cs) holds the paging rules every list shares (FR-101-6): a page is 25 or 50 rows, pages count from 1, a page past the end gives the last page, and no paging asked for gives the whole list.
