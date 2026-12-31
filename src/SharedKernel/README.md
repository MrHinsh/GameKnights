# SharedKernel

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

Some things every capability needs in the same form: ids, results and refusals, domain events and live updates. SharedKernel holds them once.

## What it owns

Ids, `Result` and refusals, `ApiResult` and its HTTP mapping, the current member port, domain events and the outbox, merge records (what one handler changed when a name was merged into an account, `MergeRecord`, kept through `IMergeRecords` in the capability's own database context so that the merge can be undone), the live-updates port (to everyone watching, `PublishAsync`, or to pages inside the app alone, `PublishToPagesAsync`), and `IUpgradeStep` (`Application/`): a capability's fill of values its older data lacks, which the host runs once per start after the database is made and before seeding; a step fills only empty values, so running it again changes nothing. `IMessagesPeople` (`Events/`) marks a handler whose effect leaves the app (email, push, posts): a restore records each such handler as having handled the backup's pending events, and leaves them pending for every other handler.

A change that must be decided on what is stored now takes a turn (`OutboxDbContextBase.InTurnAsync`: SQLite's `BEGIN IMMEDIATE`, one writer at a time). It is saved whole or not at all, and runs again from its first read when the file is busy; a turn inside a turn is part of it; what a refused change had begun is forgotten, so a later save doesn't write it. During a turn every other capability's context answers with what is stored now, not with what the request read earlier.

`RequestReads` (`Data/`) holds the rows an API request has read, so the same request doesn't read them twice, and any save or turn empties it. `HeldRow` keeps a capability's one settings row once it is read ([shared-kernel](../../docs/specs/shared-kernel/README.md)).

## Extension points

- [LiveUpdates](LiveUpdates/README.md): how live changes reach open pages.

## Shared screens

None.
