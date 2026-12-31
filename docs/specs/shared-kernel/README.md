# shared-kernel

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/SharedKernel/` ([README](../../../src/SharedKernel/README.md)).

## What it owns

The few things every system needs in the same form. It references nothing else in the app, and has no screens, API
operations or MCP tools. [What may reference it](../architecture.md#what-may-reference-what) is in the architecture.

### Answers and callers

- **Ids:** person, game and game night.
- **`Result` and refusals.** A refusal has a `code` and a plain-language message, and maps to an HTTP status.
- **`ApiResult`** and its HTTP mapping, used by both front ends.
- **The current member port:** who is making the request.

### Changes and events

- **Domain events and the outbox.** Each system saves its events in the same transaction as its change, and the outbox
  dispatcher delivers them to other systems' handlers.
- **`IAuditableEvent`** is an event that Membership writes to the audit trail, whichever system raises it. It says who
  made the change, its channel, its action, what it is about and what changed, and its `AuditKind` when it has one of
  its own.
- **Merge records.** What one handler changed when a name was merged into an account (`MergeRecord`) is kept through the
  port `IMergeRecords` in the system's own database context, one kind for each handler, so that the merge can be undone.
- **Turns.** A change that must be decided on what is stored at that moment takes a turn
  (`OutboxDbContextBase.InTurnAsync`): one writer at a time, saved whole or not at all.
- **`IMessagesPeople`** marks a handler whose effect leaves the app (email, push, posts). A restore [treats these
  handlers differently](../architecture.md#data), so nobody is told twice.
- **`IUpgradeStep`** is a capability's fill of values its older data lacks. The host runs each once per start, as the
  [architecture](../architecture.md#data) describes.

### Reading

- **`RequestReads`** holds the rows an API request has read, by query and by id, so the same request doesn't read them
  twice ([how pages load](../architecture.md#how-pages-load)).
  - A read for many ids asks the database only for those not held.
  - All of it is emptied by a save, by the start or end of a turn (each time the turn runs) or by `ForgetLoaded`, in any
    capability.
- **`HeldRow`** keeps a capability's one settings row once it is read, an added row not yet saved included. While
  another capability holds the turn, a saved row is read again.

### Lists

`Paging` holds the rules of the [paging contract](../lexicon.md#screens). The audit trail, past nights, series, the
nights list, the Collection and the club's want to play share it, with their MCP tools:

- A page is 25 or 50 rows; any other `pageSize` is refused.
- Pages count from 1, and a page past the end gives the last page.
- With no paging asked for, the answer is the whole list, except where a system's page says otherwise.
- Exports are not paged.

### Live updates

The live-updates port carries changes to open pages. It sends a message one of two ways:

- **`PublishAsync`** reaches everyone watching: listeners outside the app and open pages. Listeners outside the app get
  ranked counts only, because anyone can listen.
- **`PublishToPagesAsync`** reaches pages inside the app alone.

## Extension points

| Point | Strategies | Folder |
| --- | --- | --- |
| Live updates | SignalR | `src/SharedKernel/LiveUpdates/` |

## Related

- [Architecture](../architecture.md): Data, and Boundaries the tests enforce.
